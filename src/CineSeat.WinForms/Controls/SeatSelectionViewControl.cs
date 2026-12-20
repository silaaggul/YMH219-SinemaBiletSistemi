using System.Drawing.Drawing2D;
using System.Globalization;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;
using CineSeat.WinForms.Forms;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public sealed class SeatSelectionViewControl : XtraUserControl
{
    private const int SeatWidth = 42;
    private const int SeatHeight = 38;
    private const int SeatGap = 8;
    private const int AisleExtra = 34;
    private const int LabelColumnWidth = 30;
    private const int RowGap = 10;

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private readonly ScopedServiceRunner _runner;
    private readonly ScreeningSummaryDto _screening;
    private readonly ScrollablePage _page = new();
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SimpleButton> _seatButtons = new(StringComparer.Ordinal);

    private ScreeningSeatMapDto? _map;
    private TicketType _ticketType = TicketType.Standard;
    private bool _isBusy;

    private PanelControl _seatGridHost = null!;
    private FlowLayoutPanel _legendFlow = null!;
    private LabelControl _filmValue = null!;
    private LabelControl _hallValue = null!;
    private LabelControl _timeValue = null!;
    private LabelControl _countLabel = null!;
    private LabelControl _seatsValue = null!;
    private LabelControl _totalValue = null!;
    private LabelControl _studentSubtitle = null!;
    private PanelControl _fullCard = null!;
    private PanelControl _studentCard = null!;
    private SimpleButton _payButton = null!;

    public event EventHandler<int>? BackRequested;

    public SeatSelectionViewControl(ScopedServiceRunner runner, ScreeningSummaryDto screening)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _screening = screening ?? throw new ArgumentNullException(nameof(screening));

        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;

        _page.AddRow(BuildTopBar());
        _page.AddRow(BuildMainArea());
        Controls.Add(_page);
    }

    public async Task LoadAsync()
    {
        ScreeningSeatMapDto map = await _runner.RunAsync<IScreeningService, ScreeningSeatMapDto>(
            service => service.GetScreeningSeatMapAsync(_screening.ScreeningId));
        Bind(map);
    }

    // ------------------------------------------------------------------ Yerleşim

    private PanelControl BuildTopBar()
    {
        var bar = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(40, 22, 40, 4)
        };
        bar.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        bar.Appearance.Options.UseBackColor = true;

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = CineSeatTheme.BackgroundPrimary
        };

        var backButton = new SimpleButton { Text = "←  Seans Seçimine Dön", Margin = new Padding(0, 0, 16, 0) };
        CineSeatTheme.StyleSecondaryOutlineButton(backButton, 9f, 16, 16, 34);
        backButton.Click += (_, _) => BackRequested?.Invoke(this, _screening.FilmId);

        string subtitle = string.IsNullOrWhiteSpace(_screening.HallName) ? string.Empty : $"  •  {_screening.HallName}";
        LabelControl title = CineSeatTheme.CreateLabel(
            $"<b><color=#FFFFFF>Koltuk Seçimi</color></b><color=#94A3B8>{subtitle}</color>",
            13f,
            CineSeatTheme.TextPrimary,
            html: true);
        title.Margin = new Padding(0, 5, 0, 0);

        flow.Controls.Add(backButton);
        flow.Controls.Add(title);
        bar.Controls.Add(flow);
        return bar;
    }

    private PanelControl BuildMainArea()
    {
        var area = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(40, 14, 40, 40)
        };
        area.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        area.Appearance.Options.UseBackColor = true;

        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 410f));

        TablePanel seatArea = BuildSeatArea();
        seatArea.Margin = new Padding(0, 0, 28, 0);
        PanelControl summary = BuildSummaryCard();

        table.Controls.Add(seatArea);
        table.SetCell(seatArea, 0, 0);
        table.Controls.Add(summary);
        table.SetCell(summary, 0, 1);

        area.Controls.Add(table);
        return area;
    }

    private TablePanel BuildSeatArea()
    {
        var area = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        area.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        // Perde
        var screen = new PanelControl
        {
            Dock = DockStyle.Fill,
            Height = 70,
            BorderStyle = BorderStyles.NoBorder
        };
        screen.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        screen.Appearance.Options.UseBackColor = true;
        screen.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle((int)(screen.Width * 0.08), 14, (int)(screen.Width * 0.84), 120);
            using var glow = new Pen(Color.FromArgb(55, 56, 189, 248), 10f);
            using var line = new Pen(Color.FromArgb(56, 189, 248), 3f);
            e.Graphics.DrawArc(glow, rect, 205, 130);
            e.Graphics.DrawArc(line, rect, 205, 130);
        };
        area.AddAutoRow(screen);

        LabelControl screenCaption = CineSeatTheme.CreateLabel(
            "S İ N E M A   P E R D E S İ",
            8.5f,
            CineSeatTheme.TextMuted,
            FontStyle.Bold,
            HorzAlignment.Center);
        screenCaption.Dock = DockStyle.Fill;
        screenCaption.AutoSizeMode = LabelAutoSizeMode.Vertical;
        area.AddAutoRow(screenCaption, new Padding(0, 0, 0, 22));

        // Koltuk ızgarası (ortalanır)
        _seatGridHost = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Anchor = AnchorStyles.None,
            Size = new Size(400, 300)
        };
        _seatGridHost.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        _seatGridHost.Appearance.Options.UseBackColor = true;
        area.AddAutoRow(_seatGridHost);

        area.AddAutoRow(CineSeatTheme.CreateDivider(), new Padding(0, 22, 0, 14));

        // Açıklama (legend)
        _legendFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Anchor = AnchorStyles.None,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        area.AddAutoRow(_legendFlow);

        return area;
    }

    private PanelControl BuildSummaryCard()
    {
        var card = new PanelControl
        {
            Dock = DockStyle.Top,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(26, 24, 26, 24),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        card.Appearance.BackColor = CineSeatTheme.SurfaceCard;
        card.Appearance.Options.UseBackColor = true;
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 16);
            using var pen = new Pen(CineSeatTheme.BorderSubtle, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 16);

        var stack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.SurfaceCard
        };
        stack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        // Başlık + bilet sayısı
        var header = NewTwoColumnTable(TablePanelEntityStyle.AutoSize, TablePanelEntityStyle.Relative, swap: true);
        LabelControl title = CineSeatTheme.CreateLabel("Bilet Özeti", 14f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        _countLabel = CineSeatTheme.CreateLabel("0 Bilet", 9f, CineSeatTheme.GoldPrimary, FontStyle.Bold, HorzAlignment.Far);
        _countLabel.Anchor = AnchorStyles.Right;
        header.Controls.Add(title);
        header.SetCell(title, 0, 0);
        header.Controls.Add(_countLabel);
        header.SetCell(_countLabel, 0, 1);
        stack.AddAutoRow(header);

        stack.AddAutoRow(CineSeatTheme.CreateDivider());

        // Film / Salon / Seans
        var info = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.SurfaceCard
        };
        info.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        info.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        _filmValue = AddInfoRow(info, 0, "Film", CineSeatTheme.TextPrimary);
        _hallValue = AddInfoRow(info, 1, "Salon", CineSeatTheme.TextPrimary);
        _timeValue = AddInfoRow(info, 2, "Seans", CineSeatTheme.GoldPrimary);
        stack.AddAutoRow(info);

        stack.AddAutoRow(CineSeatTheme.CreateDivider());

        // Bilet tipi
        stack.AddAutoRow(CineSeatTheme.CreateLabel("Bilet Tipi", 9f, CineSeatTheme.TextSecondary));
        var types = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.SurfaceCard
        };
        types.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        types.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        types.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        _fullCard = CreateTicketTypeCard(TicketType.Standard, "Tam Bilet", "Standart Tarife", out _);
        _studentCard = CreateTicketTypeCard(TicketType.Student, "Öğrenci", "%25 İndirimli", out _studentSubtitle);
        _fullCard.Margin = new Padding(0, 0, 5, 0);
        _fullCard.Appearance.BackColor = CineSeatTheme.GoldSoftFill;
        _studentCard.Margin = new Padding(5, 0, 0, 0);
        types.Controls.Add(_fullCard);
        types.SetCell(_fullCard, 0, 0);
        types.Controls.Add(_studentCard);
        types.SetCell(_studentCard, 0, 1);
        stack.AddAutoRow(types, new Padding(0, 8, 0, 0));

        stack.AddAutoRow(CineSeatTheme.CreateDivider());

        // Seçilen koltuklar
        stack.AddAutoRow(CineSeatTheme.CreateLabel("Seçilen Koltuklar", 9f, CineSeatTheme.TextSecondary));
        _seatsValue = CineSeatTheme.CreateLabel(
            "Henüz koltuk seçilmedi",
            10f,
            CineSeatTheme.TextMuted,
            FontStyle.Italic,
            wrap: true);
        _seatsValue.Dock = DockStyle.Fill;
        stack.AddAutoRow(_seatsValue, new Padding(0, 6, 0, 0));

        stack.AddAutoRow(CineSeatTheme.CreateDivider());

        // Toplam tutar
        var totalRow = NewTwoColumnTable(TablePanelEntityStyle.Relative, TablePanelEntityStyle.AutoSize, swap: false);
        LabelControl totalCaption = CineSeatTheme.CreateLabel("Toplam Tutar", 11f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        _totalValue = CineSeatTheme.CreateLabel(
            CineSeatTheme.FormatPrice(0m),
            22f,
            CineSeatTheme.GoldPrimary,
            FontStyle.Bold,
            HorzAlignment.Far);
        _totalValue.Anchor = AnchorStyles.Right;
        totalRow.Controls.Add(totalCaption);
        totalRow.SetCell(totalCaption, 0, 0);
        totalRow.Controls.Add(_totalValue);
        totalRow.SetCell(_totalValue, 0, 1);
        stack.AddAutoRow(totalRow);

        stack.AddAutoRow(CineSeatTheme.CreateDivider());

        // Ödemeye geç
        _payButton = new SimpleButton { Text = "Ödemeye Geç  ›", Dock = DockStyle.Fill, Enabled = false };
        CineSeatTheme.StylePrimaryGoldButton(_payButton, 11f, 12, 20, 48);
        _payButton.AppearanceDisabled.BackColor = Color.FromArgb(31, 41, 63);
        _payButton.AppearanceDisabled.ForeColor = CineSeatTheme.TextMuted;
        _payButton.AppearanceDisabled.Options.UseBackColor = true;
        _payButton.AppearanceDisabled.Options.UseForeColor = true;
        _payButton.Click += OnPayClicked;
        stack.AddAutoRow(_payButton);

        LabelControl note = CineSeatTheme.CreateLabel(
            "Ödeme adımına geçerek müşteri bilgilerinizi girebilir ve PNR kodlu biletinizi oluşturabilirsiniz.",
            8f,
            CineSeatTheme.TextMuted,
            wrap: true);
        note.Dock = DockStyle.Fill;
        stack.AddAutoRow(note, new Padding(0, 10, 0, 0));

        card.Controls.Add(stack);
        return card;
    }

    private static TablePanel NewTwoColumnTable(
        TablePanelEntityStyle firstStyle,
        TablePanelEntityStyle secondStyle,
        bool swap)
    {
        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.SurfaceCard
        };
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        table.Columns.Add(new TablePanelColumn(swap ? TablePanelEntityStyle.Relative : firstStyle, 1f));
        table.Columns.Add(new TablePanelColumn(swap ? TablePanelEntityStyle.AutoSize : secondStyle, 1f));
        return table;
    }

    private static LabelControl AddInfoRow(TablePanel table, int rowIndex, string caption, Color valueColor)
    {
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));

        LabelControl captionLabel = CineSeatTheme.CreateLabel(caption, 9f, CineSeatTheme.TextSecondary);
        captionLabel.Margin = new Padding(0, 4, 16, 8);

        LabelControl valueLabel = CineSeatTheme.CreateLabel(
            "-",
            9.5f,
            valueColor,
            FontStyle.Bold,
            HorzAlignment.Far,
            wrap: true);
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.Margin = new Padding(0, 4, 0, 8);

        table.Controls.Add(captionLabel);
        table.SetCell(captionLabel, rowIndex, 0);
        table.Controls.Add(valueLabel);
        table.SetCell(valueLabel, rowIndex, 1);
        return valueLabel;
    }

    private PanelControl CreateTicketTypeCard(
        TicketType type,
        string title,
        string subtitle,
        out LabelControl subtitleLabel)
    {
        var card = new PanelControl
        {
            Dock = DockStyle.Fill,
            Height = 58,
            BorderStyle = BorderStyles.NoBorder
        };
        card.Appearance.BackColor = CineSeatTheme.SurfaceElevated;
        card.Appearance.Options.UseBackColor = true;

        LabelControl titleLabel = CineSeatTheme.CreateLabel(title, 10f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        titleLabel.Location = new Point(14, 9);
        subtitleLabel = CineSeatTheme.CreateLabel(subtitle, 8f, CineSeatTheme.TextSecondary);
        subtitleLabel.Location = new Point(14, 32);

        card.Controls.Add(titleLabel);
        card.Controls.Add(subtitleLabel);

        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            bool isSelected = _ticketType == type;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 10);
            using var pen = new Pen(isSelected ? CineSeatTheme.GoldPrimary : CineSeatTheme.BorderSubtle, isSelected ? 1.6f : 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 10);

        ControlInteraction.Wire(card, () => SetTicketType(type));
        return card;
    }

    // ------------------------------------------------------------------ Veri bağlama

    private void Bind(ScreeningSeatMapDto map)
    {
        _map = map;

        // Dolu hale gelen veya artık var olmayan koltukları seçimden çıkar
        _selected.RemoveWhere(code => !map.Seats.Any(s => s.SeatCode == code && !s.IsBooked));

        string film = string.IsNullOrWhiteSpace(map.FilmSubtitle) ? map.FilmTitle : $"{map.FilmTitle} {map.FilmSubtitle}";
        _filmValue.Text = film;
        _hallValue.Text = map.HallName;
        _timeValue.Text = $"{map.StartTime.ToString("dd MMMM", Tr)}  •  {map.StartTime.ToString("HH:mm", Tr)}";
        _studentSubtitle.Text = $"%{(map.StudentDiscountRate * 100m):0} İndirimli";

        BuildSeatGrid(map);
        BuildLegend(map);
        RefreshSummary();
    }

    private void BuildSeatGrid(ScreeningSeatMapDto map)
    {
        _seatGridHost.SuspendLayout();

        foreach (Control existing in _seatGridHost.Controls.Cast<Control>().ToList())
        {
            existing.Dispose();
        }

        _seatGridHost.Controls.Clear();
        _seatButtons.Clear();

        int perRow = map.SeatsPerRow;
        int half = perRow / 2;
        int seatsBlockWidth = (perRow * SeatWidth) + ((perRow - 1) * SeatGap) + AisleExtra;
        int totalWidth = LabelColumnWidth + 8 + seatsBlockWidth + 8 + LabelColumnWidth;
        int totalHeight = (map.RowCount * (SeatHeight + RowGap)) - RowGap;
        _seatGridHost.Size = new Size(totalWidth, totalHeight);

        var rows = map.Seats
            .GroupBy(s => s.RowLabel)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();

        for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            int y = rowIndex * (SeatHeight + RowGap);
            string rowLabel = rows[rowIndex].Key;

            _seatGridHost.Controls.Add(CreateRowLabel(rowLabel, new Point(0, y)));
            _seatGridHost.Controls.Add(CreateRowLabel(rowLabel, new Point(totalWidth - LabelColumnWidth, y)));

            foreach (SeatMapItemDto seat in rows[rowIndex].OrderBy(s => s.SeatNumber))
            {
                int column = seat.SeatNumber - 1;
                int x = LabelColumnWidth + 8
                    + (column * (SeatWidth + SeatGap))
                    + (column >= half ? AisleExtra : 0);

                SimpleButton button = CreateSeatButton(seat, new Point(x, y));
                _seatButtons[seat.SeatCode] = button;
                _seatGridHost.Controls.Add(button);
            }
        }

        _seatGridHost.ResumeLayout(performLayout: true);
    }

    private static LabelControl CreateRowLabel(string text, Point location)
    {
        LabelControl label = CineSeatTheme.CreateLabel(text, 9f, CineSeatTheme.TextSecondary, FontStyle.Bold, HorzAlignment.Center);
        label.AutoSizeMode = LabelAutoSizeMode.None;
        label.Size = new Size(LabelColumnWidth, SeatHeight);
        label.Location = location;
        return label;
    }

    private SimpleButton CreateSeatButton(SeatMapItemDto seat, Point location)
    {
        var button = new SimpleButton
        {
            Text = seat.SeatNumber.ToString(CultureInfo.InvariantCulture),
            Size = new Size(SeatWidth, SeatHeight),
            Location = location,
            Tag = seat.SeatCode
        };
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.UltraFlat;
        button.AllowFocus = false;
        button.Appearance.Font = CineSeatTheme.CreateFont(9.5f, FontStyle.Bold);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseTextOptions = true;
        CineSeatTheme.AttachRoundedRegion(button, 8);

        ApplySeatStyle(button, seat);

        if (!seat.IsBooked)
        {
            button.Click += (_, _) => ToggleSeat(seat);
        }

        return button;
    }

    private void ApplySeatStyle(SimpleButton button, SeatMapItemDto seat)
    {
        bool selected = _selected.Contains(seat.SeatCode);
        Color back;
        Color border;
        Color fore;
        Color hoverBack;

        if (seat.IsBooked)
        {
            back = Color.FromArgb(21, 27, 40);
            border = Color.FromArgb(32, 40, 58);
            fore = Color.FromArgb(71, 85, 105);
            hoverBack = back;
            button.Cursor = Cursors.Default;
            button.ToolTip = $"{seat.SeatCode} – Dolu";
        }
        else
        {
            if (selected)
            {
                back = CineSeatTheme.GoldPrimary;
                border = CineSeatTheme.GoldHover;
                fore = CineSeatTheme.BackgroundPrimary;
                hoverBack = CineSeatTheme.GoldHover;
            }
            else if (seat.Category == SeatCategory.Vip)
            {
                back = Color.FromArgb(58, 36, 18);
                border = Color.FromArgb(217, 119, 6);
                fore = Color.FromArgb(253, 186, 116);
                hoverBack = Color.FromArgb(82, 50, 22);
            }
            else
            {
                back = Color.FromArgb(20, 36, 72);
                border = Color.FromArgb(59, 130, 246);
                fore = Color.White;
                hoverBack = Color.FromArgb(28, 52, 100);
            }

            decimal price = _ticketType == TicketType.Student ? seat.StudentTicketPrice : seat.StandardTicketPrice;
            string category = seat.Category == SeatCategory.Vip ? "VIP" : "Standart";
            button.ToolTip = $"{seat.SeatCode} – {category} – {CineSeatTheme.FormatPrice(price)}";
            button.Cursor = Cursors.Hand;
        }

        button.Appearance.BackColor = back;
        button.Appearance.BorderColor = border;
        button.Appearance.ForeColor = fore;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseForeColor = true;

        button.AppearanceHovered.BackColor = hoverBack;
        button.AppearanceHovered.BorderColor = border;
        button.AppearanceHovered.ForeColor = fore;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;

        button.AppearancePressed.BackColor = hoverBack;
        button.AppearancePressed.BorderColor = border;
        button.AppearancePressed.ForeColor = fore;
        button.AppearancePressed.Options.UseBackColor = true;
        button.AppearancePressed.Options.UseBorderColor = true;
        button.AppearancePressed.Options.UseForeColor = true;
    }

    private void BuildLegend(ScreeningSeatMapDto map)
    {
        foreach (Control existing in _legendFlow.Controls.Cast<Control>().ToList())
        {
            existing.Dispose();
        }

        _legendFlow.Controls.Clear();

        AddLegendItem(
            Color.FromArgb(20, 36, 72),
            Color.FromArgb(59, 130, 246),
            $"Boş (Standart – {CineSeatTheme.FormatPrice(map.StandardSeatPrice)})");
        AddLegendItem(
            Color.FromArgb(58, 36, 18),
            Color.FromArgb(217, 119, 6),
            $"Boş (VIP – {CineSeatTheme.FormatPrice(map.VipSeatPrice)})");
        AddLegendItem(CineSeatTheme.GoldPrimary, CineSeatTheme.GoldHover, "Seçili");
        AddLegendItem(Color.FromArgb(21, 27, 40), Color.FromArgb(32, 40, 58), "Dolu");
    }

    private void AddLegendItem(Color back, Color border, string text)
    {
        var swatch = new PanelControl
        {
            Size = new Size(16, 16),
            BorderStyle = BorderStyles.NoBorder,
            Margin = new Padding(0, 3, 8, 0)
        };
        swatch.Appearance.BackColor = back;
        swatch.Appearance.Options.UseBackColor = true;
        swatch.Paint += (_, e) =>
        {
            using var pen = new Pen(border, 1.5f);
            e.Graphics.DrawRectangle(pen, 0, 0, swatch.Width - 1, swatch.Height - 1);
        };
        CineSeatTheme.AttachRoundedRegion(swatch, 4);

        LabelControl label = CineSeatTheme.CreateLabel(text, 8.5f, CineSeatTheme.TextSecondary);
        label.Margin = new Padding(0, 2, 22, 0);

        _legendFlow.Controls.Add(swatch);
        _legendFlow.Controls.Add(label);
    }

    // ------------------------------------------------------------------ Etkileşim

    private void ToggleSeat(SeatMapItemDto seat)
    {
        if (_isBusy || seat.IsBooked)
        {
            return;
        }

        if (!_selected.Add(seat.SeatCode))
        {
            _selected.Remove(seat.SeatCode);
        }

        if (_seatButtons.TryGetValue(seat.SeatCode, out SimpleButton? button))
        {
            ApplySeatStyle(button, seat);
        }

        RefreshSummary();
    }

    private void SetTicketType(TicketType type)
    {
        if (_ticketType == type)
        {
            return;
        }

        _ticketType = type;
        _fullCard.Appearance.BackColor = type == TicketType.Standard ? CineSeatTheme.GoldSoftFill : CineSeatTheme.SurfaceElevated;
        _studentCard.Appearance.BackColor = type == TicketType.Student ? CineSeatTheme.GoldSoftFill : CineSeatTheme.SurfaceElevated;
        _fullCard.Invalidate();
        _studentCard.Invalidate();

        // Tooltip fiyatlarını yeni tarifeye göre güncelle
        if (_map is not null)
        {
            foreach (SeatMapItemDto seat in _map.Seats)
            {
                if (_seatButtons.TryGetValue(seat.SeatCode, out SimpleButton? button))
                {
                    ApplySeatStyle(button, seat);
                }
            }
        }

        RefreshSummary();
    }

    private List<SeatMapItemDto> GetSelectedSeats()
    {
        if (_map is null)
        {
            return new List<SeatMapItemDto>();
        }

        return _map.Seats
            .Where(s => _selected.Contains(s.SeatCode))
            .OrderBy(s => s.RowLabel, StringComparer.Ordinal)
            .ThenBy(s => s.SeatNumber)
            .ToList();
    }

    private decimal CalculateTotal(IEnumerable<SeatMapItemDto> seats)
    {
        // Fiyatlar Domain kurallarıyla (salon çarpanı + %25 öğrenci indirimi) servis tarafından hesaplanmıştır.
        return seats.Sum(s => _ticketType == TicketType.Student ? s.StudentTicketPrice : s.StandardTicketPrice);
    }

    private void RefreshSummary()
    {
        List<SeatMapItemDto> picked = GetSelectedSeats();

        _countLabel.Text = $"{picked.Count} Bilet";
        _totalValue.Text = CineSeatTheme.FormatPrice(CalculateTotal(picked));

        if (picked.Count == 0)
        {
            _seatsValue.Text = "Henüz koltuk seçilmedi";
            _seatsValue.Appearance.Font = CineSeatTheme.CreateFont(10f, FontStyle.Italic);
            _seatsValue.Appearance.ForeColor = CineSeatTheme.TextMuted;
        }
        else
        {
            _seatsValue.Text = string.Join(", ", picked.Select(s => s.SeatCode));
            _seatsValue.Appearance.Font = CineSeatTheme.CreateFont(10.5f, FontStyle.Bold);
            _seatsValue.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
        }

        _payButton.Enabled = picked.Count > 0 && !_isBusy;
    }

    private async void OnPayClicked(object? sender, EventArgs e)
    {
        if (_map is null || _isBusy)
        {
            return;
        }

        List<SeatMapItemDto> picked = GetSelectedSeats();
        if (picked.Count == 0)
        {
            return;
        }

        decimal total = CalculateTotal(picked);
        string ticketTypeText = _ticketType == TicketType.Student ? "Öğrenci" : "Tam Bilet";
        string summary =
            $"Film: {_filmValue.Text}\n"
            + $"Salon: {_map.HallName}\n"
            + $"Seans: {_timeValue.Text}\n"
            + $"Bilet Tipi: {ticketTypeText}\n"
            + $"Koltuklar: {string.Join(", ", picked.Select(s => s.SeatCode))}";

        using var checkout = new CheckoutForm(summary, CineSeatTheme.FormatPrice(total));
        if (checkout.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        var request = new CreateBookingRequest(
            ScreeningId: _map.ScreeningId,
            SeatCodes: picked.Select(s => s.SeatCode).ToList(),
            CustomerFullName: checkout.CustomerName,
            CustomerEmail: checkout.CustomerEmail,
            CustomerPhoneNumber: checkout.CustomerPhone,
            TicketType: _ticketType,
            MarkAsPaidImmediately: true);

        SetBusy(true);
        try
        {
            IReadOnlyList<TicketDto> tickets = await _runner.RunAsync<IBookingService, IReadOnlyList<TicketDto>>(
                service => service.CreateBookingAsync(request));

            _selected.Clear();
            await LoadAsync();

            string lines = string.Join(
                "\n",
                tickets.Select(t => $"{t.PnrCode}  –  Koltuk {t.SeatCode}  –  {CineSeatTheme.FormatPrice(t.FinalPrice)}"));
            XtraMessageBox.Show(
                FindForm(),
                $"Biletiniz başarıyla oluşturuldu!\n\n{lines}\n\nToplam: {CineSeatTheme.FormatPrice(tickets.Sum(t => t.FinalPrice))}\n\nPNR kodunuzu saklayın.",
                "CineSeat – Bilet Oluşturuldu",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (SeatAlreadyBookedException ex)
        {
            await ReloadAfterErrorAsync();
            ShowError($"{ex.Message}\nKoltuk haritası güncellendi, lütfen başka bir koltuk seçin.", "Koltuk Dolu");
        }
        catch (CineSeatException ex)
        {
            ShowError(ex.Message, "Bilet Oluşturulamadı");
        }
        catch (Exception ex)
        {
            await ReloadAfterErrorAsync();
            ShowError(
                $"Bilet oluşturulurken beklenmeyen bir hata oluştu:\n{ex.Message}",
                "Beklenmeyen Hata");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task ReloadAfterErrorAsync()
    {
        try
        {
            await LoadAsync();
        }
        catch
        {
            // Yeniden yükleme başarısız olursa mevcut harita korunur.
        }
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        UseWaitCursor = busy;
        RefreshSummary();
    }

    private void ShowError(string message, string title)
    {
        XtraMessageBox.Show(
            FindForm(),
            message,
            $"CineSeat – {title}",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }
}
