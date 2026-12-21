using System.Drawing.Drawing2D;
using System.Globalization;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public sealed class MyTicketsViewControl : XtraUserControl
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private readonly ScopedServiceRunner _runner;
    private readonly ScrollablePage _page = new();
    private readonly TextEdit _queryEdit;
    private readonly SimpleButton _searchButton;
    private readonly TablePanel _resultsStack;
    private readonly LabelControl _statusLabel;

    private string? _lastQuery;
    private bool _isBusy;

    public MyTicketsViewControl(ScopedServiceRunner runner)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));

        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;

        _page.AddRow(BuildHeaderSection(out _queryEdit, out _searchButton));

        var resultsHost = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(28, 6, 28, 32)
        };
        resultsHost.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        resultsHost.Appearance.Options.UseBackColor = true;

        _resultsStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        _resultsStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        _statusLabel = CineSeatTheme.CreateLabel(
            "Satın aldığınız biletleri görüntülemek için e-posta adresinizi veya CS-XXXXXX biçimindeki PNR kodunuzu girin.",
            9.5f,
            CineSeatTheme.TextSecondary,
            wrap: true);
        _statusLabel.Dock = DockStyle.Fill;
        _resultsStack.AddAutoRow(_statusLabel, new Padding(0, 8, 0, 12));

        resultsHost.Controls.Add(_resultsStack);
        _page.AddRow(resultsHost);

        Controls.Add(_page);
    }

    private PanelControl BuildHeaderSection(out TextEdit queryEdit, out SimpleButton searchButton)
    {
        var header = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(28, 24, 28, 12)
        };
        header.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        header.Appearance.Options.UseBackColor = true;

        var stack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        stack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        LabelControl title = CineSeatTheme.CreateLabel(
            "<b><color=#FFFFFF>Biletlerim</color></b>",
            20f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            html: true);

        LabelControl subtitle = CineSeatTheme.CreateLabel(
            "E-posta adresiniz veya PNR kodunuz (ör. CS-7K4M9Q) ile biletlerinizi sorgulayabilir, aktif biletlerinizi iptal edebilirsiniz.",
            9.5f,
            CineSeatTheme.TextSecondary,
            wrap: true);
        subtitle.Dock = DockStyle.Fill;

        var searchCard = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(18, 16, 18, 16)
        };
        searchCard.Appearance.BackColor = CineSeatTheme.SurfaceCard;
        searchCard.Appearance.Options.UseBackColor = true;
        searchCard.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, searchCard.Width - 1, searchCard.Height - 1), 12);
            using var pen = new Pen(CineSeatTheme.BorderSubtle, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(searchCard, 12);

        var searchRow = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.SurfaceCard
        };
        searchRow.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        searchRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        searchRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        queryEdit = new TextEdit
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 12, 3)
        };
        queryEdit.Properties.NullValuePrompt = "E-posta adresi veya PNR kodu (CS-XXXXXX) girin...";
        queryEdit.Properties.NullValuePromptShowForEmptyValue = true;
        queryEdit.Properties.Appearance.Font = CineSeatTheme.CreateFont(10f);
        queryEdit.Properties.Appearance.Options.UseFont = true;
        queryEdit.KeyDown += OnQueryKeyDown;

        searchButton = new SimpleButton
        {
            Text = "Sorgula",
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0)
        };
        CineSeatTheme.StylePrimaryGoldButton(searchButton, 9.5f, 16, 24, 38);
        searchButton.Click += OnSearchClicked;

        searchRow.Controls.Add(queryEdit);
        searchRow.SetCell(queryEdit, 0, 0);
        searchRow.Controls.Add(searchButton);
        searchRow.SetCell(searchButton, 0, 1);

        searchCard.Controls.Add(searchRow);

        stack.AddAutoRow(title, new Padding(0, 0, 0, 6));
        stack.AddAutoRow(subtitle, new Padding(0, 0, 0, 16));
        stack.AddAutoRow(searchCard);

        header.Controls.Add(stack);
        return header;
    }

    private void OnQueryKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            _ = ExecuteSearchAsync(_queryEdit.Text);
        }
    }

    public async Task LoadForEmailAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        _queryEdit.Text = email.Trim();
        await ExecuteSearchAsync(_queryEdit.Text);
    }

    private async void OnSearchClicked(object? sender, EventArgs e)
    {
        await ExecuteSearchAsync(_queryEdit.Text);
    }

    private async Task ExecuteSearchAsync(string rawQuery)
    {
        if (_isBusy)
        {
            return;
        }

        string query = (rawQuery ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            XtraMessageBox.Show(
                FindForm(),
                "Lütfen bir e-posta adresi veya CS-XXXXXX biçiminde PNR kodu girin.",
                "CineSeat – Bilet Sorgulama",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        _lastQuery = query;
        SetBusy(true);

        try
        {
            IReadOnlyList<TicketDto> tickets;
            if (query.StartsWith("CS-", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    TicketDto single = await _runner.RunAsync<IBookingService, TicketDto>(
                        service => service.GetTicketByPnrAsync(query));
                    tickets = new[] { single };
                }
                catch (EntityNotFoundException)
                {
                    tickets = Array.Empty<TicketDto>();
                }
            }
            else
            {
                tickets = await _runner.RunAsync<IBookingService, IReadOnlyList<TicketDto>>(
                    service => service.GetTicketsByCustomerEmailAsync(query));
            }

            RenderTickets(tickets, query);
        }
        catch (CineSeatException ex)
        {
            XtraMessageBox.Show(
                FindForm(),
                ex.Message,
                "CineSeat – Bilet Sorgulama",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                FindForm(),
                $"Biletler sorgulanırken beklenmeyen bir hata oluştu:\n{ex.Message}",
                "CineSeat – Hata",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void RenderTickets(IReadOnlyList<TicketDto> tickets, string query)
    {
        _resultsStack.SuspendLayout();

        // İlk satır olan _statusLabel dışındaki eski bilet kartlarını temizle
        foreach (Control existing in _resultsStack.Controls.Cast<Control>().Where(c => c != _statusLabel).ToList())
        {
            _resultsStack.Controls.Remove(existing);
            existing.Dispose();
        }

        while (_resultsStack.Rows.Count > 1)
        {
            _resultsStack.Rows.RemoveAt(_resultsStack.Rows.Count - 1);
        }

        if (tickets.Count == 0)
        {
            _statusLabel.Text = $"\"{query}\" için kayıtlı bilet bulunamadı.";
            _statusLabel.Appearance.ForeColor = CineSeatTheme.TextSecondary;
        }
        else
        {
            int activeCount = tickets.Count(t => t.Status != TicketStatus.Cancelled);
            _statusLabel.Text = $"Toplam {tickets.Count} bilet bulundu ({activeCount} aktif).";
            _statusLabel.Appearance.ForeColor = CineSeatTheme.GoldPrimary;

            foreach (TicketDto ticket in tickets)
            {
                PanelControl card = CreateTicketCard(ticket);
                card.Dock = DockStyle.Fill;
                _resultsStack.AddAutoRow(card, new Padding(0, 0, 0, 14));
            }
        }

        _resultsStack.ResumeLayout(performLayout: true);
    }

    private PanelControl CreateTicketCard(TicketDto ticket)
    {
        bool isCancelled = ticket.Status == TicketStatus.Cancelled;

        var card = new PanelControl
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(20, 16, 20, 16)
        };
        card.Appearance.BackColor = isCancelled
            ? Color.FromArgb(16, 20, 32)
            : CineSeatTheme.SurfaceCard;
        card.Appearance.Options.UseBackColor = true;
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 12);
            Color borderColor = isCancelled ? Color.FromArgb(60, 42, 48) : CineSeatTheme.BorderSubtle;
            using var pen = new Pen(borderColor, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 12);

        var grid = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = card.Appearance.BackColor
        };
        grid.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        grid.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        grid.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        // Sol bölüm: PNR + Durum + Film + Salon/Seans + Koltuk/Tarife
        var leftStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = card.Appearance.BackColor
        };
        leftStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        var badgeFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = card.Appearance.BackColor,
            Anchor = AnchorStyles.Left
        };

        PanelControl pnrChip = CineSeatTheme.CreateChip(
            $"PNR: {ticket.PnrCode}",
            $"PNR: {ticket.PnrCode}",
            CineSeatTheme.GoldPrimary,
            CineSeatTheme.GoldBorder,
            CineSeatTheme.GoldSoftFill,
            8.5f,
            FontStyle.Bold);

        (string statusText, Color statusFore, Color statusBorder, Color statusBack) = ticket.Status switch
        {
            TicketStatus.Paid => ("Aktif • Ödendi", Color.FromArgb(74, 222, 128), Color.FromArgb(34, 139, 78), Color.FromArgb(14, 46, 30)),
            TicketStatus.Reserved => ("Aktif • Rezerve", Color.FromArgb(125, 211, 252), Color.FromArgb(37, 99, 160), Color.FromArgb(14, 32, 58)),
            _ => ("İptal Edildi", Color.FromArgb(248, 113, 113), Color.FromArgb(153, 45, 55), Color.FromArgb(50, 20, 26))
        };

        PanelControl statusChip = CineSeatTheme.CreateChip(
            statusText,
            statusText,
            statusFore,
            statusBorder,
            statusBack,
            8.5f,
            FontStyle.Bold);

        badgeFlow.Controls.Add(pnrChip);
        badgeFlow.Controls.Add(statusChip);
        leftStack.AddAutoRow(badgeFlow, new Padding(0, 0, 0, 10));

        LabelControl filmLabel = CineSeatTheme.CreateLabel(
            ticket.FilmTitle,
            13f,
            isCancelled ? CineSeatTheme.TextSecondary : CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            wrap: true);
        filmLabel.Dock = DockStyle.Fill;
        leftStack.AddAutoRow(filmLabel, new Padding(0, 0, 16, 4));

        string seatCategoryText = ticket.SeatCategory == SeatCategory.Vip ? "VIP" : "Standart";
        string ticketTypeText = ticket.TicketType == TicketType.Student ? "Öğrenci (%25 İndirimli)" : "Tam Bilet";
        string sessionText = ticket.StartTime != default
            ? ticket.StartTime.ToString("dd MMMM yyyy • HH:mm", Tr)
            : "-";

        LabelControl detailsLabel = CineSeatTheme.CreateLabel(
            $"<color=#94A3B8>Salon:</color> <color=#FFFFFF>{ticket.HallName}</color>   •   "
            + $"<color=#94A3B8>Seans:</color> <color=#F5B700>{sessionText}</color>",
            9f,
            CineSeatTheme.TextPrimary,
            wrap: true,
            html: true);
        detailsLabel.Dock = DockStyle.Fill;
        leftStack.AddAutoRow(detailsLabel, new Padding(0, 2, 16, 4));

        LabelControl seatAndTypeLabel = CineSeatTheme.CreateLabel(
            $"<color=#94A3B8>Koltuk:</color> <b><color=#FFFFFF>{ticket.SeatCode}</color></b> <color=#94A3B8>({seatCategoryText})</color>   •   "
            + $"<color=#94A3B8>Tarife:</color> <color=#FFFFFF>{ticketTypeText}</color>   •   "
            + $"<color=#94A3B8>Müşteri:</color> <color=#CBD5E1>{ticket.CustomerName}</color>",
            9f,
            CineSeatTheme.TextPrimary,
            wrap: true,
            html: true);
        seatAndTypeLabel.Dock = DockStyle.Fill;
        leftStack.AddAutoRow(seatAndTypeLabel, new Padding(0, 2, 16, 0));

        // Sağ bölüm: Tutar + İptal butonu
        var rightStack = new TablePanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Anchor = AnchorStyles.Right,
            BackColor = card.Appearance.BackColor,
            Margin = new Padding(16, 0, 0, 0)
        };
        rightStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        LabelControl priceLabel = CineSeatTheme.CreateLabel(
            CineSeatTheme.FormatPrice(ticket.FinalPrice),
            16f,
            isCancelled ? CineSeatTheme.TextMuted : CineSeatTheme.GoldPrimary,
            FontStyle.Bold,
            HorzAlignment.Far);
        priceLabel.Anchor = AnchorStyles.Right;
        rightStack.AddAutoRow(priceLabel, new Padding(0, 4, 0, 2));

        if (ticket.DiscountAmount > 0m)
        {
            LabelControl discountLabel = CineSeatTheme.CreateLabel(
                $"İndirim: -{CineSeatTheme.FormatPrice(ticket.DiscountAmount)}",
                8f,
                Color.FromArgb(74, 222, 128),
                align: HorzAlignment.Far);
            discountLabel.Anchor = AnchorStyles.Right;
            rightStack.AddAutoRow(discountLabel, new Padding(0, 0, 0, 8));
        }

        if (!isCancelled)
        {
            var cancelButton = new SimpleButton
            {
                Text = "Bileti İptal Et",
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0, 8, 0, 0)
            };
            StyleCancelButton(cancelButton);
            string pnr = ticket.PnrCode;
            cancelButton.Click += (_, _) => _ = CancelTicketAsync(pnr);
            rightStack.AddAutoRow(cancelButton);
        }

        grid.Controls.Add(leftStack);
        grid.SetCell(leftStack, 0, 0);
        grid.Controls.Add(rightStack);
        grid.SetCell(rightStack, 0, 1);

        card.Controls.Add(grid);
        return card;
    }

    private static void StyleCancelButton(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.UltraFlat;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = Color.FromArgb(52, 20, 26);
        button.Appearance.ForeColor = Color.FromArgb(248, 113, 113);
        button.Appearance.BorderColor = Color.FromArgb(165, 48, 60);
        button.Appearance.Font = CineSeatTheme.CreateFont(8.5f, FontStyle.Bold);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseTextOptions = true;

        button.AppearanceHovered.BackColor = Color.FromArgb(84, 26, 34);
        button.AppearanceHovered.ForeColor = Color.White;
        button.AppearanceHovered.BorderColor = Color.FromArgb(220, 68, 82);
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;

        CineSeatTheme.SizeButtonToText(button, horizontalPadding: 14, verticalPadding: 6, minHeight: 32);
        CineSeatTheme.AttachRoundedRegion(button, 12);
    }

    private async Task CancelTicketAsync(string pnrCode)
    {
        if (_isBusy)
        {
            return;
        }

        DialogResult confirm = XtraMessageBox.Show(
            FindForm(),
            $"{pnrCode} PNR kodlu bileti iptal etmek istediğinizden emin misiniz?\nİptal edilen koltuk tekrar satışa açılacaktır.",
            "CineSeat – Bilet İptali Onayı",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
        {
            return;
        }

        SetBusy(true);
        try
        {
            await _runner.RunAsync<IBookingService, TicketDto>(
                service => service.CancelTicketAsync(pnrCode));

            XtraMessageBox.Show(
                FindForm(),
                $"{pnrCode} PNR kodlu bilet iptal edildi.",
                "CineSeat – İptal Tamamlandı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (CineSeatException ex)
        {
            XtraMessageBox.Show(
                FindForm(),
                ex.Message,
                "CineSeat – İptal Edilemedi",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                FindForm(),
                $"Bilet iptal edilirken bir hata oluştu:\n{ex.Message}",
                "CineSeat – Hata",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }

        if (!string.IsNullOrWhiteSpace(_lastQuery))
        {
            await ExecuteSearchAsync(_lastQuery);
        }
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        UseWaitCursor = busy;
        _searchButton.Enabled = !busy;
    }
}
