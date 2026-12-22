using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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
    private const int SeatWidth = 39;
    private const int SeatHeight = 37;
    private const int SeatGap = 8;
    private const int AisleExtra = 34;
    private const int LabelColumnWidth = 28;
    private const int RowGap = 10;

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly Color SummaryCardFill = Color.FromArgb(15, 21, 35);
    private static readonly Color SummaryCardBorder = Color.FromArgb(29, 39, 59);
    private static readonly Color SummaryDividerColor = Color.FromArgb(25, 34, 52);

    private readonly ScopedServiceRunner _runner;
    private readonly bool _embeddedMode;
    private readonly ScrollablePage? _page;
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CinemaSeatBox> _seatBoxes = new(StringComparer.Ordinal);
    private readonly ToolTip _seatToolTip = new();

    private ScreeningSummaryDto? _screening;
    private ScreeningSeatMapDto? _map;
    private TicketType _ticketType = TicketType.Standard;
    private bool _isBusy;
    private int _loadVersion;

    private PanelControl _stageWrapper = null!;
    private ScreenStageCanvas _screenCanvas = null!;
    private PanelControl _seatGridHost = null!;
    private PanelControl _seatDivider = null!;
    private FlowLayoutPanel _legendFlow = null!;
    private LabelControl _filmValue = null!;
    private LabelControl _hallValue = null!;
    private LabelControl _timeValue = null!;
    private PanelControl _countBadgePanel = null!;
    private LabelControl _countLabel = null!;
    private LabelControl _seatsValue = null!;
    private LabelControl _totalValue = null!;
    private LabelControl _fullTitleLabel = null!;
    private LabelControl _fullSubtitleLabel = null!;
    private TablePanel _fullCardStack = null!;
    private LabelControl _studentTitleLabel = null!;
    private LabelControl _studentSubtitleLabel = null!;
    private TablePanel _studentCardStack = null!;
    private PanelControl _fullCard = null!;
    private PanelControl _studentCard = null!;
    private SimpleButton _payButton = null!;

    public event EventHandler<int>? BackRequested;

    public event EventHandler? BookingCompleted;

    public SeatSelectionViewControl(
        ScopedServiceRunner runner,
        ScreeningSummaryDto? screening = null,
        bool embeddedMode = false)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _screening = screening;
        _embeddedMode = embeddedMode;

        BackColor = CineSeatTheme.BackgroundPrimary;

        if (_embeddedMode)
        {
            Dock = DockStyle.Fill;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            PanelControl mainArea = BuildMainArea();
            mainArea.Dock = DockStyle.Fill;
            Controls.Add(mainArea);
        }
        else
        {
            Dock = DockStyle.Fill;
            _page = new ScrollablePage();
            _page.AddRow(BuildTopBackBar());
            _page.AddRow(BuildMainArea());
            Controls.Add(_page);
        }
    }

    public async Task LoadScreeningAsync(ScreeningSummaryDto screening)
    {
        _screening = screening ?? throw new ArgumentNullException(nameof(screening));
        _selected.Clear();
        _map = null;
        RefreshSummary();
        await LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (_screening is null)
        {
            return;
        }

        int version = ++_loadVersion;
        int screeningId = _screening.ScreeningId;

        ScreeningSeatMapDto map = await _runner.RunAsync<IScreeningService, ScreeningSeatMapDto>(
            service => service.GetScreeningSeatMapAsync(screeningId));

        if (IsDisposed || version != _loadVersion)
        {
            return;
        }

        Bind(map);
    }

    // ------------------------------------------------------------------ Yerleşim

    private PanelControl BuildTopBackBar()
    {
        var bar = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(40, 16, 40, 2)
        };
        bar.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        bar.Appearance.Options.UseBackColor = true;

        var backButton = new SimpleButton { Text = "←  Seans Seçimine Dön" };
        CineSeatTheme.StyleSecondaryOutlineButton(backButton, 8.8f, 15, 15, 32);
        backButton.Click += (_, _) =>
        {
            if (_screening is not null)
            {
                BackRequested?.Invoke(this, _screening.FilmId);
            }
        };

        bar.Controls.Add(backButton);
        return bar;
    }

    private PanelControl BuildMainArea()
    {
        var area = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = _embeddedMode
                ? new Padding(52, 8, 52, 44)
                : new Padding(40, 8, 40, 36)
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
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 428f));

        PanelControl seatArea = BuildSeatArea();
        seatArea.Dock = DockStyle.Fill;
        seatArea.Margin = new Padding(0, 0, 28, 0);
        PanelControl summary = BuildSummaryCard();

        table.Controls.Add(seatArea);
        table.SetCell(seatArea, 0, 0);
        table.Controls.Add(summary);
        table.SetCell(summary, 0, 1);

        area.Controls.Add(table);
        return area;
    }

    private PanelControl BuildSeatArea()
    {
        int defaultSeatsBlockWidth = (10 * SeatWidth) + (9 * SeatGap) + AisleExtra;
        int defaultStageWidth = LabelColumnWidth + 10 + defaultSeatsBlockWidth + 10 + LabelColumnWidth;
        int defaultGridHeight = (6 * (SeatHeight + RowGap)) - RowGap;

        _stageWrapper = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            MinimumSize = new Size(defaultStageWidth + 16, 460),
            Height = 460
        };
        _stageWrapper.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        _stageWrapper.Appearance.Options.UseBackColor = true;

        // Perde çubuğu — koltuk matrisiyle birebir aynı genişlik ve yatay merkezde konumlanır
        _screenCanvas = new ScreenStageCanvas
        {
            Size = new Size(defaultStageWidth, 84)
        };

        // 60 Koltuk ızgarası — perdenin tam karşısında simetrik olarak ortalanır
        _seatGridHost = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Size = new Size(defaultStageWidth, defaultGridHeight)
        };
        _seatGridHost.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        _seatGridHost.Appearance.Options.UseBackColor = true;

        _seatDivider = new PanelControl
        {
            Height = 1,
            BorderStyle = BorderStyles.NoBorder
        };
        _seatDivider.Appearance.BackColor = Color.FromArgb(24, 33, 52);
        _seatDivider.Appearance.Options.UseBackColor = true;

        // Alt renk açıklaması (Legend)
        _legendFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = CineSeatTheme.BackgroundPrimary
        };

        _stageWrapper.Controls.Add(_screenCanvas);
        _stageWrapper.Controls.Add(_seatGridHost);
        _stageWrapper.Controls.Add(_seatDivider);
        _stageWrapper.Controls.Add(_legendFlow);
        _stageWrapper.SizeChanged += (_, _) => LayoutSeatStage();

        LayoutSeatStage();
        return _stageWrapper;
    }

    private void LayoutSeatStage()
    {
        if (_stageWrapper is null || _screenCanvas is null || _seatGridHost is null || _seatDivider is null || _legendFlow is null)
        {
            return;
        }

        int stageWidth = _seatGridHost.Width;
        int availableWidth = Math.Max(_stageWrapper.ClientSize.Width, stageWidth + 16);
        int stageLeft = Math.Max(0, (availableWidth - stageWidth) / 2);

        _screenCanvas.SetBounds(stageLeft, 4, stageWidth, 84);
        _seatGridHost.Location = new Point(stageLeft, _screenCanvas.Bottom + 10);

        int dividerWidth = Math.Min(availableWidth - 16, stageWidth + 24);
        int dividerLeft = Math.Max(0, (availableWidth - dividerWidth) / 2);
        _seatDivider.SetBounds(dividerLeft, _seatGridHost.Bottom + 28, dividerWidth, 1);

        int maxLegendWidth = Math.Max(stageWidth + 24, availableWidth - 16);
        _legendFlow.MaximumSize = new Size(maxLegendWidth, 0);
        Size legendPreferred = _legendFlow.GetPreferredSize(new Size(maxLegendWidth, 0));
        _legendFlow.Size = legendPreferred;
        int legendLeft = Math.Max(0, (availableWidth - legendPreferred.Width) / 2);
        _legendFlow.Location = new Point(legendLeft, _seatDivider.Bottom + 18);

        int requiredHeight = Math.Max(430, _legendFlow.Bottom + 16);
        if (_stageWrapper.MinimumSize.Width != stageWidth + 16 || _stageWrapper.MinimumSize.Height != requiredHeight)
        {
            _stageWrapper.MinimumSize = new Size(stageWidth + 16, requiredHeight);
        }

        if (_stageWrapper.Height < requiredHeight)
        {
            _stageWrapper.Height = requiredHeight;
        }

        _screenCanvas.Invalidate();
    }

    private PanelControl BuildSummaryCard()
    {
        var card = new PanelControl
        {
            Dock = DockStyle.Top,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(24, 22, 24, 22),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        card.Appearance.BackColor = SummaryCardFill;
        card.Appearance.Options.UseBackColor = true;
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 16);
            using var pen = new Pen(SummaryCardBorder, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 16);

        var stack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = SummaryCardFill
        };
        stack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        // Başlık + "0 Bilet" altın çerçeveli kapsül rozeti
        var header = CreateSummaryTwoColRow();
        LabelControl title = CineSeatTheme.CreateLabel("Bilet Özeti", 13.5f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        _countBadgePanel = CreateTicketCountPill(out _countLabel);
        _countBadgePanel.Anchor = AnchorStyles.Right;

        header.Controls.Add(title);
        header.SetCell(title, 0, 0);
        header.Controls.Add(_countBadgePanel);
        header.SetCell(_countBadgePanel, 0, 1);
        stack.AddAutoRow(header);

        stack.AddAutoRow(CreateSummaryDivider());

        // Film / Salon / Seans bilgileri
        var info = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = SummaryCardFill
        };
        info.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        info.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        _filmValue = AddInfoRow(info, 0, "Film", CineSeatTheme.TextPrimary);
        _hallValue = AddInfoRow(info, 1, "Salon", CineSeatTheme.TextPrimary);
        _timeValue = AddInfoRow(info, 2, "Seans", CineSeatTheme.GoldPrimary);
        stack.AddAutoRow(info);

        stack.AddAutoRow(CreateSummaryDivider());

        // Bilet Tipi kapsayıcı kutusu (Tam Bilet | Öğrenci)
        stack.AddAutoRow(CineSeatTheme.CreateLabel("Bilet Tipi", 8.8f, CineSeatTheme.TextSecondary));

        var typeOuterBox = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, 88),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(6)
        };
        typeOuterBox.Appearance.BackColor = Color.FromArgb(11, 16, 27);
        typeOuterBox.Appearance.Options.UseBackColor = true;
        typeOuterBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, typeOuterBox.Width - 1, typeOuterBox.Height - 1), 10);
            using var pen = new Pen(SummaryCardBorder, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(typeOuterBox, 10);

        var typesGrid = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.FromArgb(11, 16, 27)
        };
        typesGrid.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        typesGrid.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        typesGrid.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        _fullCard = CreateTicketTypeCard(
            TicketType.Standard,
            "Tam Bilet",
            "Standart Tarife",
            out _fullCardStack,
            out _fullTitleLabel,
            out _fullSubtitleLabel);
        _studentCard = CreateTicketTypeCard(
            TicketType.Student,
            "Öğrenci",
            "%25 İndirimli",
            out _studentCardStack,
            out _studentTitleLabel,
            out _studentSubtitleLabel);

        _fullCard.Margin = new Padding(0, 0, 3, 0);
        _studentCard.Margin = new Padding(3, 0, 0, 0);

        typesGrid.Controls.Add(_fullCard);
        typesGrid.SetCell(_fullCard, 0, 0);
        typesGrid.Controls.Add(_studentCard);
        typesGrid.SetCell(_studentCard, 0, 1);
        typeOuterBox.Controls.Add(typesGrid);

        stack.AddAutoRow(typeOuterBox, new Padding(0, 8, 0, 0));
        RefreshTicketTypeCards();

        stack.AddAutoRow(CreateSummaryDivider());

        // Seçilen Koltuklar
        stack.AddAutoRow(CineSeatTheme.CreateLabel("Seçilen Koltuklar", 8.8f, CineSeatTheme.TextSecondary), new Padding(0, 4, 0, 0));
        _seatsValue = CineSeatTheme.CreateLabel(
            "Henüz koltuk seçilmedi",
            9.2f,
            CineSeatTheme.TextMuted,
            FontStyle.Italic,
            wrap: true);
        _seatsValue.Dock = DockStyle.Fill;
        stack.AddAutoRow(_seatsValue, new Padding(0, 8, 0, 8));

        stack.AddAutoRow(CreateSummaryDivider());

        // Toplam Tutar kutusu (76px ferah yükseklik + 2 sütunlu TableLayoutPanel ile kırpmasız tek satır)
        var totalBox = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Height = 76,
            MinimumSize = new Size(0, 76),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(16, 10, 16, 10)
        };
        totalBox.Appearance.BackColor = Color.FromArgb(11, 16, 27);
        totalBox.Appearance.Options.UseBackColor = true;
        totalBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, totalBox.Width - 1, totalBox.Height - 1), 12);
            using var pen = new Pen(Color.FromArgb(40, 55, 84), 1.2f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(totalBox, 12);

        var totalRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.FromArgb(11, 16, 27),
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        totalRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        totalRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        totalRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        LabelControl totalCaption = CineSeatTheme.CreateLabel(
            "Toplam Tutar",
            10.5f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            HorzAlignment.Near);
        totalCaption.AutoSizeMode = LabelAutoSizeMode.None;
        totalCaption.Dock = DockStyle.Fill;
        totalCaption.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        totalCaption.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;

        _totalValue = CineSeatTheme.CreateLabel(
            CineSeatTheme.FormatPrice(0m),
            16.5f,
            CineSeatTheme.GoldPrimary,
            FontStyle.Bold,
            HorzAlignment.Far);
        _totalValue.AutoSizeMode = LabelAutoSizeMode.None;
        _totalValue.Dock = DockStyle.Fill;
        _totalValue.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
        _totalValue.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _totalValue.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;

        totalRow.Controls.Add(totalCaption, 0, 0);
        totalRow.Controls.Add(_totalValue, 1, 0);
        totalBox.Controls.Add(totalRow);

        stack.AddAutoRow(totalBox, new Padding(0, 6, 0, 18));

        // Ödemeye Geç › butonu
        _payButton = new SimpleButton
        {
            Text = "Ödemeye Geç  ›",
            Dock = DockStyle.Fill,
            Enabled = false
        };
        StyleCheckoutButton(_payButton);
        _payButton.Click += OnPayClicked;
        stack.AddAutoRow(_payButton);

        LabelControl note = CineSeatTheme.CreateLabel(
            "Ödeme adımına geçerek müşteri bilgilerinizi girebilir ve PNR kodlu biletinizi oluşturabilirsiniz.",
            7.8f,
            CineSeatTheme.TextMuted,
            wrap: true);
        note.Dock = DockStyle.Fill;
        stack.AddAutoRow(note, new Padding(0, 10, 0, 0));

        card.Controls.Add(stack);
        return card;
    }

    private static TablePanel CreateSummaryTwoColRow()
    {
        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = SummaryCardFill
        };
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        return table;
    }

    private static PanelControl CreateSummaryDivider()
    {
        var divider = new PanelControl
        {
            Dock = DockStyle.Fill,
            Height = 1,
            BorderStyle = BorderStyles.NoBorder,
            Margin = new Padding(0, 14, 0, 14)
        };
        divider.Appearance.BackColor = SummaryDividerColor;
        divider.Appearance.Options.UseBackColor = true;
        return divider;
    }

    private static PanelControl CreateTicketCountPill(out LabelControl label)
    {
        var pill = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Size = new Size(64, 24)
        };
        pill.Appearance.BackColor = Color.FromArgb(40, 32, 16);
        pill.Appearance.Options.UseBackColor = true;

        label = CineSeatTheme.CreateLabel(
            "0 Bilet",
            8.2f,
            CineSeatTheme.GoldPrimary,
            FontStyle.Bold,
            HorzAlignment.Center);
        label.Dock = DockStyle.Fill;
        label.AutoSizeMode = LabelAutoSizeMode.None;
        pill.Controls.Add(label);

        pill.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, pill.Width - 1, pill.Height - 1), 12);
            using var pen = new Pen(Color.FromArgb(154, 110, 18), 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(pill, 12);
        return pill;
    }

    private static void StyleCheckoutButton(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.NoBorder;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = CineSeatTheme.GoldPrimary;
        button.Appearance.ForeColor = CineSeatTheme.BackgroundPrimary;
        button.Appearance.Font = CineSeatTheme.CreateFont(9.8f, FontStyle.Bold);
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseFont = true;

        button.AppearanceHovered.BackColor = CineSeatTheme.GoldHover;
        button.AppearanceHovered.ForeColor = CineSeatTheme.BackgroundPrimary;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;

        // Referans görseldeki okunaklı koyu arduvaz pasif buton tonu
        button.AppearanceDisabled.BackColor = Color.FromArgb(40, 51, 71);
        button.AppearanceDisabled.ForeColor = Color.FromArgb(203, 213, 225);
        button.AppearanceDisabled.Options.UseBackColor = true;
        button.AppearanceDisabled.Options.UseForeColor = true;

        button.Height = 44;
        button.MinimumSize = new Size(0, 44);
        CineSeatTheme.AttachRoundedRegion(button, 10);
    }

    private static LabelControl AddInfoRow(TablePanel table, int rowIndex, string caption, Color valueColor)
    {
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));

        LabelControl captionLabel = CineSeatTheme.CreateLabel(caption, 8.8f, CineSeatTheme.TextMuted);
        captionLabel.Margin = new Padding(0, 4, 16, 7);

        LabelControl valueLabel = CineSeatTheme.CreateLabel(
            "-",
            9.2f,
            valueColor,
            FontStyle.Bold,
            HorzAlignment.Far,
            wrap: true);
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.Margin = new Padding(0, 4, 0, 7);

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
        out TablePanel innerStack,
        out LabelControl titleLabel,
        out LabelControl subtitleLabel)
    {
        var card = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, 74),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(14, 14, 12, 14)
        };
        card.Appearance.Options.UseBackColor = true;

        innerStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        innerStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        titleLabel = CineSeatTheme.CreateLabel(title, 9.5f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        titleLabel.Dock = DockStyle.Fill;

        subtitleLabel = CineSeatTheme.CreateLabel(subtitle, 8.2f, CineSeatTheme.TextSecondary);
        subtitleLabel.Dock = DockStyle.Fill;

        innerStack.AddAutoRow(titleLabel, new Padding(0, 0, 0, 6));
        innerStack.AddAutoRow(subtitleLabel, new Padding(0, 0, 0, 2));
        card.Controls.Add(innerStack);

        card.Paint += (_, e) =>
        {
            if (_ticketType != type)
            {
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 8);
            using var pen = new Pen(Color.FromArgb(168, 121, 24), 1.3f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 8);

        ControlInteraction.Wire(card, () => SetTicketType(type));
        return card;
    }

    private void RefreshTicketTypeCards()
    {
        bool isFull = _ticketType == TicketType.Standard;
        Color activeBg = Color.FromArgb(56, 45, 24);
        Color inactiveBg = Color.FromArgb(11, 16, 27);

        _fullCard.Appearance.BackColor = isFull ? activeBg : inactiveBg;
        _fullCardStack.BackColor = isFull ? activeBg : inactiveBg;
        _fullTitleLabel.Appearance.ForeColor = isFull
            ? CineSeatTheme.GoldPrimary
            : CineSeatTheme.TextPrimary;
        _fullSubtitleLabel.Appearance.ForeColor = isFull
            ? Color.FromArgb(203, 213, 225)
            : CineSeatTheme.TextMuted;

        _studentCard.Appearance.BackColor = !isFull ? activeBg : inactiveBg;
        _studentCardStack.BackColor = !isFull ? activeBg : inactiveBg;
        _studentTitleLabel.Appearance.ForeColor = !isFull
            ? CineSeatTheme.GoldPrimary
            : CineSeatTheme.TextPrimary;
        _studentSubtitleLabel.Appearance.ForeColor = !isFull
            ? Color.FromArgb(203, 213, 225)
            : CineSeatTheme.TextMuted;

        _fullCard.Invalidate();
        _studentCard.Invalidate();
    }

    // ------------------------------------------------------------------ Veri bağlama

    private void Bind(ScreeningSeatMapDto map)
    {
        _map = map;

        _selected.RemoveWhere(code => !map.Seats.Any(s => s.SeatCode == code && !s.IsBooked));

        string film = string.IsNullOrWhiteSpace(map.FilmSubtitle)
            ? map.FilmTitle
            : $"{map.FilmTitle} {map.FilmSubtitle}";
        _filmValue.Text = film;
        _hallValue.Text = map.HallName;
        _timeValue.Text = map.StartTime.ToString("HH:mm", Tr);
        _timeValue.ToolTip = map.StartTime.ToString("dd MMMM yyyy • HH:mm", Tr);
        _studentSubtitleLabel.Text = $"%{(map.StudentDiscountRate * 100m):0} İndirimli";

        BuildSeatGrid(map);
        BuildLegend(map);
        LayoutSeatStage();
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
        _seatBoxes.Clear();

        int perRow = map.SeatsPerRow;
        int half = perRow / 2;
        int seatsBlockWidth = (perRow * SeatWidth) + ((perRow - 1) * SeatGap) + AisleExtra;
        int totalWidth = LabelColumnWidth + 10 + seatsBlockWidth + 10 + LabelColumnWidth;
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
                int x = LabelColumnWidth + 10
                    + (column * (SeatWidth + SeatGap))
                    + (column >= half ? AisleExtra : 0);

                var box = new CinemaSeatBox(seat)
                {
                    Location = new Point(x, y),
                    Size = new Size(SeatWidth, SeatHeight),
                    Tag = seat.SeatCode,
                    IsSelected = _selected.Contains(seat.SeatCode)
                };
                ApplySeatBoxVisualProperties(box);
                UpdateSeatTooltip(box);

                if (!seat.IsBooked)
                {
                    box.Click += (_, _) => ToggleSeat(seat);
                }

                _seatBoxes[seat.SeatCode] = box;
                _seatGridHost.Controls.Add(box);
            }
        }

        _seatGridHost.ResumeLayout(performLayout: true);
        _seatGridHost.Invalidate(true);
        _seatGridHost.Update();
    }

    private void UpdateSeatTooltip(CinemaSeatBox box)
    {
        SeatMapItemDto seat = box.Seat;
        if (seat.IsBooked)
        {
            _seatToolTip.SetToolTip(box, $"{seat.SeatCode} – Dolu");
            return;
        }

        decimal price = _ticketType == TicketType.Student ? seat.StudentTicketPrice : seat.StandardTicketPrice;
        string category = seat.Category == SeatCategory.Vip ? "VIP" : "Standart";
        _seatToolTip.SetToolTip(box, $"{seat.SeatCode} – {category} – {CineSeatTheme.FormatPrice(price)}");
    }

    private static LabelControl CreateRowLabel(string text, Point location)
    {
        LabelControl label = CineSeatTheme.CreateLabel(
            text,
            8.5f,
            CineSeatTheme.TextMuted,
            FontStyle.Bold,
            HorzAlignment.Center);
        label.AutoSizeMode = LabelAutoSizeMode.None;
        label.Size = new Size(LabelColumnWidth, SeatHeight);
        label.Location = location;
        return label;
    }

    private void BuildLegend(ScreeningSeatMapDto map)
    {
        foreach (Control existing in _legendFlow.Controls.Cast<Control>().ToList())
        {
            existing.Dispose();
        }

        _legendFlow.Controls.Clear();

        AddLegendItem(
            Color.FromArgb(19, 35, 71),
            Color.FromArgb(43, 91, 168),
            isFilled: false,
            $"Boş (Standart - {CineSeatTheme.FormatPrice(map.StandardSeatPrice)})");
        AddLegendItem(
            Color.FromArgb(43, 30, 18),
            Color.FromArgb(150, 88, 26),
            isFilled: false,
            $"Boş (VIP - {CineSeatTheme.FormatPrice(map.VipSeatPrice)})");
        AddLegendItem(
            CineSeatTheme.GoldPrimary,
            CineSeatTheme.GoldHover,
            isFilled: true,
            "Seçili");
        AddLegendItem(
            Color.FromArgb(19, 24, 36),
            Color.FromArgb(30, 39, 56),
            isFilled: false,
            "Dolu",
            isLast: true);
    }

    private void AddLegendItem(Color back, Color border, bool isFilled, string text, bool isLast = false)
    {
        var swatch = new PanelControl
        {
            Size = new Size(14, 14),
            BorderStyle = BorderStyles.NoBorder,
            Margin = new Padding(0, 3, 7, 0)
        };
        swatch.Appearance.BackColor = back;
        swatch.Appearance.Options.UseBackColor = true;
        swatch.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, swatch.Width - 1, swatch.Height - 1), 4);
            if (isFilled)
            {
                using var fill = new SolidBrush(back);
                e.Graphics.FillPath(fill, path);
            }
            using var pen = new Pen(border, 1.3f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(swatch, 4);

        LabelControl label = CineSeatTheme.CreateLabel(text, 8.2f, CineSeatTheme.TextSecondary);
        label.Margin = new Padding(0, 2, isLast ? 0 : 20, 0);

        _legendFlow.Controls.Add(swatch);
        _legendFlow.Controls.Add(label);
    }

    // ------------------------------------------------------------------ Etkileşim

    private static void ApplySeatBoxVisualProperties(CinemaSeatBox box)
    {
        SeatMapItemDto seat = box.Seat;
        box.Tag = seat.SeatCode;
        box.Enabled = !seat.IsBooked;

        if (seat.IsBooked)
        {
            box.BackColor = Color.FromArgb(18, 23, 35);
            box.ForeColor = Color.FromArgb(51, 65, 85);
        }
        else if (box.IsSelected)
        {
            box.BackColor = CineSeatTheme.GoldPrimary;
            box.ForeColor = CineSeatTheme.BackgroundPrimary;
        }
        else if (seat.Category == SeatCategory.Vip)
        {
            box.BackColor = Color.FromArgb(43, 29, 18);
            box.ForeColor = Color.FromArgb(253, 230, 138);
        }
        else
        {
            box.BackColor = Color.FromArgb(19, 35, 71);
            box.ForeColor = Color.FromArgb(248, 250, 252);
        }

        box.Invalidate();
    }

    private void ToggleSeat(SeatMapItemDto seat)
    {
        if (_isBusy || seat.IsBooked)
        {
            return;
        }

        bool nowSelected = _selected.Add(seat.SeatCode);
        if (!nowSelected)
        {
            _selected.Remove(seat.SeatCode);
        }

        if (_seatBoxes.TryGetValue(seat.SeatCode, out CinemaSeatBox? box))
        {
            box.IsSelected = nowSelected;
            ApplySeatBoxVisualProperties(box);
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
        RefreshTicketTypeCards();

        foreach (CinemaSeatBox box in _seatBoxes.Values)
        {
            UpdateSeatTooltip(box);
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
        return seats.Sum(s => _ticketType == TicketType.Student ? s.StudentTicketPrice : s.StandardTicketPrice);
    }

    private void RefreshSummary()
    {
        List<SeatMapItemDto> picked = GetSelectedSeats();

        string countText = $"{picked.Count} Bilet";
        _countLabel.Text = countText;
        using (Font badgeFont = CineSeatTheme.CreateFont(8.2f, FontStyle.Bold))
        {
            int w = Math.Max(58, TextRenderer.MeasureText(countText, badgeFont).Width + 20);
            if (_countBadgePanel.Width != w)
            {
                _countBadgePanel.Width = w;
            }
        }

        _totalValue.Text = CineSeatTheme.FormatPrice(CalculateTotal(picked));

        if (picked.Count == 0)
        {
            _seatsValue.Text = "Henüz koltuk seçilmedi";
            _seatsValue.Appearance.Font = CineSeatTheme.CreateFont(9.2f, FontStyle.Italic);
            _seatsValue.Appearance.ForeColor = CineSeatTheme.TextMuted;
        }
        else
        {
            _seatsValue.Text = string.Join(", ", picked.Select(s => s.SeatCode));
            _seatsValue.Appearance.Font = CineSeatTheme.CreateFont(10f, FontStyle.Bold);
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
        string? filmMetaLine = null;
        try
        {
            FilmDetailDto detail = await _runner.RunAsync<IFilmService, FilmDetailDto>(
                service => service.GetFilmDetailAsync(_map.FilmId));
            filmMetaLine = $"{detail.FormattedDuration} • {detail.Genres}";
        }
        catch
        {
            filmMetaLine = _map.HallFormat;
        }

        UserSessionInfo? currentUser = UserSessionService.Instance?.CurrentUser;
        using var checkout = new CheckoutForm(
            _map,
            picked,
            _ticketType,
            total,
            filmMetaLine,
            currentUser?.FullName,
            currentUser?.Email);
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

        string bookedFilmDisplay = _filmValue.Text;
        string bookedHallName = _map.HallName;
        string bookedTimeText = _map.StartTime.ToString("HH:mm", Tr);
        TicketType bookedTicketType = _ticketType;

        SetBusy(true);
        try
        {
            IReadOnlyList<TicketDto> tickets = await _runner.RunAsync<IBookingService, IReadOnlyList<TicketDto>>(
                service => service.CreateBookingAsync(request));

            _selected.Clear();
            await LoadAsync();
            BookingCompleted?.Invoke(this, EventArgs.Empty);

            BookingConfirmationForm.ShowModal(
                FindForm(),
                bookedFilmDisplay,
                bookedHallName,
                bookedTimeText,
                bookedTicketType,
                tickets);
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _seatToolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Referans görseldeki kavisli mavi neon parlama ve "S İ N E M A  P E R D E S İ" sahnesi.
    /// </summary>
    private sealed class ScreenStageCanvas : Panel
    {
        public ScreenStageCanvas()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = CineSeatTheme.BackgroundPrimary;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = Width;
            int h = Height;
            if (w <= 40 || h <= 20)
            {
                return;
            }

            int arcMargin = Math.Max(14, LabelColumnWidth - 10);
            int arcWidth = Math.Max(220, w - (arcMargin * 2));
            int arcLeft = (w - arcWidth) / 2;

            // Perdeden salona yayılan yumuşak mavi ambiyans ışığı
            using (var glowPath = new GraphicsPath())
            {
                glowPath.AddEllipse(arcLeft - 14, -8, arcWidth + 28, h + 22);
                using var ambient = new PathGradientBrush(glowPath)
                {
                    CenterPoint = new PointF(w / 2f, 16f),
                    CenterColor = Color.FromArgb(52, 56, 189, 248),
                    SurroundColors = new[] { Color.FromArgb(0, 11, 15, 26) }
                };
                g.FillPath(ambient, glowPath);
            }

            var arcRect = new Rectangle(arcLeft, 12, arcWidth, 68);
            using (var outerGlow = new Pen(Color.FromArgb(58, 56, 189, 248), 8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var midGlow = new Pen(Color.FromArgb(135, 56, 189, 248), 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var coreLine = new Pen(Color.FromArgb(125, 211, 252), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawArc(outerGlow, arcRect, 200, 140);
                g.DrawArc(midGlow, arcRect, 200, 140);
                g.DrawArc(coreLine, arcRect, 200, 140);
            }

            using Font captionFont = CineSeatTheme.CreateFont(8f, FontStyle.Bold);
            using var textBrush = new SolidBrush(Color.FromArgb(100, 116, 139));
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Near
            };
            g.DrawString("S  İ  N  E  M  A     P  E  R  D  E  S  İ", captionFont, textBrush, new RectangleF(0, 42, w, 26), sf);
        }
    }

    /// <summary>
    /// Referans ekran görüntüsündeki alt minder çizgili, yuvarlatılmış sinema koltuğu bileşeni.
    /// </summary>
    private sealed class CinemaSeatBox : Control
    {
        private bool _isHovered;

        public SeatMapItemDto Seat { get; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsSelected { get; set; }

        public CinemaSeatBox(SeatMapItemDto seat)
        {
            Seat = seat;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);

            BackColor = CineSeatTheme.BackgroundPrimary;
            Cursor = seat.IsBooked ? Cursors.Default : Cursors.Hand;

            if (!seat.IsBooked)
            {
                MouseEnter += (_, _) =>
                {
                    _isHovered = true;
                    Invalidate();
                };
                MouseLeave += (_, _) =>
                {
                    _isHovered = false;
                    Invalidate();
                };
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(CineSeatTheme.BackgroundPrimary);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(bounds, 8);

            Color fill;
            Color border;
            Color text;
            Color? cushionBar = null;

            if (Seat.IsBooked)
            {
                fill = Color.FromArgb(18, 23, 35);
                border = Color.FromArgb(27, 34, 50);
                text = Color.FromArgb(51, 65, 85);
            }
            else if (IsSelected)
            {
                fill = _isHovered ? CineSeatTheme.GoldHover : CineSeatTheme.GoldPrimary;
                border = Color.FromArgb(253, 224, 71);
                text = CineSeatTheme.BackgroundPrimary;
                cushionBar = Color.FromArgb(180, 83, 9);
            }
            else if (Seat.Category == SeatCategory.Vip)
            {
                fill = _isHovered ? Color.FromArgb(62, 42, 24) : Color.FromArgb(43, 29, 18);
                border = _isHovered ? Color.FromArgb(245, 158, 11) : Color.FromArgb(150, 88, 26);
                text = Color.FromArgb(253, 230, 138);
                cushionBar = Color.FromArgb(217, 119, 6);
            }
            else
            {
                fill = _isHovered ? Color.FromArgb(28, 52, 102) : Color.FromArgb(19, 35, 71);
                border = _isHovered ? Color.FromArgb(96, 165, 250) : Color.FromArgb(43, 91, 168);
                text = Color.FromArgb(248, 250, 252);
                cushionBar = Color.FromArgb(59, 130, 246);
            }

            using (var fillBrush = new SolidBrush(fill))
            {
                g.FillPath(fillBrush, path);
            }

            if (cushionBar.HasValue)
            {
                using var barPen = new Pen(cushionBar.Value, 2.4f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                int barY = bounds.Bottom - 4;
                g.DrawLine(barPen, bounds.Left + 7, barY, bounds.Right - 7, barY);
            }

            using (var borderPen = new Pen(border, IsSelected || _isHovered ? 1.5f : 1.15f))
            {
                g.DrawPath(borderPen, path);
            }

            using Font numFont = CineSeatTheme.CreateFont(8.8f, FontStyle.Bold);
            using var textBrush = new SolidBrush(text);
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString(
                Seat.SeatNumber.ToString(CultureInfo.InvariantCulture),
                numFont,
                textBrush,
                new RectangleF(bounds.X, bounds.Y - 1, bounds.Width, bounds.Height),
                sf);
        }
    }
}
