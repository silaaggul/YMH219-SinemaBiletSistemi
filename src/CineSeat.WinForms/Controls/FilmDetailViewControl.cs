using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.WinForms.Forms;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public sealed class FilmDetailViewControl : XtraUserControl
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Color SynopsisColor = Color.FromArgb(226, 232, 240);
    private static readonly Color CastTextColor = Color.FromArgb(203, 213, 225);
    private static readonly Color CinemaYellow = Color.FromArgb(245, 197, 24);

    private readonly ScopedServiceRunner _runner;
    private readonly ScrollablePage _page = new();
    private readonly HeroBannerCanvas _heroCanvas;
    private readonly PanelControl _sessionsSection;
    private readonly SeatSelectionViewControl? _seatSelectionView;
    private readonly List<SessionCardRefs> _sessionCards = new();

    private FilmDetailDto _film;
    private Bitmap? _backdropBitmap;
    private Bitmap? _playBadgeBitmap;
    private int _selectedScreeningId;

    // Hero üzerindeki doğrudan şeffaf kontroller
    private SimpleButton _backButton = null!;
    private LabelControl _metaLabel = null!;
    private LabelControl _titleLabel = null!;
    private LabelControl? _subtitleLabel;
    private FlowLayoutPanel _genreFlowPanel = null!;
    private LabelControl _descriptionLabel = null!;
    private LabelControl _directorHeaderLabel = null!;
    private LabelControl? _castListLabel;
    private LabelControl _starLabel = null!;
    private LabelControl _ratingValueLabel = null!;
    private LabelControl _ratingCaptionLabel = null!;
    private PanelControl? _standardPriceChip;
    private PanelControl? _vipPriceChip;
    private SimpleButton _buyTicketButton = null!;
    private SimpleButton _trailerButton = null!;

    public event EventHandler? BackRequested;

    public FilmDetailViewControl(ScopedServiceRunner runner, FilmDetailDto film)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _film = film ?? throw new ArgumentNullException(nameof(film));

        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;

        ScreeningSummaryDto? initialScreening = _film.Screenings
            .FirstOrDefault(s => s.AvailableSeats > 0)
            ?? _film.Screenings.FirstOrDefault();
        _selectedScreeningId = initialScreening?.ScreeningId ?? 0;

        _backdropBitmap = CineSeatTheme.LoadFilmPoster(_film, isBackdrop: true);
        _playBadgeBitmap = CineSeatTheme.CreatePlayBadgeIcon(22);

        _heroCanvas = BuildHeroBanner();
        _sessionsSection = BuildSessionsSection();

        _page.AddRow(_heroCanvas);
        _page.AddRow(_sessionsSection);

        if (initialScreening is not null)
        {
            _seatSelectionView = new SeatSelectionViewControl(_runner, initialScreening, embeddedMode: true);
            _seatSelectionView.BookingCompleted += OnEmbeddedBookingCompleted;
            _page.AddRow(_seatSelectionView);
        }

        Controls.Add(_page);
    }

    public async Task LoadInitialScreeningAsync()
    {
        if (_seatSelectionView is not null)
        {
            await _seatSelectionView.LoadAsync();
        }
    }

    private HeroBannerCanvas BuildHeroBanner()
    {
        var hero = new HeroBannerCanvas(_backdropBitmap)
        {
            Height = 475
        };

        // 1) ← Filmlere Dön + • Yıl • Süre • Salon
        _backButton = new SimpleButton { Text = "←  Filmlere Dön" };
        StyleHeroBackPill(_backButton);
        _backButton.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);

        string hallPart = string.IsNullOrWhiteSpace(_film.PrimaryHallName)
            ? string.Empty
            : $"  •  {_film.PrimaryHallName}";
        _metaLabel = CreateTransparentLabel(
            $"•   {_film.ReleaseYear}  •  {_film.FormattedDuration}{hallPart}",
            9f,
            CastTextColor);

        hero.Controls.Add(_backButton);
        hero.Controls.Add(_metaLabel);

        // 2) Büyük film adı
        _titleLabel = CreateTransparentLabel(
            _film.Title,
            27f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            wrap: true);
        hero.Controls.Add(_titleLabel);

        // 3) Orijinal ad / alt başlık (italik)
        if (!string.IsNullOrWhiteSpace(_film.Subtitle))
        {
            _subtitleLabel = CreateTransparentLabel(
                _film.Subtitle,
                11.5f,
                CastTextColor,
                FontStyle.Italic,
                wrap: true);
            hero.Controls.Add(_subtitleLabel);
        }

        // 4) Tür etiketleri (WrapContents = true + dinamik metin ölçümü ile kırpmasız FlowLayoutPanel)
        _genreFlowPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };

        string[] genres = _film.Genres.Split(
            new[] { '/', ',' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (string genre in genres)
        {
            PanelControl chip = CreateGenrePill(genre);
            _genreFlowPanel.Controls.Add(chip);
        }

        hero.Controls.Add(_genreFlowPanel);

        // 5) Film özeti
        _descriptionLabel = CreateTransparentLabel(
            _film.Description,
            10f,
            SynopsisColor,
            wrap: true);
        hero.Controls.Add(_descriptionLabel);

        // 6) Yönetmen & Oyuncular (referanstaki iki satırlı düzen)
        string castSuffix = string.IsNullOrWhiteSpace(_film.Cast)
            ? string.Empty
            : "   <color=#64748B>•</color>   <color=#94A3B8>Oyuncular:</color>";
        _directorHeaderLabel = CreateTransparentLabel(
            $"<color=#94A3B8>Yönetmen:</color> <b><color=#FFFFFF>{_film.Director}</color></b>{castSuffix}",
            9.5f,
            CineSeatTheme.TextPrimary,
            wrap: true,
            html: true);
        hero.Controls.Add(_directorHeaderLabel);

        if (!string.IsNullOrWhiteSpace(_film.Cast))
        {
            _castListLabel = CreateTransparentLabel(
                _film.Cast,
                9.5f,
                CastTextColor,
                wrap: true);
            hero.Controls.Add(_castListLabel);
        }

        // 7) ★ IMDb Puanı + Standart & VIP fiyat rozetleri
        _starLabel = CreateTransparentLabel("★", 15f, CinemaYellow, FontStyle.Bold);
        _ratingValueLabel = CreateTransparentLabel(
            _film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture),
            21f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold);
        _ratingCaptionLabel = CreateTransparentLabel(
            $"<color=#E2E8F0>IMDb Puanı</color><br><color=#94A3B8>x{_film.HallPriceMultiplier.ToString("0.00", CultureInfo.InvariantCulture)} Salon</color>",
            8.2f,
            CineSeatTheme.TextSecondary,
            html: true);

        hero.Controls.Add(_starLabel);
        hero.Controls.Add(_ratingValueLabel);
        hero.Controls.Add(_ratingCaptionLabel);

        if (_film.StandardPrice > 0m)
        {
            string stdText = CineSeatTheme.FormatPrice(_film.StandardPrice);
            string vipText = CineSeatTheme.FormatPrice(_film.VipPrice);

            _standardPriceChip = CineSeatTheme.CreateChip(
                $"<color=#CBD5E1>Standart:</color> <b><color=#FFFFFF>{stdText}</color></b>",
                $"Standart: {stdText}",
                CineSeatTheme.TextPrimary,
                Color.FromArgb(51, 65, 85),
                Color.FromArgb(20, 27, 43),
                9f);

            _vipPriceChip = CineSeatTheme.CreateChip(
                $"<color=#EAB308>VIP:</color> <b><color=#F5C518>{vipText}</color></b>",
                $"VIP: {vipText}",
                CinemaYellow,
                Color.FromArgb(140, 104, 21),
                Color.FromArgb(38, 31, 18),
                9f);

            hero.Controls.Add(_standardPriceChip);
            hero.Controls.Add(_vipPriceChip);
        }

        // 8) BİLETİNİ AL & FRAGMAN butonları
        _buyTicketButton = new SimpleButton { Text = "BİLETİNİ AL" };
        StyleHeroPrimaryBuyButton(_buyTicketButton);
        _buyTicketButton.Click += (_, _) => OnBuyTicketButtonClicked();

        _trailerButton = new SimpleButton { Text = "FRAGMAN" };
        StyleHeroTrailerButton(_trailerButton, _playBadgeBitmap);
        _trailerButton.Click += (_, _) => OpenTrailer();

        hero.Controls.Add(_buyTicketButton);
        hero.Controls.Add(_trailerButton);

        hero.SizeChanged += (_, _) => LayoutHeroControls(hero);
        LayoutHeroControls(hero);

        return hero;
    }

    private void LayoutHeroControls(HeroBannerCanvas hero)
    {
        int left = 52;
        int heroWidth = Math.Max(hero.ClientSize.Width, 920);
        int maxTextWidth = Math.Clamp((int)(heroWidth * 0.46f), 420, 560);

        int y = 30;

        // Satır 1: Geri butonu + meta
        _backButton.Location = new Point(left, y);
        _metaLabel.Location = new Point(_backButton.Right + 12, y + (_backButton.Height - _metaLabel.Height) / 2);
        y += _backButton.Height + 22;

        // Satır 2: Film Başlığı
        _titleLabel.MaximumSize = new Size(maxTextWidth + 60, 0);
        _titleLabel.Width = maxTextWidth + 60;
        int titleHeight = _titleLabel.GetPreferredSize(new Size(maxTextWidth + 60, 0)).Height;
        _titleLabel.Location = new Point(left, y);
        y += titleHeight + 6;

        // Satır 3: Orijinal ad
        if (_subtitleLabel is not null)
        {
            _subtitleLabel.MaximumSize = new Size(maxTextWidth, 0);
            _subtitleLabel.Width = maxTextWidth;
            int subHeight = _subtitleLabel.GetPreferredSize(new Size(maxTextWidth, 0)).Height;
            _subtitleLabel.Location = new Point(left, y);
            y += subHeight + 14;
        }
        else
        {
            y += 10;
        }

        // Satır 4: Tür rozetleri (FlowLayoutPanel, WrapContents = true)
        _genreFlowPanel.MaximumSize = new Size(maxTextWidth + 20, 0);
        _genreFlowPanel.Location = new Point(left, y);
        _genreFlowPanel.PerformLayout();
        Size genrePreferred = _genreFlowPanel.GetPreferredSize(new Size(maxTextWidth + 20, 0));
        _genreFlowPanel.Size = new Size(Math.Min(maxTextWidth + 20, Math.Max(genrePreferred.Width, 100)), Math.Max(32, genrePreferred.Height));
        y += _genreFlowPanel.Height + 14;

        // Satır 5: Özet (yüksek DPI'da yönetmen satırıyla çakışmaması için kesin satır yüksekliği)
        _descriptionLabel.MaximumSize = new Size(maxTextWidth, 0);
        _descriptionLabel.Width = maxTextWidth;
        int descHeight = _descriptionLabel.GetPreferredSize(new Size(maxTextWidth, 0)).Height;
        _descriptionLabel.Location = new Point(left, y);
        y += descHeight + 24;

        // Satır 6: Yönetmen & Oyuncular
        _directorHeaderLabel.MaximumSize = new Size(maxTextWidth, 0);
        _directorHeaderLabel.Width = maxTextWidth;
        int dirHeight = _directorHeaderLabel.GetPreferredSize(new Size(maxTextWidth, 0)).Height;
        _directorHeaderLabel.Location = new Point(left, y);
        y += dirHeight + 6;

        if (_castListLabel is not null)
        {
            _castListLabel.MaximumSize = new Size(maxTextWidth, 0);
            _castListLabel.Width = maxTextWidth;
            int castHeight = _castListLabel.GetPreferredSize(new Size(maxTextWidth, 0)).Height;
            _castListLabel.Location = new Point(left, y);
            y += castHeight + 22;
        }
        else
        {
            y += 16;
        }

        // Satır 7: ★ IMDb + Standart & VIP Fiyat Rozetleri (alt taban kırpması olmadan dikey ortalı)
        int ratingValueH = _ratingValueLabel.PreferredSize.Height + 4;
        int ratingCaptionH = _ratingCaptionLabel.PreferredSize.Height + 6;
        int priceChipH = _standardPriceChip?.Height ?? 36;
        int ratingRowHeight = Math.Max(46, Math.Max(ratingValueH, Math.Max(ratingCaptionH, priceChipH)));

        _starLabel.Height = ratingRowHeight;
        _starLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _starLabel.Location = new Point(left, y + (ratingRowHeight - _starLabel.PreferredSize.Height) / 2);

        _ratingValueLabel.Height = ratingRowHeight;
        _ratingValueLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _ratingValueLabel.Location = new Point(_starLabel.Right + 5, y + (ratingRowHeight - _ratingValueLabel.PreferredSize.Height) / 2);

        _ratingCaptionLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _ratingCaptionLabel.Location = new Point(_ratingValueLabel.Right + 8, y + (ratingRowHeight - _ratingCaptionLabel.PreferredSize.Height) / 2);

        int badgeX = _ratingCaptionLabel.Right + 16;
        if (_standardPriceChip is not null)
        {
            _standardPriceChip.Location = new Point(badgeX, y + (ratingRowHeight - _standardPriceChip.Height) / 2);
            badgeX = _standardPriceChip.Right + 10;
        }
        if (_vipPriceChip is not null)
        {
            _vipPriceChip.Location = new Point(badgeX, y + (ratingRowHeight - _vipPriceChip.Height) / 2);
        }

        y += ratingRowHeight + 24;

        // Satır 8: BİLETİNİ AL & FRAGMAN
        _buyTicketButton.Location = new Point(left, y);
        _trailerButton.Location = new Point(_buyTicketButton.Right + 14, y);
        hero.BuyButtonBounds = _buyTicketButton.Bounds;

        int requiredHeight = Math.Max(465, y + _buyTicketButton.Height + 36);
        if (hero.Height != requiredHeight)
        {
            hero.Height = requiredHeight;
        }

        hero.Invalidate();
    }

    private PanelControl BuildSessionsSection()
    {
        var section = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(52, 24, 52, 18)
        };
        section.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        section.Appearance.Options.UseBackColor = true;

        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        // Başlık + Sağdaki Salon rozeti
        var header = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        header.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        header.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        header.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        var titleStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        titleStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        titleStack.AddAutoRow(CineSeatTheme.CreateLabel("Seans Saati Seçin", 14.5f, CineSeatTheme.TextPrimary, FontStyle.Bold));
        titleStack.AddAutoRow(
            CineSeatTheme.CreateLabel(
                "Koltuk haritasını görüntülemek için uygun seans saatine tıklayın.",
                9f,
                CineSeatTheme.TextSecondary),
            new Padding(0, 3, 0, 0));

        header.Controls.Add(titleStack);
        header.SetCell(titleStack, 0, 0);

        if (!string.IsNullOrWhiteSpace(_film.PrimaryHallName))
        {
            PanelControl hallChip = CreateSalonPill(_film.PrimaryHallName);
            hallChip.Anchor = AnchorStyles.Right;
            hallChip.Margin = new Padding(16, 2, 0, 0);
            header.Controls.Add(hallChip);
            header.SetCell(hallChip, 0, 1);
        }

        table.AddAutoRow(header);

        if (_film.Screenings.Count == 0)
        {
            LabelControl empty = CineSeatTheme.CreateLabel(
                "Bu film için şu anda aktif seans bulunmuyor.",
                10f,
                CineSeatTheme.TextSecondary);
            table.AddAutoRow(empty, new Padding(0, 22, 0, 0));
        }
        else
        {
            var cardsFlow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                BackColor = CineSeatTheme.BackgroundPrimary,
                Anchor = AnchorStyles.Left
            };

            foreach (ScreeningSummaryDto screening in _film.Screenings)
            {
                cardsFlow.Controls.Add(CreateSessionCard(screening));
            }

            RefreshSessionCardStyles();
            table.AddAutoRow(cardsFlow, new Padding(0, 20, 0, 0));
        }

        section.Controls.Add(table);
        return section;
    }

    private PanelControl CreateSessionCard(ScreeningSummaryDto screening)
    {
        bool soldOut = screening.AvailableSeats <= 0;

        var card = new PanelControl
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(178, 98),
            Margin = new Padding(0, 0, 14, 14),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(16, 12, 16, 14)
        };
        card.Appearance.Options.UseBackColor = true;

        var cardStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent
        };
        cardStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        LabelControl timeLabel = CineSeatTheme.CreateLabel(
            screening.StartTime.ToString("HH:mm", Tr),
            13.5f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold);
        timeLabel.Dock = DockStyle.Fill;

        LabelControl seatsLabel = CineSeatTheme.CreateLabel(
            soldOut ? "Tükendi" : $"{screening.AvailableSeats} Boş Koltuk",
            9f,
            CineSeatTheme.TextSecondary,
            wrap: true);
        seatsLabel.Dock = DockStyle.Fill;

        cardStack.AddAutoRow(timeLabel, new Padding(0, 0, 0, 8));
        cardStack.AddAutoRow(seatsLabel, new Padding(0, 0, 0, 2));
        card.Controls.Add(cardStack);

        var cardRef = new SessionCardRefs(screening, card, cardStack, timeLabel, seatsLabel, soldOut);
        _sessionCards.Add(cardRef);

        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            bool isSelected = _selectedScreeningId == screening.ScreeningId && !cardRef.SoldOut;
            Color borderColor = isSelected || cardRef.IsHovered
                ? Color.FromArgb(217, 155, 22)
                : Color.FromArgb(30, 41, 59);
            float borderWidth = isSelected || cardRef.IsHovered ? 1.6f : 1f;

            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 12);
            using var pen = new Pen(borderColor, borderWidth);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 12);

        if (!soldOut)
        {
            ControlInteraction.Wire(
                card,
                () => _ = SelectScreeningAsync(cardRef.Screening),
                hovered =>
                {
                    cardRef.IsHovered = hovered;
                    RefreshSessionCardStyles();
                });
        }

        return card;
    }

    private void RefreshSessionCardStyles()
    {
        foreach (SessionCardRefs item in _sessionCards)
        {
            bool isSelected = !item.SoldOut && item.Screening.ScreeningId == _selectedScreeningId;

            Color cardBg;
            if (item.SoldOut)
            {
                cardBg = Color.FromArgb(14, 19, 31);
                item.TimeLabel.Appearance.ForeColor = CineSeatTheme.TextMuted;
                item.SeatsLabel.Appearance.ForeColor = Color.FromArgb(248, 113, 113);
            }
            else if (isSelected)
            {
                cardBg = Color.FromArgb(36, 29, 18);
                item.TimeLabel.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
                item.SeatsLabel.Appearance.ForeColor = Color.FromArgb(168, 178, 196);
            }
            else if (item.IsHovered)
            {
                cardBg = Color.FromArgb(22, 30, 50);
                item.TimeLabel.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
                item.SeatsLabel.Appearance.ForeColor = CineSeatTheme.TextSecondary;
            }
            else
            {
                cardBg = Color.FromArgb(15, 21, 36);
                item.TimeLabel.Appearance.ForeColor = CineSeatTheme.TextPrimary;
                item.SeatsLabel.Appearance.ForeColor = CineSeatTheme.TextMuted;
            }

            item.Card.Appearance.BackColor = cardBg;
            item.CardStack.BackColor = cardBg;
            item.Card.Invalidate();
        }
    }

    private async Task SelectScreeningAsync(ScreeningSummaryDto screening)
    {
        if (screening.AvailableSeats <= 0)
        {
            return;
        }

        _selectedScreeningId = screening.ScreeningId;
        RefreshSessionCardStyles();

        if (_seatSelectionView is null)
        {
            return;
        }

        try
        {
            UseWaitCursor = true;
            await _seatSelectionView.LoadScreeningAsync(screening);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                FindForm(),
                $"Seans koltuk haritası yüklenirken bir hata oluştu:\n{ex.Message}",
                "CineSeat – Hata",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async void OnEmbeddedBookingCompleted(object? sender, EventArgs e)
    {
        try
        {
            FilmDetailDto refreshed = await _runner.RunAsync<IFilmService, FilmDetailDto>(
                service => service.GetFilmDetailAsync(_film.Id));
            _film = refreshed;

            foreach (SessionCardRefs cardRef in _sessionCards)
            {
                ScreeningSummaryDto? updated = refreshed.Screenings
                    .FirstOrDefault(s => s.ScreeningId == cardRef.Screening.ScreeningId);
                if (updated is null)
                {
                    continue;
                }

                cardRef.Screening = updated;
                cardRef.SoldOut = updated.AvailableSeats <= 0;
                cardRef.SeatsLabel.Text = cardRef.SoldOut ? "Tükendi" : $"{updated.AvailableSeats} Boş Koltuk";
            }

            RefreshSessionCardStyles();
        }
        catch
        {
            // Arka plan yenileme hatası kullanıcı akışını kesmez.
        }
    }

    private void OnBuyTicketButtonClicked()
    {
        if (_seatSelectionView is not null)
        {
            _page.ScrollControlIntoView(_seatSelectionView);
            return;
        }

        _page.ScrollControlIntoView(_sessionsSection);
    }

    private static LabelControl CreateTransparentLabel(
        string text,
        float fontSize,
        Color color,
        FontStyle style = FontStyle.Regular,
        bool wrap = false,
        bool html = false)
    {
        LabelControl label = CineSeatTheme.CreateLabel(text, fontSize, color, style, wrap: wrap, html: html);
        label.BackColor = Color.Transparent;
        label.Appearance.BackColor = Color.Transparent;
        label.Appearance.Options.UseBackColor = true;
        return label;
    }

    private static PanelControl CreateGenrePill(string genre)
    {
        using Font font = CineSeatTheme.CreateFont(8.8f, FontStyle.Bold);
        Size textSize = TextRenderer.MeasureText(
            genre,
            font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

        int width = textSize.Width + 28;
        int height = Math.Max(30, textSize.Height + 12);

        var pill = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Size = new Size(width, height),
            MinimumSize = new Size(width, height),
            Margin = new Padding(0, 0, 10, 8),
            Padding = new Padding(8, 2, 8, 2)
        };
        pill.Appearance.BackColor = Color.FromArgb(28, 35, 52);
        pill.Appearance.Options.UseBackColor = true;

        LabelControl lbl = CineSeatTheme.CreateLabel(
            genre,
            8.8f,
            Color.FromArgb(226, 232, 240),
            FontStyle.Bold,
            HorzAlignment.Center);
        lbl.AutoSizeMode = LabelAutoSizeMode.None;
        lbl.Dock = DockStyle.Fill;
        lbl.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        lbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lbl.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;
        pill.Controls.Add(lbl);

        pill.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, pill.Width - 1, pill.Height - 1), 7);
            using var pen = new Pen(Color.FromArgb(62, 78, 110), 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(pill, 7);
        return pill;
    }

    private static PanelControl CreateSalonPill(string hallName)
    {
        using Font font = CineSeatTheme.CreateFont(8.8f, FontStyle.Bold);
        Size textSize = TextRenderer.MeasureText(
            hallName,
            font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

        int width = textSize.Width + 32;
        int height = Math.Max(32, textSize.Height + 12);

        var pill = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Size = new Size(width, height),
            MinimumSize = new Size(width, height),
            Padding = new Padding(10, 2, 10, 2)
        };
        pill.Appearance.BackColor = Color.FromArgb(13, 25, 45);
        pill.Appearance.Options.UseBackColor = true;

        LabelControl lbl = CineSeatTheme.CreateLabel(
            hallName,
            8.8f,
            Color.FromArgb(125, 211, 252),
            FontStyle.Bold,
            HorzAlignment.Center);
        lbl.AutoSizeMode = LabelAutoSizeMode.None;
        lbl.Dock = DockStyle.Fill;
        lbl.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        lbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lbl.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;
        pill.Controls.Add(lbl);

        pill.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, pill.Width - 1, pill.Height - 1), height / 2);
            using var pen = new Pen(Color.FromArgb(30, 64, 110), 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(pill, height / 2);
        return pill;
    }

    private static void StyleHeroBackPill(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.UltraFlat;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = Color.FromArgb(20, 26, 40);
        button.Appearance.ForeColor = Color.FromArgb(226, 232, 240);
        button.Appearance.BorderColor = Color.FromArgb(45, 58, 84);
        button.Appearance.Font = CineSeatTheme.CreateFont(8.8f, FontStyle.Bold);
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;

        button.AppearanceHovered.BackColor = Color.FromArgb(30, 40, 62);
        button.AppearanceHovered.ForeColor = CineSeatTheme.GoldPrimary;
        button.AppearanceHovered.BorderColor = CineSeatTheme.GoldBorder;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;

        CineSeatTheme.SizeButtonToText(button, horizontalPadding: 15, verticalPadding: 6, minHeight: 32);
        CineSeatTheme.AttachRoundedRegion(button, 16);
    }

    private static void StyleHeroPrimaryBuyButton(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.NoBorder;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = CinemaYellow;
        button.Appearance.ForeColor = Color.FromArgb(11, 15, 26);
        button.Appearance.Font = CineSeatTheme.CreateFont(10f, FontStyle.Bold);
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseFont = true;

        button.AppearanceHovered.BackColor = CineSeatTheme.GoldHover;
        button.AppearanceHovered.ForeColor = Color.FromArgb(11, 15, 26);
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;

        CineSeatTheme.SizeButtonToText(button, horizontalPadding: 26, verticalPadding: 10, minWidth: 170, minHeight: 46);
        CineSeatTheme.AttachRoundedRegion(button, 10);
    }

    private static void StyleHeroTrailerButton(SimpleButton button, Bitmap? playBadge)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.UltraFlat;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = Color.FromArgb(12, 16, 26);
        button.Appearance.ForeColor = Color.White;
        button.Appearance.BorderColor = Color.FromArgb(46, 58, 82);
        button.Appearance.Font = CineSeatTheme.CreateFont(10f, FontStyle.Bold);
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;

        button.AppearanceHovered.BackColor = Color.FromArgb(22, 30, 48);
        button.AppearanceHovered.ForeColor = CinemaYellow;
        button.AppearanceHovered.BorderColor = CineSeatTheme.GoldBorder;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;

        if (playBadge is not null)
        {
            button.ImageOptions.Image = playBadge;
            button.ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
            button.ImageOptions.ImageToTextIndent = 10;
        }

        CineSeatTheme.SizeButtonToText(button, horizontalPadding: 34, verticalPadding: 10, minWidth: 174, minHeight: 46);
        CineSeatTheme.AttachRoundedRegion(button, 10);
    }

    private void OpenTrailer()
    {
        string? url = _film.TrailerUrl;
        if (!string.IsNullOrWhiteSpace(url)
            && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            TrailerModalForm.ShowModal(FindForm(), _film.Title, _film.Subtitle, uri.AbsoluteUri);
            return;
        }

        XtraMessageBox.Show(
            FindForm(),
            "Bu film için henüz bir fragman bağlantısı tanımlanmamış.",
            "CineSeat – Fragman",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _trailerButton.ImageOptions.Image = null;
            _playBadgeBitmap?.Dispose();
            _playBadgeBitmap = null;

            _backdropBitmap?.Dispose();
            _backdropBitmap = null;
        }

        base.Dispose(disposing);
    }

    private sealed class SessionCardRefs
    {
        public ScreeningSummaryDto Screening { get; set; }
        public PanelControl Card { get; }
        public TablePanel CardStack { get; }
        public LabelControl TimeLabel { get; }
        public LabelControl SeatsLabel { get; }
        public bool SoldOut { get; set; }
        public bool IsHovered { get; set; }

        public SessionCardRefs(
            ScreeningSummaryDto screening,
            PanelControl card,
            TablePanel cardStack,
            LabelControl timeLabel,
            LabelControl seatsLabel,
            bool soldOut)
        {
            Screening = screening;
            Card = card;
            CardStack = cardStack;
            TimeLabel = timeLabel;
            SeatsLabel = seatsLabel;
            SoldOut = soldOut;
        }
    }

    /// <summary>
    /// Sağ yarıda tam genişlik sinematik film görseli ve soldan sağa çok duraklı
    /// #0B0F1A gradyan karartma çizen çift tamponlu (DoubleBuffered) Hero tuvali.
    /// </summary>
    private sealed class HeroBannerCanvas : Panel
    {
        private readonly Bitmap? _backdrop;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Rectangle BuyButtonBounds { get; set; }

        public HeroBannerCanvas(Bitmap? backdrop)
        {
            _backdrop = backdrop;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = CineSeatTheme.BackgroundPrimary;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = Math.Max(Width, 10);
            int h = Math.Max(Height, 10);

            using (var baseBrush = new SolidBrush(CineSeatTheme.BackgroundPrimary))
            {
                g.FillRectangle(baseBrush, 0, 0, w, h);
            }

            if (_backdrop is not null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                int artLeft = (int)(w * 0.26f);
                var destRect = new Rectangle(artLeft, 0, w - artLeft, h);
                DrawCover(g, _backdrop, destRect);
            }

            // Soldan sağa çok duraklı koyu lacivert (#0B0F1A) sinematik gradyan
            using (var horizFade = new LinearGradientBrush(
                new Rectangle(0, 0, w, h),
                CineSeatTheme.BackgroundPrimary,
                Color.Transparent,
                LinearGradientMode.Horizontal))
            {
                horizFade.InterpolationColors = new ColorBlend
                {
                    Positions = new[] { 0.0f, 0.30f, 0.46f, 0.66f, 0.86f, 1.0f },
                    Colors = new[]
                    {
                        Color.FromArgb(255, 8, 11, 20),
                        Color.FromArgb(252, 10, 14, 24),
                        Color.FromArgb(210, 11, 15, 26),
                        Color.FromArgb(80, 11, 15, 26),
                        Color.FromArgb(20, 11, 15, 26),
                        Color.FromArgb(70, 11, 15, 26)
                    }
                };
                g.FillRectangle(horizFade, 0, 0, w, h);
            }

            // Alt kenar yumuşak geçişi
            int bottomFadeHeight = Math.Min(84, h / 3);
            using (var bottomFade = new LinearGradientBrush(
                new Rectangle(0, h - bottomFadeHeight, w, bottomFadeHeight),
                Color.FromArgb(0, 11, 15, 26),
                Color.FromArgb(245, 11, 15, 26),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(bottomFade, 0, h - bottomFadeHeight, w, bottomFadeHeight);
            }

            // BİLETİNİ AL butonu altında referans görseldeki yumuşak altın parlama
            if (BuyButtonBounds.Width > 0)
            {
                Rectangle glowRect = Rectangle.Inflate(BuyButtonBounds, 28, 22);
                glowRect.Offset(0, 8);
                using var glowPath = new GraphicsPath();
                glowPath.AddEllipse(glowRect);
                using var glowBrush = new PathGradientBrush(glowPath)
                {
                    CenterColor = Color.FromArgb(62, 245, 197, 24),
                    SurroundColors = new[] { Color.FromArgb(0, 245, 197, 24) }
                };
                g.FillPath(glowBrush, glowPath);
            }

            using var bottomBorder = new Pen(Color.FromArgb(24, 33, 52), 1f);
            g.DrawLine(bottomBorder, 0, h - 1, w, h - 1);
        }

        private static void DrawCover(Graphics g, Image image, Rectangle target)
        {
            if (target.Width <= 0 || target.Height <= 0)
            {
                return;
            }

            float targetRatio = (float)target.Width / target.Height;
            float imageRatio = (float)image.Width / image.Height;

            Rectangle src;
            if (imageRatio > targetRatio)
            {
                int cropWidth = (int)(image.Height * targetRatio);
                int x = (image.Width - cropWidth) / 2;
                src = new Rectangle(x, 0, cropWidth, image.Height);
            }
            else
            {
                int cropHeight = (int)(image.Width / targetRatio);
                int y = (image.Height - cropHeight) / 2;
                src = new Rectangle(0, y, image.Width, cropHeight);
            }

            g.DrawImage(image, target, src, GraphicsUnit.Pixel);
        }
    }
}
