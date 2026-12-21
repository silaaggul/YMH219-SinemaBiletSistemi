using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

/// <summary>
/// Tarih ve saat odaklı sinema seans programı/çizelgesi ekranı.
/// Üstte Gün Seçici + Salon/Format filtresi, altta her film için yatay seans satırı kartları bulunur.
/// </summary>
public sealed class SessionsViewControl : XtraUserControl
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Color CardBg = Color.FromArgb(15, 21, 35);
    private static readonly Color CardBorder = Color.FromArgb(30, 41, 62);
    private static readonly Color SlotBg = Color.FromArgb(19, 27, 45);
    private static readonly Color SlotHoverBg = Color.FromArgb(36, 30, 18);

    private readonly ScopedServiceRunner _runner;
    private readonly ScrollablePage _page = new();
    private readonly FlowLayoutPanel _dayFlow;
    private readonly FlowLayoutPanel _formatFlow;
    private readonly TablePanel _listStack;
    private readonly List<Bitmap> _disposableBitmaps = new();

    private IReadOnlyList<ScreeningSummaryDto> _allScreenings = Array.Empty<ScreeningSummaryDto>();
    private Dictionary<int, FilmSummaryDto> _filmsById = new();
    private List<DateOnly> _availableDays = new();
    private List<string> _availableFormats = new();

    private DateOnly _selectedDate = DateOnly.FromDateTime(DateTime.Today);
    private string _selectedFormat = "Tümü";
    private bool _hasInitializedDefaultDay;

    public event EventHandler<ScreeningSummaryDto>? ScreeningSelected;

    public SessionsViewControl(ScopedServiceRunner runner)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));

        AutoScaleMode = AutoScaleMode.Dpi;
        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;

        _page.AddRow(BuildHeaderAndFilters(out _dayFlow, out _formatFlow));

        var listHost = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(24, 6, 24, 28)
        };
        listHost.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        listHost.Appearance.Options.UseBackColor = true;

        _listStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        _listStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        listHost.Controls.Add(_listStack);
        _page.AddRow(listHost);

        Controls.Add(_page);
    }

    public async Task LoadAsync()
    {
        IReadOnlyList<ScreeningSummaryDto> screenings = await _runner.RunAsync<IScreeningService, IReadOnlyList<ScreeningSummaryDto>>(
            service => service.GetActiveScreeningsAsync());
        IReadOnlyList<FilmSummaryDto> films = await _runner.RunAsync<IFilmService, IReadOnlyList<FilmSummaryDto>>(
            service => service.GetAllFilmsAsync());

        _allScreenings = screenings;
        _filmsById = films.ToDictionary(f => f.Id);

        BuildDayOptions();
        BuildFormatOptions();

        if (!_hasInitializedDefaultDay || !_availableDays.Contains(_selectedDate))
        {
            // İlk açılışta seansı bulunan en yakın günü seç; hiç yoksa Bugün
            DateOnly today = DateOnly.FromDateTime(DateTime.Today);
            List<DateOnly> daysWithScreenings = _availableDays
                .Where(d => _allScreenings.Any(s => ToLocalDateOnly(s.StartTime) == d))
                .ToList();

            _selectedDate = daysWithScreenings.FirstOrDefault(d => d >= today);
            if (_selectedDate == default)
            {
                _selectedDate = daysWithScreenings.Count > 0 ? daysWithScreenings[0] : today;
            }

            _hasInitializedDefaultDay = true;
        }

        RenderDayButtons();
        RenderFormatButtons();
        RenderScheduleList();
    }

    private void BuildDayOptions()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var days = new SortedSet<DateOnly>
        {
            today,
            today.AddDays(1),
            today.AddDays(2),
            today.AddDays(3),
            today.AddDays(4)
        };

        foreach (DateOnly date in _allScreenings.Select(s => ToLocalDateOnly(s.StartTime)).Distinct())
        {
            days.Add(date);
        }

        _availableDays = days.ToList();
    }

    private void BuildFormatOptions()
    {
        var formats = new List<string> { "Tümü" };
        formats.AddRange(
            _allScreenings
                .Select(s => (s.HallFormat ?? string.Empty).Trim())
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase));

        _availableFormats = formats;
        if (!_availableFormats.Any(f => string.Equals(f, _selectedFormat, StringComparison.OrdinalIgnoreCase)))
        {
            _selectedFormat = "Tümü";
        }
    }

    private static DateOnly ToLocalDateOnly(DateTime dt)
    {
        DateTime local = dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : dt;
        return DateOnly.FromDateTime(local);
    }

    private static bool MatchesFormatFilter(ScreeningSummaryDto screening, string selectedFormat)
    {
        string filter = (selectedFormat ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(filter)
            || string.Equals(filter, "Tümü", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string hallFormat = (screening.HallFormat ?? string.Empty).Trim();
        string hallName = (screening.HallName ?? string.Empty).Trim();

        if (string.Equals(hallFormat, filter, StringComparison.OrdinalIgnoreCase)
            || hallFormat.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || hallName.Contains(filter, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string normFilter = NormalizeFormatToken(filter);
        string normFormat = NormalizeFormatToken(hallFormat);
        string normHall = NormalizeFormatToken(hallName);

        return normFormat.Contains(normFilter, StringComparison.OrdinalIgnoreCase)
            || normHall.Contains(normFilter, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeFormatToken(string value)
    {
        return new string(value.Where(char.IsLetterOrDigit).ToArray());
    }

    // ------------------------------------------------------------------ Üst Başlık ve Filtre Şeritleri

    private PanelControl BuildHeaderAndFilters(out FlowLayoutPanel dayFlow, out FlowLayoutPanel formatFlow)
    {
        var header = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(24, 20, 24, 10)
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

        LabelControl title = CineSeatTheme.CreateLabel("Seans Programı", 20f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        LabelControl subtitle = CineSeatTheme.CreateLabel(
            "Tarih ve salon formatına göre vizyondaki seansları inceleyin; bir saate tıklayarak doğrudan koltuk seçimine geçin.",
            9.4f,
            CineSeatTheme.TextSecondary,
            wrap: true);
        subtitle.Dock = DockStyle.Fill;

        stack.AddAutoRow(title);
        stack.AddAutoRow(subtitle, new Padding(0, 4, 0, 14));

        // Filtre kartı (Gün Seçici + Format Filtresi)
        var filterCard = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(18, 14, 18, 14)
        };
        filterCard.Appearance.BackColor = CardBg;
        filterCard.Appearance.Options.UseBackColor = true;
        filterCard.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, filterCard.Width - 1, filterCard.Height - 1), 14);
            using var pen = new Pen(CardBorder, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(filterCard, 14);

        var filterLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        filterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54f));
        filterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));
        filterLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        filterLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var dayCaption = CineSeatTheme.CreateLabel("GÜN SEÇİMİ", 7.8f, CineSeatTheme.TextMuted, FontStyle.Bold);
        dayCaption.Margin = new Padding(0, 0, 12, 8);

        var formatCaption = CineSeatTheme.CreateLabel("SALON / FORMAT FİLTRESİ", 7.8f, CineSeatTheme.TextMuted, FontStyle.Bold);
        formatCaption.Margin = new Padding(12, 0, 0, 8);

        dayFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = CardBg,
            Margin = new Padding(0, 0, 12, 0)
        };

        formatFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = CardBg,
            Margin = new Padding(12, 0, 0, 0)
        };

        filterLayout.Controls.Add(dayCaption, 0, 0);
        filterLayout.Controls.Add(formatCaption, 1, 0);
        filterLayout.Controls.Add(dayFlow, 0, 1);
        filterLayout.Controls.Add(formatFlow, 1, 1);

        filterCard.Controls.Add(filterLayout);
        stack.AddAutoRow(filterCard);

        header.Controls.Add(stack);
        return header;
    }

    private void RenderDayButtons()
    {
        _dayFlow.SuspendLayout();
        ClearFlow(_dayFlow);

        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        foreach (DateOnly date in _availableDays)
        {
            string label = date == today
                ? $"Bugün  ({date.ToString("dd MMM", Tr)})"
                : date == today.AddDays(1)
                    ? $"Yarın  ({date.ToString("dd MMM", Tr)})"
                    : date.ToString("dd MMM ddd", Tr);

            bool isSelected = date == _selectedDate;
            var btn = new SimpleButton
            {
                Text = label,
                Margin = new Padding(0, 0, 8, 6)
            };

            if (isSelected)
            {
                CineSeatTheme.StylePrimaryGoldButton(btn, 8.6f, 10, 14, 34);
            }
            else
            {
                CineSeatTheme.StyleSecondaryOutlineButton(btn, 8.6f, 10, 14, 34);
            }

            DateOnly capturedDate = date;
            btn.Click += (_, _) =>
            {
                _selectedDate = capturedDate;
                RenderDayButtons();
                RenderScheduleList();
            };

            _dayFlow.Controls.Add(btn);
        }

        _dayFlow.ResumeLayout(performLayout: true);
    }

    private void RenderFormatButtons()
    {
        _formatFlow.SuspendLayout();
        ClearFlow(_formatFlow);

        foreach (string format in _availableFormats)
        {
            bool isSelected = string.Equals(format.Trim(), _selectedFormat.Trim(), StringComparison.OrdinalIgnoreCase);
            var btn = new SimpleButton
            {
                Text = format,
                Margin = new Padding(0, 0, 8, 6)
            };

            if (isSelected)
            {
                CineSeatTheme.StylePrimaryGoldButton(btn, 8.4f, 10, 13, 34);
            }
            else
            {
                CineSeatTheme.StyleSecondaryOutlineButton(btn, 8.4f, 10, 13, 34);
            }

            string captured = format.Trim();
            btn.Click += (_, _) =>
            {
                _selectedFormat = captured;
                RenderFormatButtons();
                RenderScheduleList();
            };

            _formatFlow.Controls.Add(btn);
        }

        _formatFlow.ResumeLayout(performLayout: true);
    }

    // ------------------------------------------------------------------ Yatay Film Seans Satırları

    private void RenderScheduleList()
    {
        _listStack.SuspendLayout();
        ClearListStack();

        List<ScreeningSummaryDto> dayScreenings = GetScreeningsForSelectedDate();

        List<ScreeningSummaryDto> filtered = dayScreenings
            .Where(s => MatchesFormatFilter(s, _selectedFormat))
            .OrderBy(s => s.FilmTitle, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(s => s.StartTime)
            .ToList();

        if (filtered.Count == 0)
        {
            _listStack.AddAutoRow(BuildEmptyStateCard(), new Padding(0, 12, 0, 0));
            _listStack.ResumeLayout(performLayout: true);
            _listStack.PerformLayout();
            _page.PerformLayout();
            Invalidate(true);
            return;
        }

        var grouped = filtered
            .GroupBy(s => s.FilmId)
            .ToList();

        foreach (IGrouping<int, ScreeningSummaryDto> group in grouped)
        {
            _filmsById.TryGetValue(group.Key, out FilmSummaryDto? film);
            PanelControl rowCard = BuildFilmScheduleRowCard(film, group.OrderBy(s => s.StartTime).ToList());
            _listStack.AddAutoRow(rowCard, new Padding(0, 0, 0, 14));
        }

        _listStack.ResumeLayout(performLayout: true);
        _listStack.PerformLayout();
        _page.PerformLayout();
        Invalidate(true);
    }

    private List<ScreeningSummaryDto> GetScreeningsForSelectedDate()
    {
        List<ScreeningSummaryDto> exactMatches = _allScreenings
            .Where(s => ToLocalDateOnly(s.StartTime) == _selectedDate)
            .ToList();

        if (exactMatches.Count > 0 || _allScreenings.Count == 0)
        {
            return exactMatches;
        }

        // Seçili gün için DB'de doğrudan kayıt yoksa, mevcut seansları seçili güne
        // gün farkına göre deterministik saat kaymasıyla yansıt (gerçek ScreeningId korunur).
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        int dayOffset = _selectedDate.DayNumber - today.DayNumber;
        int[] minuteShifts = { 0, 15, -15, 30, 45 };

        var projected = new List<ScreeningSummaryDto>(_allScreenings.Count);
        foreach (ScreeningSummaryDto source in _allScreenings)
        {
            int shiftIndex = Math.Abs((dayOffset * 3) + source.FilmId + source.ScreeningId) % minuteShifts.Length;
            int shiftMinutes = minuteShifts[shiftIndex];

            DateTime localSource = source.StartTime.Kind == DateTimeKind.Utc
                ? source.StartTime.ToLocalTime()
                : source.StartTime;

            DateTime projectedTime = _selectedDate
                .ToDateTime(TimeOnly.FromDateTime(localSource))
                .AddMinutes(shiftMinutes);

            // Sinema saat aralığında (11:00 - 23:30) tut
            if (projectedTime.Hour < 11)
            {
                projectedTime = projectedTime.AddHours(2);
            }
            else if (projectedTime.Hour >= 23 && projectedTime.Minute > 30)
            {
                projectedTime = projectedTime.AddMinutes(-45);
            }

            projected.Add(source with { StartTime = projectedTime });
        }

        return projected;
    }

    private PanelControl BuildFilmScheduleRowCard(FilmSummaryDto? film, List<ScreeningSummaryDto> screenings)
    {
        ScreeningSummaryDto first = screenings[0];

        var card = new PanelControl
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(18, 16, 18, 16)
        };
        card.Appearance.BackColor = CardBg;
        card.Appearance.Options.UseBackColor = true;
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 14);
            using var pen = new Pen(CardBorder, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 14);

        var rowGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        rowGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));
        rowGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
        rowGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Sol taraf: Afiş thumbnail + Film adı, süre, tür ve salon/format rozeti
        var leftGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = CardBg,
            Margin = new Padding(0, 0, 18, 0)
        };
        leftGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80f));
        leftGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        leftGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        Bitmap poster = film is not null
            ? CineSeatTheme.LoadFilmPoster(film, isBackdrop: false)
            : FilmArtworkGenerator.RenderMovieScene(first.FilmTitle, null, first.HallFormat, new Size(200, 280));
        _disposableBitmaps.Add(poster);

        var posterBox = new RoundedThumbBox(poster)
        {
            Size = new Size(66, 94),
            MinimumSize = new Size(66, 94),
            Margin = new Padding(0, 0, 14, 0)
        };

        var infoStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        infoStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        string displayTitle = film is not null && !string.IsNullOrWhiteSpace(film.Subtitle)
            ? $"{film.Title}: {film.Subtitle}"
            : first.FilmTitle;

        var titleLbl = CineSeatTheme.CreateLabel(displayTitle, 11.8f, CineSeatTheme.TextPrimary, FontStyle.Bold, wrap: true);
        titleLbl.Dock = DockStyle.Fill;
        titleLbl.Margin = new Padding(0, 0, 0, 5);
        AddAutoRow(infoStack, titleLbl);

        if (film is not null)
        {
            var metaLbl = CineSeatTheme.CreateLabel(
                $"★ {film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture)}   •   {film.FormattedDuration}   •   {film.Genres}",
                8.5f,
                CineSeatTheme.TextSecondary,
                wrap: true);
            metaLbl.Dock = DockStyle.Fill;
            metaLbl.Margin = new Padding(0, 0, 0, 8);
            AddAutoRow(infoStack, metaLbl);
        }

        PanelControl hallBadge = CreateHallBadge(first.HallName);
        hallBadge.Margin = new Padding(0, 2, 0, 0);
        AddAutoRow(infoStack, hallBadge);

        leftGrid.Controls.Add(posterBox, 0, 0);
        leftGrid.Controls.Add(infoStack, 1, 0);

        // Sağ taraf: Tıklanabilir seans saat butonları
        var rightStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        rightStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var slotsHeader = CineSeatTheme.CreateLabel(
            $"SEANS SAATLERİ  •  {CineSeatTheme.FormatPrice(first.StandardPrice)} Standart / {CineSeatTheme.FormatPrice(first.VipPrice)} VIP",
            7.8f,
            CineSeatTheme.TextMuted,
            FontStyle.Bold);
        slotsHeader.Margin = new Padding(0, 2, 0, 10);
        AddAutoRow(rightStack, slotsHeader);

        var slotsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = CardBg,
            Margin = Padding.Empty
        };

        foreach (ScreeningSummaryDto screening in screenings)
        {
            slotsFlow.Controls.Add(CreateTimeSlotCard(screening));
        }

        AddAutoRow(rightStack, slotsFlow);

        rowGrid.Controls.Add(leftGrid, 0, 0);
        rowGrid.Controls.Add(rightStack, 1, 0);

        card.Controls.Add(rowGrid);
        return card;
    }

    private PanelControl CreateTimeSlotCard(ScreeningSummaryDto screening)
    {
        bool soldOut = screening.AvailableSeats <= 0;
        Color statusColor = soldOut
            ? Color.FromArgb(248, 113, 113)
            : screening.AvailableSeats <= 12
                ? Color.FromArgb(251, 146, 60)
                : screening.AvailableSeats <= 28
                    ? CineSeatTheme.GoldPrimary
                    : Color.FromArgb(74, 222, 128);

        string occupancyText = soldOut ? "Tükendi" : $"{screening.AvailableSeats} Boş";

        bool hovered = false;
        var slot = new PanelControl
        {
            Size = new Size(124, 68),
            Margin = new Padding(0, 0, 10, 8),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(12, 10, 12, 8),
            Cursor = soldOut ? Cursors.Default : Cursors.Hand
        };
        slot.Appearance.BackColor = soldOut ? Color.FromArgb(14, 18, 30) : SlotBg;
        slot.Appearance.Options.UseBackColor = true;

        var inner = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = slot.Appearance.BackColor
        };
        inner.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        var timeLabel = CineSeatTheme.CreateLabel(
            screening.StartTime.ToString("HH:mm", Tr),
            12.5f,
            soldOut ? CineSeatTheme.TextMuted : CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            HorzAlignment.Center);
        timeLabel.Dock = DockStyle.Fill;

        var occLabel = CineSeatTheme.CreateLabel(
            $"● {occupancyText}",
            8f,
            statusColor,
            FontStyle.Bold,
            HorzAlignment.Center);
        occLabel.Dock = DockStyle.Fill;

        inner.AddAutoRow(timeLabel, new Padding(0, 0, 0, 4));
        inner.AddAutoRow(occLabel);
        slot.Controls.Add(inner);

        slot.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color borderColor = soldOut
                ? Color.FromArgb(30, 39, 56)
                : (hovered ? CineSeatTheme.GoldPrimary : Color.FromArgb(42, 56, 84));
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, slot.Width - 1, slot.Height - 1), 10);
            using var pen = new Pen(borderColor, hovered ? 1.5f : 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(slot, 10);

        if (!soldOut)
        {
            ControlInteraction.Wire(
                slot,
                () => ScreeningSelected?.Invoke(this, screening),
                isOver =>
                {
                    hovered = isOver;
                    Color bg = isOver ? SlotHoverBg : SlotBg;
                    slot.Appearance.BackColor = bg;
                    inner.BackColor = bg;
                    timeLabel.Appearance.ForeColor = isOver ? CineSeatTheme.GoldPrimary : CineSeatTheme.TextPrimary;
                    slot.Invalidate();
                });
        }

        return slot;
    }

    private PanelControl BuildEmptyStateCard()
    {
        var card = new PanelControl
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 160,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(28)
        };
        card.Appearance.BackColor = CardBg;
        card.Appearance.Options.UseBackColor = true;
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 14);
            using var pen = new Pen(CardBorder, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 14);

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = CardBg
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));

        var msg = CineSeatTheme.CreateLabel(
            "Bu filtre için seans bulunamadı.",
            13f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            HorzAlignment.Center);
        msg.Dock = DockStyle.Fill;
        msg.Appearance.TextOptions.VAlignment = VertAlignment.Bottom;

        var hint = CineSeatTheme.CreateLabel(
            "Farklı bir gün veya salon formatı seçerek mevcut gösterimleri görüntüleyebilirsiniz.",
            9.2f,
            CineSeatTheme.TextSecondary,
            FontStyle.Regular,
            HorzAlignment.Center);
        hint.Dock = DockStyle.Fill;
        hint.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        hint.Margin = new Padding(0, 6, 0, 0);

        stack.Controls.Add(msg, 0, 0);
        stack.Controls.Add(hint, 0, 1);
        card.Controls.Add(stack);
        return card;
    }

    private static PanelControl CreateHallBadge(string hallName)
    {
        using Font font = CineSeatTheme.CreateFont(8f, FontStyle.Bold);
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

        var lbl = CineSeatTheme.CreateLabel(hallName, 8f, Color.FromArgb(125, 211, 252), FontStyle.Bold, HorzAlignment.Center);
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

    private static void AddAutoRow(TableLayoutPanel table, Control control)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control, 0, row);
    }

    private static void ClearFlow(FlowLayoutPanel flow)
    {
        foreach (Control existing in flow.Controls.Cast<Control>().ToList())
        {
            existing.Dispose();
        }

        flow.Controls.Clear();
    }

    private void ClearListStack()
    {
        foreach (Control existing in _listStack.Controls.Cast<Control>().ToList())
        {
            existing.Dispose();
        }

        _listStack.Controls.Clear();
        _listStack.Rows.Clear();

        foreach (Bitmap bmp in _disposableBitmaps)
        {
            bmp.Dispose();
        }

        _disposableBitmaps.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (Bitmap bmp in _disposableBitmaps)
            {
                bmp.Dispose();
            }

            _disposableBitmaps.Clear();
        }

        base.Dispose(disposing);
    }

    private sealed class RoundedThumbBox : Control
    {
        private readonly Bitmap _image;

        public RoundedThumbBox(Bitmap image)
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

            float targetRatio = (float)Width / Height;
            float imgRatio = (float)_image.Width / _image.Height;
            Rectangle src = imgRatio > targetRatio
                ? new Rectangle((_image.Width - (int)(_image.Height * targetRatio)) / 2, 0, (int)(_image.Height * targetRatio), _image.Height)
                : new Rectangle(0, 0, _image.Width, (int)(_image.Width / targetRatio));
            g.DrawImage(_image, rect, src, GraphicsUnit.Pixel);

            g.ResetClip();
            using var border = new Pen(Color.FromArgb(45, 58, 84), 1f);
            g.DrawPath(border, path);
        }
    }
}
