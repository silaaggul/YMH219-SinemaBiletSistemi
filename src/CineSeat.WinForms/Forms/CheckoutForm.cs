using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using CineSeat.Application.DTOs;
using CineSeat.Domain.Enums;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Forms;

/// <summary>
/// Yüksek DPI uyumlu, TableLayoutPanel tabanlı 2 kolonlu koyu lacivert/altın ödeme ekranı:
/// Sol panelde canlı önizlemeli CINEMAPAY sanal kart + ödeme formu,
/// Sağ panelde film afişi, salon rozeti, seans/bilet özeti ve fiyatlı koltuk rozetleri.
/// </summary>
public sealed class CheckoutForm : XtraForm
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Color PageBg = Color.FromArgb(11, 15, 26);
    private static readonly Color CardBg = Color.FromArgb(15, 21, 35);
    private static readonly Color CardBorder = Color.FromArgb(38, 52, 78);
    private static readonly Color InputBg = Color.FromArgb(24, 33, 52);
    private static readonly Color InputBorder = Color.FromArgb(74, 94, 130);
    private static readonly Color DividerColor = Color.FromArgb(30, 42, 66);

    private static readonly Dictionary<string, string> PosterSlugByTitle = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Dune"] = "dune-part-two",
        ["The Dark Knight"] = "the-dark-knight",
        ["Inception"] = "inception",
        ["Interstellar"] = "interstellar",
        ["Oppenheimer"] = "oppenheimer",
        ["Avatar"] = "avatar-way-of-water",
        ["Ters Yüz 2"] = "inside-out-2",
        ["The Batman"] = "the-batman",
        ["Ayla"] = "ayla",
        ["G.O.R.A."] = "gora",
        ["Kış Uykusu"] = "kis-uykusu",
        ["Örümcek-Adam"] = "spider-man-across-spider-verse",
        ["La La Land"] = "la-la-land",
        ["1 Erkeği 10 Günde Nasıl Kaybedersin"] = "how-to-lose-a-guy"
    };

    private readonly CinemaPayCardCanvas _cardCanvas;
    private readonly TextEdit _nameEdit = new();
    private readonly TextEdit _emailEdit = new();
    private readonly TextEdit _cardNumberEdit = new();
    private readonly TextEdit _expiryEdit = new();
    private readonly TextEdit _cvvEdit = new();
    private readonly Bitmap? _posterBitmap;

    private bool _formattingCardNumber;
    private bool _formattingExpiry;

    public string CustomerName => _nameEdit.Text.Trim();

    public string CustomerEmail => _emailEdit.Text.Trim();

    public string CustomerPhone => "05000000000";

    public CheckoutForm(
        ScreeningSeatMapDto map,
        IReadOnlyList<SeatMapItemDto> selectedSeats,
        TicketType ticketType,
        decimal totalAmount,
        string? filmMetaLine = null,
        string? initialName = null,
        string? initialEmail = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(selectedSeats);

        Text = $"CineSeat – Ödeme ({map.FilmTitle})";
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = true;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = PageBg;

        Rectangle workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1440, 900);
        int targetW = Math.Clamp(980, 920, Math.Max(920, workArea.Width - 60));
        int targetH = Math.Clamp(560, 500, Math.Max(500, workArea.Height - 60));
        MinimumSize = new Size(Math.Min(900, workArea.Width - 40), Math.Min(480, workArea.Height - 40));
        ClientSize = new Size(targetW, targetH);

        _posterBitmap = LoadPosterThumbnail(map.FilmTitle, map.FilmSubtitle);

        // Kaydırılabilir ana kapsayıcı (yüksek DPI / küçük pencerede taşma engeli)
        var scrollHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = PageBg,
            Padding = new Padding(24, 16, 24, 20)
        };

        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = PageBg,
            Margin = Padding.Empty
        };
        rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // 1. Üst açıklama satırı
        var subtitle = CineSeatTheme.CreateLabel(
            "Kart bilgilerinizi girerek rezervasyonunuzu tamamlayın; işlemin ardından PNR kodunuz anında oluşturulacaktır.",
            9.2f,
            CineSeatTheme.TextSecondary,
            wrap: true);
        subtitle.Dock = DockStyle.Fill;
        subtitle.Margin = new Padding(2, 0, 2, 16);
        rootLayout.Controls.Add(subtitle, 0, 0);

        // 2. İki kolonlu gövde (%58 Sol Ödeme Kartı | 22px Boşluk | %42 Sağ Sipariş Özeti)
        var columns = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = PageBg,
            Margin = Padding.Empty
        };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 20f));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        columns.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        string totalFormatted = CineSeatTheme.FormatPrice(totalAmount);
        PanelControl leftCard = BuildLeftPaymentPanel(totalFormatted, out _cardCanvas);
        PanelControl rightCard = BuildRightSummaryPanel(map, selectedSeats, ticketType, totalFormatted, filmMetaLine);

        columns.Controls.Add(leftCard, 0, 0);
        columns.Controls.Add(rightCard, 2, 0);
        rootLayout.Controls.Add(columns, 0, 1);

        scrollHost.Controls.Add(rootLayout);
        Controls.Add(scrollHost);

        // İçeriğin gerçek yüksekliğine göre pencereyi sıkılaştır (altta boş alan bırakma)
        Load += (_, _) => FitHeightToContent(scrollHost, rootLayout);

        // Canlı kart önizleme bağlama
        _nameEdit.EditValueChanged += (_, _) => _cardCanvas.SetCardHolder(_nameEdit.Text);
        _cardNumberEdit.EditValueChanged += OnCardNumberChanged;
        _expiryEdit.EditValueChanged += OnExpiryChanged;

        if (!string.IsNullOrWhiteSpace(initialName))
        {
            _nameEdit.Text = initialName;
        }

        if (!string.IsNullOrWhiteSpace(initialEmail))
        {
            _emailEdit.Text = initialEmail;
        }
    }

    // ------------------------------------------------------------------ Sol Panel (CINEMAPAY + Form)

    private PanelControl BuildLeftPaymentPanel(string totalFormatted, out CinemaPayCardCanvas cardCanvas)
    {
        PanelControl card = CreateRoundedCard(new Padding(26, 22, 26, 24));
        card.Dock = DockStyle.Top;

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        // Satır 0: Ortalanmış canlı CINEMAPAY sanal kartı
        cardCanvas = new CinemaPayCardCanvas
        {
            Size = new Size(376, 194),
            MinimumSize = new Size(340, 188),
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 0, 14)
        };
        AddAutoRow(stack, cardCanvas);

        // Satır 1: Ad Soyad | E-posta Adresi
        var row1 = CreateTwoColumnGrid();
        row1.Controls.Add(BuildFieldBlock("Ad Soyad", _nameEdit, "Örn: Ahmet Yılmaz"), 0, 0);
        row1.Controls.Add(BuildFieldBlock("E-posta Adresi", _emailEdit, "bilet@ornek.com"), 2, 0);
        row1.Margin = new Padding(0, 0, 0, 8);
        AddAutoRow(stack, row1);

        // Satır 2: Kart Numarası
        _cardNumberEdit.Properties.MaxLength = 19;
        Control cardNoBlock = BuildFieldBlock("Kart Numarası", _cardNumberEdit, "0000 0000 0000 0000");
        cardNoBlock.Margin = new Padding(0, 0, 0, 8);
        AddAutoRow(stack, cardNoBlock);

        // Satır 3: Son Kullanma Tarihi (AA/YY) | CVV Güvenlik Kodu
        _expiryEdit.Properties.MaxLength = 5;
        _cvvEdit.Properties.MaxLength = 4;
        _cvvEdit.Properties.UseSystemPasswordChar = true;

        var row3 = CreateTwoColumnGrid();
        row3.Controls.Add(BuildFieldBlock("Son Kullanma Tarihi (AA/YY)", _expiryEdit, "AA/YY"), 0, 0);
        row3.Controls.Add(BuildFieldBlock("CVV Güvenlik Kodu", _cvvEdit, "•••"), 2, 0);
        row3.Margin = new Padding(0, 0, 0, 14);
        AddAutoRow(stack, row3);

        // Satır 4: Tam genişlik, en az 54px yüksekliğinde altın gradyan onay butonu
        var confirmButton = new BookingConfirmationForm.GoldGradientButton(
            $"Ödemeyi Onayla ve Bileti Oluştur ({totalFormatted})  ›")
        {
            Dock = DockStyle.Fill,
            Height = 54,
            MinimumSize = new Size(0, 54),
            Margin = new Padding(0, 2, 0, 0)
        };
        confirmButton.Click += OnConfirmClicked;
        int btnRow = stack.RowCount++;
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
        stack.Controls.Add(confirmButton, 0, btnRow);

        card.Controls.Add(stack);
        return card;
    }

    // ------------------------------------------------------------------ Sağ Panel (Film & Koltuk Özeti)

    private PanelControl BuildRightSummaryPanel(
        ScreeningSeatMapDto map,
        IReadOnlyList<SeatMapItemDto> selectedSeats,
        TicketType ticketType,
        string totalFormatted,
        string? filmMetaLine)
    {
        PanelControl card = CreateRoundedCard(new Padding(20, 20, 20, 20));
        card.MinimumSize = new Size(340, 0);
        card.Dock = DockStyle.Top;

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        // 1. Film Afişi + Salon Rozeti + Başlık + Süre/Tür
        var filmHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        filmHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78f));
        filmHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        filmHeader.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var posterBox = new RoundedPosterBox(_posterBitmap)
        {
            Size = new Size(64, 88),
            MinimumSize = new Size(64, 88),
            Margin = new Padding(0, 0, 14, 0)
        };

        var filmMetaStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        filmMetaStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        PanelControl hallPill = CreateHallBadge(map.HallName);
        hallPill.Margin = new Padding(0, 2, 0, 8);
        AddAutoRow(filmMetaStack, hallPill);

        string filmTitle = string.IsNullOrWhiteSpace(map.FilmSubtitle)
            ? map.FilmTitle
            : $"{map.FilmTitle}: {map.FilmSubtitle}";
        var titleLbl = CineSeatTheme.CreateLabel(filmTitle, 11.5f, CineSeatTheme.TextPrimary, FontStyle.Bold, wrap: true);
        titleLbl.Dock = DockStyle.Fill;
        titleLbl.Margin = new Padding(0, 0, 0, 4);
        AddAutoRow(filmMetaStack, titleLbl);

        string metaText = string.IsNullOrWhiteSpace(filmMetaLine) ? map.HallFormat : filmMetaLine;
        var metaLbl = CineSeatTheme.CreateLabel(metaText, 8.4f, CineSeatTheme.TextSecondary, wrap: true);
        metaLbl.Dock = DockStyle.Fill;
        AddAutoRow(filmMetaStack, metaLbl);

        filmHeader.Controls.Add(posterBox, 0, 0);
        filmHeader.Controls.Add(filmMetaStack, 1, 0);
        AddAutoRow(stack, filmHeader);

        AddAutoRow(stack, CreateDivider());

        // 2. Seans Saati / Bilet Türü / Bilet Adedi
        var detailsTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        detailsTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        detailsTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        string typeText = ticketType == TicketType.Student ? "Öğrenci (%25 İndirim)" : "Tam Bilet";
        AddKeyValueRow(detailsTable, "Seans Saati", map.StartTime.ToString("HH:mm", Tr), CineSeatTheme.GoldPrimary);
        AddKeyValueRow(detailsTable, "Bilet Türü", typeText, CineSeatTheme.TextPrimary);
        AddKeyValueRow(detailsTable, "Bilet Adedi", $"{selectedSeats.Count} Bilet", CineSeatTheme.TextPrimary);
        AddAutoRow(stack, detailsTable);

        AddAutoRow(stack, CreateDivider());

        // 3. Seçilen Koltuklar (fiyatlı rozetler)
        var seatsCaption = CineSeatTheme.CreateLabel("Seçilen Koltuklar", 8.6f, CineSeatTheme.TextMuted);
        seatsCaption.Margin = new Padding(0, 0, 0, 10);
        AddAutoRow(stack, seatsCaption);

        var chipsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = CardBg,
            Margin = Padding.Empty
        };

        foreach (SeatMapItemDto seat in selectedSeats)
        {
            decimal price = ticketType == TicketType.Student ? seat.StudentTicketPrice : seat.StandardTicketPrice;
            chipsFlow.Controls.Add(CreateSeatPriceChip(seat, price));
        }

        AddAutoRow(stack, chipsFlow);

        AddAutoRow(stack, CreateDivider());

        // 4. Ödenecek Toplam (bağımsız 2 sütunlu TableLayoutPanel: sol %100 etiket, sağ sabit 175px tutar)
        var totalRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = CardBg,
            Margin = new Padding(0, 6, 0, 14)
        };
        totalRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        totalRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175f));
        totalRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var totalCap = CineSeatTheme.CreateLabel("Ödenecek Toplam", 9.8f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        totalCap.AutoSizeMode = LabelAutoSizeMode.Default;
        totalCap.Anchor = AnchorStyles.Left;
        totalCap.Margin = new Padding(0, 4, 8, 4);

        var totalVal = CineSeatTheme.CreateLabel(totalFormatted, 14f, CineSeatTheme.GoldPrimary, FontStyle.Bold, HorzAlignment.Far);
        totalVal.AutoSizeMode = LabelAutoSizeMode.Default;
        totalVal.AutoSize = true;
        totalVal.Anchor = AnchorStyles.Right;
        totalVal.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
        totalVal.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        totalVal.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;
        totalVal.Padding = new Padding(0, 0, 6, 0);
        totalVal.Margin = new Padding(0, 2, 0, 2);

        totalRow.Controls.Add(totalCap, 0, 0);
        totalRow.Controls.Add(totalVal, 1, 0);
        AddAutoRow(stack, totalRow);

        // 5. Bilgilendirme notu (ayrı satırda)
        var note = CineSeatTheme.CreateLabel(
            "Ödeme onaylandığında seçilen koltuklar kalıcı olarak adınıza ayrılır ve PNR kodunuz oluşturulur.",
            8f,
            CineSeatTheme.TextMuted,
            wrap: true);
        note.Dock = DockStyle.Fill;
        note.Margin = new Padding(0, 4, 0, 0);
        AddAutoRow(stack, note);

        card.Controls.Add(stack);
        return card;
    }

    // ------------------------------------------------------------------ Layout Yardımcıları

    private static void AddAutoRow(TableLayoutPanel table, Control control)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control, 0, row);
    }

    private static TableLayoutPanel CreateTwoColumnGrid()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 16f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return grid;
    }

    private static PanelControl CreateRoundedCard(Padding padding)
    {
        var panel = new PanelControl
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = padding
        };
        panel.Appearance.BackColor = CardBg;
        panel.Appearance.Options.UseBackColor = true;
        panel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), 16);
            using var pen = new Pen(CardBorder, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(panel, 16);
        return panel;
    }

    private static TableLayoutPanel BuildFieldBlock(string caption, TextEdit edit, string placeholder)
    {
        var block = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        block.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        block.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        block.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));

        var label = CineSeatTheme.CreateLabel(caption, 8.6f, CineSeatTheme.TextSecondary, FontStyle.Bold);
        label.Dock = DockStyle.Fill;
        label.Margin = new Padding(0, 0, 0, 6);

        var wrapper = new BorderedInputHost(CardBg, InputBg, InputBorder, CineSeatTheme.GoldPrimary)
        {
            Dock = DockStyle.Fill,
            Height = 44,
            MinimumSize = new Size(0, 44),
            Padding = new Padding(12, 4, 12, 4)
        };

        edit.AutoSize = false;
        edit.Properties.AutoHeight = false;
        edit.MinimumSize = new Size(0, 36);
        edit.Height = 36;
        edit.Dock = DockStyle.Fill;
        edit.BorderStyle = BorderStyles.NoBorder;
        edit.Properties.NullValuePrompt = placeholder;
        edit.Properties.NullValuePromptShowForEmptyValue = true;
        edit.Properties.Appearance.BackColor = InputBg;
        edit.Properties.Appearance.ForeColor = CineSeatTheme.TextPrimary;
        edit.Properties.Appearance.Font = CineSeatTheme.CreateFont(9.5f);
        edit.Properties.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        edit.Properties.Appearance.Options.UseBackColor = true;
        edit.Properties.Appearance.Options.UseForeColor = true;
        edit.Properties.Appearance.Options.UseFont = true;
        edit.Properties.Appearance.Options.UseTextOptions = true;

        // macOS/Windows VM üzerinde AltGr+Q / Option+Q / Shift+2 ile '@' girişinin yutulmasını engelle
        edit.HandleCreated += (_, _) =>
        {
            if (edit.MaskBox is not null)
            {
                edit.MaskBox.ShortcutsEnabled = true;
            }
        };
        if (edit.MaskBox is not null)
        {
            edit.MaskBox.ShortcutsEnabled = true;
        }

        edit.Enter += (_, _) => wrapper.SetFocused(true);
        edit.Leave += (_, _) => wrapper.SetFocused(false);

        wrapper.Controls.Add(edit);

        block.Controls.Add(label, 0, 0);
        block.Controls.Add(wrapper, 0, 1);
        return block;
    }

    private sealed class BorderedInputHost : Panel
    {
        private readonly Color _outerBg;
        private readonly Color _fillBg;
        private readonly Color _normalBorder;
        private readonly Color _focusedBorder;
        private bool _focused;

        public BorderedInputHost(Color outerBg, Color fillBg, Color normalBorder, Color focusedBorder)
        {
            _outerBg = outerBg;
            _fillBg = fillBg;
            _normalBorder = normalBorder;
            _focusedBorder = focusedBorder;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);
            DoubleBuffered = true;
            BackColor = fillBg;
        }

        public void SetFocused(bool focused)
        {
            if (_focused != focused)
            {
                _focused = focused;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(_outerBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 8);
            using var fill = new SolidBrush(_fillBg);
            using var pen = new Pen(_focused ? _focusedBorder : _normalBorder, _focused ? 1.5f : 1f);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
    }

    private void FitHeightToContent(Panel scrollHost, TableLayoutPanel rootLayout)
    {
        scrollHost.PerformLayout();
        rootLayout.PerformLayout();

        int contentHeight = rootLayout.Height + scrollHost.Padding.Top + scrollHost.Padding.Bottom + 6;
        Rectangle workArea = Screen.FromControl(this).WorkingArea;
        int clampedHeight = Math.Clamp(contentHeight, 480, workArea.Height - 48);

        if (ClientSize.Height != clampedHeight)
        {
            ClientSize = new Size(ClientSize.Width, clampedHeight);
        }

        if (Owner is not null)
        {
            int x = Owner.Left + Math.Max(0, (Owner.Width - Width) / 2);
            int y = Owner.Top + Math.Max(0, (Owner.Height - Height) / 2);
            Location = new Point(
                Math.Clamp(x, workArea.Left, Math.Max(workArea.Left, workArea.Right - Width)),
                Math.Clamp(y, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - Height)));
        }
    }

    private static PanelControl CreateDivider()
    {
        var line = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 1,
            BorderStyle = BorderStyles.NoBorder,
            Margin = new Padding(0, 14, 0, 14)
        };
        line.Appearance.BackColor = DividerColor;
        line.Appearance.Options.UseBackColor = true;
        return line;
    }

    private static void AddKeyValueRow(TableLayoutPanel table, string caption, string value, Color valueColor)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var cap = CineSeatTheme.CreateLabel(caption, 8.8f, CineSeatTheme.TextMuted);
        cap.Margin = new Padding(0, 4, 16, 6);

        var val = CineSeatTheme.CreateLabel(value, 9.2f, valueColor, FontStyle.Bold, HorzAlignment.Far, wrap: true);
        val.Dock = DockStyle.Fill;
        val.Margin = new Padding(0, 4, 0, 6);

        table.Controls.Add(cap, 0, row);
        table.Controls.Add(val, 1, row);
    }

    private static PanelControl CreateHallBadge(string hallName)
    {
        using Font font = CineSeatTheme.CreateFont(7.8f, FontStyle.Bold);
        Size measured = TextRenderer.MeasureText(hallName, font);
        int width = Math.Min(260, measured.Width + 22);
        int height = Math.Max(24, measured.Height + 8);

        var pill = new PanelControl
        {
            Size = new Size(width, height),
            BorderStyle = BorderStyles.NoBorder
        };
        pill.Appearance.BackColor = Color.FromArgb(16, 34, 64);
        pill.Appearance.Options.UseBackColor = true;

        var lbl = CineSeatTheme.CreateLabel(hallName, 7.8f, Color.FromArgb(125, 211, 252), FontStyle.Bold, HorzAlignment.Center);
        lbl.AutoSizeMode = LabelAutoSizeMode.None;
        lbl.Dock = DockStyle.Fill;
        pill.Controls.Add(lbl);

        pill.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, pill.Width - 1, pill.Height - 1), height / 2);
            using var pen = new Pen(Color.FromArgb(37, 99, 175), 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(pill, height / 2);
        return pill;
    }

    private static PanelControl CreateSeatPriceChip(SeatMapItemDto seat, decimal price)
    {
        bool isVip = seat.Category == SeatCategory.Vip;
        string catLabel = isVip ? "VIP" : "Std";
        string priceText = CineSeatTheme.FormatPrice(price);
        string plainText = $"{seat.SeatCode}  {catLabel} • {priceText}";

        using Font font = CineSeatTheme.CreateFont(8.2f, FontStyle.Bold);
        Size measured = TextRenderer.MeasureText(plainText, font);
        int width = measured.Width + 24;
        int height = Math.Max(28, measured.Height + 10);

        Color bg = isVip ? Color.FromArgb(46, 33, 18) : Color.FromArgb(19, 35, 71);
        Color border = isVip ? Color.FromArgb(148, 94, 28) : Color.FromArgb(43, 91, 168);
        string codeHex = isVip ? "#F5B700" : "#FFFFFF";

        var chip = new PanelControl
        {
            Size = new Size(width, height),
            Margin = new Padding(0, 0, 8, 8),
            BorderStyle = BorderStyles.NoBorder
        };
        chip.Appearance.BackColor = bg;
        chip.Appearance.Options.UseBackColor = true;

        var lbl = CineSeatTheme.CreateLabel(
            $"<b><color={codeHex}>{seat.SeatCode}</color></b>  <color=#CBD5E1>{catLabel} • {priceText}</color>",
            8.1f,
            CineSeatTheme.TextPrimary,
            FontStyle.Regular,
            HorzAlignment.Center,
            html: true);
        lbl.AutoSizeMode = LabelAutoSizeMode.None;
        lbl.Dock = DockStyle.Fill;
        chip.Controls.Add(lbl);

        chip.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, chip.Width - 1, chip.Height - 1), 7);
            using var pen = new Pen(border, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(chip, 7);
        return chip;
    }

    // ------------------------------------------------------------------ Formatlama & Doğrulama

    private void OnCardNumberChanged(object? sender, EventArgs e)
    {
        if (_formattingCardNumber)
        {
            return;
        }

        string digits = new string(_cardNumberEdit.Text.Where(char.IsDigit).Take(16).ToArray());
        var groups = new List<string>();
        for (int i = 0; i < digits.Length; i += 4)
        {
            groups.Add(digits.Substring(i, Math.Min(4, digits.Length - i)));
        }

        string formatted = string.Join(" ", groups);
        if (_cardNumberEdit.Text != formatted)
        {
            _formattingCardNumber = true;
            _cardNumberEdit.Text = formatted;
            _cardNumberEdit.SelectionStart = formatted.Length;
            _formattingCardNumber = false;
        }

        _cardCanvas.SetCardNumber(digits);
    }

    private void OnExpiryChanged(object? sender, EventArgs e)
    {
        if (_formattingExpiry)
        {
            return;
        }

        string digits = new string(_expiryEdit.Text.Where(char.IsDigit).Take(4).ToArray());
        string formatted = digits.Length > 2
            ? $"{digits[..2]}/{digits[2..]}"
            : digits;

        if (_expiryEdit.Text != formatted)
        {
            _formattingExpiry = true;
            _expiryEdit.Text = formatted;
            _expiryEdit.SelectionStart = formatted.Length;
            _formattingExpiry = false;
        }

        _cardCanvas.SetExpiry(formatted);
    }

    private void OnConfirmClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CustomerName))
        {
            ShowWarning("Lütfen ad soyad bilginizi girin.");
            _nameEdit.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(CustomerEmail) || !CustomerEmail.Contains('@'))
        {
            ShowWarning("Lütfen geçerli bir e-posta adresi girin.");
            _emailEdit.Focus();
            return;
        }

        string cardDigits = new string(_cardNumberEdit.Text.Where(char.IsDigit).ToArray());
        if (cardDigits.Length != 16)
        {
            ShowWarning("Lütfen 16 haneli kart numaranızı girin.");
            _cardNumberEdit.Focus();
            return;
        }

        string expDigits = new string(_expiryEdit.Text.Where(char.IsDigit).ToArray());
        if (expDigits.Length != 4
            || !int.TryParse(expDigits[..2], out int month)
            || month < 1 || month > 12)
        {
            ShowWarning("Lütfen geçerli bir son kullanma tarihi (AA/YY) girin.");
            _expiryEdit.Focus();
            return;
        }

        string cvvDigits = new string(_cvvEdit.Text.Where(char.IsDigit).ToArray());
        if (cvvDigits.Length < 3)
        {
            ShowWarning("Lütfen en az 3 haneli CVV güvenlik kodunu girin.");
            _cvvEdit.Focus();
            return;
        }

        DialogResult = DialogResult.OK;
    }

    private void ShowWarning(string message)
    {
        XtraMessageBox.Show(
            this,
            message,
            "CineSeat – Ödeme Bilgileri",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            return true;
        }

        // AltGr (Ctrl+Alt) kombinasyonlarını (özellikle macOS/Windows VM'de Option+Q / AltGr+Q -> '@') yutma
        if ((keyData & (Keys.Control | Keys.Alt)) == (Keys.Control | Keys.Alt))
        {
            return false;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _posterBitmap?.Dispose();
        }

        base.Dispose(disposing);
    }

    private static Bitmap LoadPosterThumbnail(string filmTitle, string? filmSubtitle)
    {
        if (PosterSlugByTitle.TryGetValue(filmTitle.Trim(), out string? slug))
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Posters", $"{slug}.jpg");
            if (File.Exists(path))
            {
                try
                {
                    using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using Image raw = Image.FromStream(fs);
                    return new Bitmap(raw);
                }
                catch
                {
                    // Yedek görsele düşülür.
                }
            }
        }

        return FilmArtworkGenerator.RenderMovieScene(filmTitle, filmSubtitle, "Sinema", new Size(200, 280));
    }

    // ------------------------------------------------------------------ Canlı Önizlemeli CINEMAPAY Kartı (DPI Oranlı)

    private sealed class CinemaPayCardCanvas : Control
    {
        private string _cardDigits = string.Empty;
        private string _cardHolder = "AD SOYAD";
        private string _expiry = "AA/YY";

        public CinemaPayCardCanvas()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);
            BackColor = CardBg;
        }

        public void SetCardNumber(string digits)
        {
            _cardDigits = digits ?? string.Empty;
            Invalidate();
        }

        public void SetCardHolder(string name)
        {
            _cardHolder = string.IsNullOrWhiteSpace(name)
                ? "AD SOYAD"
                : name.Trim().ToUpper(Tr);
            Invalidate();
        }

        public void SetExpiry(string expiry)
        {
            _expiry = string.IsNullOrWhiteSpace(expiry) ? "AA/YY" : expiry;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(CardBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = Width;
            int h = Height;
            var rect = new Rectangle(1, 1, w - 3, h - 3);
            using GraphicsPath cardPath = CineSeatTheme.CreateRoundedRectanglePath(rect, 14);

            using (var grad = new LinearGradientBrush(
                rect,
                Color.FromArgb(20, 29, 56),
                Color.FromArgb(29, 22, 62),
                32f))
            {
                g.FillPath(grad, cardPath);
            }

            using (var glowPath = new GraphicsPath())
            {
                glowPath.AddEllipse(w - (int)(w * 0.42f), -(int)(h * 0.2f), (int)(w * 0.52f), (int)(h * 0.72f));
                using var glow = new PathGradientBrush(glowPath)
                {
                    CenterColor = Color.FromArgb(32, 99, 102, 241),
                    SurroundColors = new[] { Color.FromArgb(0, 29, 22, 62) }
                };
                g.SetClip(cardPath);
                g.FillPath(glow, glowPath);
                g.ResetClip();
            }

            using (var border = new Pen(Color.FromArgb(56, 70, 102), 1.2f))
            {
                g.DrawPath(border, cardPath);
            }

            int padX = (int)(w * 0.065f);
            int topY = (int)(h * 0.11f);

            // Altın EMV çip (sol üst)
            DrawEmvChip(g, new Rectangle(padX, topY, (int)(w * 0.105f), (int)(h * 0.135f)));

            // CINEMAPAY logosu (sağ üst)
            using (Font brandFont = new Font("Segoe UI", h * 0.068f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var brandBrush = new SolidBrush(CineSeatTheme.GoldPrimary))
            using (var sfRight = new StringFormat { Alignment = StringAlignment.Far })
            {
                g.DrawString("CINEMAPAY", brandFont, brandBrush, new RectangleF(w * 0.45f, topY + 2, (w * 0.55f) - padX, h * 0.14f), sfRight);
            }

            // 4'lü kart numarası / maskeli noktalar (orta)
            string padded = _cardDigits.PadRight(16, '•');
            string displayNumber = $"{padded[..4]}  {padded[4..8]}  {padded[8..12]}  {padded[12..16]}";
            using (Font numFont = new Font("Consolas", h * 0.098f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var numBrush = new SolidBrush(Color.FromArgb(248, 250, 252)))
            using (var sfMid = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.DrawString(displayNumber, numFont, numBrush, new RectangleF(padX, h * 0.40f, w - (padX * 2), h * 0.22f), sfMid);
            }

            // Alt etiketler ve değerler (gerçek metin yüksekliği ölçülerek ≥20px aralıkla çizilir)
            using Font capFont = new Font("Segoe UI", Math.Max(10f, h * 0.052f), FontStyle.Bold, GraphicsUnit.Pixel);
            using Font valFont = new Font("Segoe UI", Math.Max(13f, h * 0.072f), FontStyle.Bold, GraphicsUnit.Pixel);
            using var capBrush = new SolidBrush(Color.FromArgb(148, 163, 184));
            using var valBrush = new SolidBrush(Color.FromArgb(248, 250, 252));

            float capH = g.MeasureString("KART SAHİBİ", capFont).Height;
            float valH = g.MeasureString("AD SOYAD", valFont).Height;
            float bottomPad = Math.Max(14f, h * 0.08f);
            float valY = h - bottomPad - valH;
            float capY = valY - Math.Max(capH + 4f, 20f);
            float holderW = (w - (padX * 2)) * 0.64f;

            g.DrawString("KART SAHİBİ", capFont, capBrush, new RectangleF(padX, capY, holderW, capH + 2f));
            using (var sfTrim = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(_cardHolder, valFont, valBrush, new RectangleF(padX, valY, holderW, valH + 2f), sfTrim);
            }

            using var sfFar = new StringFormat { Alignment = StringAlignment.Far };
            float expLeft = padX + holderW;
            float expW = (w - (padX * 2)) - holderW;
            g.DrawString("SON KULLANMA", capFont, capBrush, new RectangleF(expLeft, capY, expW, capH + 2f), sfFar);
            g.DrawString(_expiry, valFont, valBrush, new RectangleF(expLeft, valY, expW, valH + 2f), sfFar);
        }

        private static void DrawEmvChip(Graphics g, Rectangle rect)
        {
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 5);
            using (var grad = new LinearGradientBrush(
                rect,
                Color.FromArgb(250, 204, 21),
                Color.FromArgb(217, 119, 6),
                LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(grad, path);
            }

            using var linePen = new Pen(Color.FromArgb(146, 64, 14), 1f);
            g.DrawPath(linePen, path);
            g.DrawLine(linePen, rect.Left + (rect.Width / 3), rect.Top, rect.Left + (rect.Width / 3), rect.Bottom);
            g.DrawLine(linePen, rect.Right - (rect.Width / 3), rect.Top, rect.Right - (rect.Width / 3), rect.Bottom);
            g.DrawLine(linePen, rect.Left, rect.Top + (rect.Height / 2), rect.Right, rect.Top + (rect.Height / 2));
        }
    }

    private sealed class RoundedPosterBox : Control
    {
        private readonly Bitmap? _image;

        public RoundedPosterBox(Bitmap? image)
        {
            _image = image;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint,
                true);
            BackColor = CardBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(CardBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 8);
            g.SetClip(path);

            if (_image is not null)
            {
                float targetRatio = (float)Width / Height;
                float imgRatio = (float)_image.Width / _image.Height;
                Rectangle src = imgRatio > targetRatio
                    ? new Rectangle((_image.Width - (int)(_image.Height * targetRatio)) / 2, 0, (int)(_image.Height * targetRatio), _image.Height)
                    : new Rectangle(0, 0, _image.Width, (int)(_image.Width / targetRatio));
                g.DrawImage(_image, rect, src, GraphicsUnit.Pixel);
            }

            g.ResetClip();
            using var border = new Pen(Color.FromArgb(45, 58, 84), 1f);
            g.DrawPath(border, path);
        }
    }
}
