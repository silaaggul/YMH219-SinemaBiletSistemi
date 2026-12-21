using System.Drawing;
using System.Drawing.Drawing2D;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public sealed class HomeViewControl : XtraUserControl
{
    private readonly XtraScrollableControl _scrollContainer;
    private readonly TablePanel _pageLayout;
    private readonly PictureEdit[] _carouselSlots = new PictureEdit[5];
    private readonly PanelControl _centerSpotlightFrame;
    private readonly SimpleButton _spotlightActionButton;
    private readonly FlowLayoutPanel _featuredCardsPanel;
    private readonly PanelControl _featuredSectionPanel;
    private readonly PanelControl _footerSectionPanel;
    private readonly LabelControl _emptyStateLabel;
    private TablePanel _featuredHeader = null!;

    private readonly List<FilmSummaryDto> _featuredFilms = new();
    private readonly Bitmap?[] _slotBitmaps = new Bitmap?[5];
    private int _spotlightIndex;

    public event EventHandler<FilmSummaryDto>? FilmTicketRequested;

    public event EventHandler? ExploreFilmsRequested;

    public HomeViewControl()
    {
        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;

        _scrollContainer = new XtraScrollableControl
        {
            Dock = DockStyle.Fill,
            BackColor = CineSeatTheme.BackgroundPrimary,
            AutoScroll = true,
            AutoScrollMargin = Size.Empty
        };

        _pageLayout = new TablePanel
        {
            Location = Point.Empty,
            BackColor = CineSeatTheme.BackgroundPrimary,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        _pageLayout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        _pageLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f)); // 0: Hero
        _pageLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f)); // 1: Öne Çıkan Filmler
        _pageLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f)); // 2: Footer

        PanelControl heroSection = BuildHeroSection(out _centerSpotlightFrame, out _spotlightActionButton);
        _featuredSectionPanel = BuildFeaturedSection(out _featuredCardsPanel, out _emptyStateLabel);
        _footerSectionPanel = BuildFooterSection();

        _pageLayout.Controls.Add(heroSection);
        _pageLayout.SetCell(heroSection, 0, 0);

        _pageLayout.Controls.Add(_featuredSectionPanel);
        _pageLayout.SetCell(_featuredSectionPanel, 1, 0);

        _pageLayout.Controls.Add(_footerSectionPanel);
        _pageLayout.SetCell(_footerSectionPanel, 2, 0);

        _scrollContainer.Controls.Add(_pageLayout);
        Controls.Add(_scrollContainer);

        _scrollContainer.SizeChanged += (_, _) => SyncLayoutToViewport();
        HandleCreated += (_, _) => SyncLayoutToViewport();
    }

    public async Task LoadFeaturedFilmsAsync(
        IFilmService filmService,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filmService);

        IReadOnlyList<FilmSummaryDto> featured = await filmService.GetFeaturedFilmsAsync(cancellationToken);
        if (featured.Count == 0)
        {
            featured = await filmService.GetAllFilmsAsync(cancellationToken: cancellationToken);
        }

        _featuredFilms.Clear();
        _featuredFilms.AddRange(featured);

        int oppenheimerIndex = _featuredFilms.FindIndex(f =>
            f.Title.Equals("Oppenheimer", StringComparison.OrdinalIgnoreCase));
        _spotlightIndex = oppenheimerIndex >= 0 ? oppenheimerIndex : 0;

        RenderCarousel();
        RenderFeaturedCards();
        SyncLayoutToViewport();
    }

    private PanelControl BuildHeroSection(
        out PanelControl centerSpotlightFrame,
        out SimpleButton spotlightActionButton)
    {
        var heroPanel = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(8, 8, 8, 4)
        };
        heroPanel.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        heroPanel.Appearance.Options.UseBackColor = true;

        var heroStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        heroStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        heroStack.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));    // 0: VİZYONDAKİLER
        heroStack.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));    // 1: Alt başlık
        heroStack.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 276f));  // 2: Poster vitrini
        heroStack.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));    // 3: İkon
        heroStack.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));    // 4: Sinemanın Büyülü Dünyası
        heroStack.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));    // 5: Açıklama
        heroStack.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));    // 6: Filmleri Keşfet CTA

        var topTitleLabel = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Margin = new Padding(0, 0, 0, 2),
            Text = "V İ Z Y O N D A K İ L E R"
        };
        topTitleLabel.Appearance.Font = CineSeatTheme.CreateFont(12.5f, FontStyle.Bold);
        topTitleLabel.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
        topTitleLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        topTitleLabel.Appearance.Options.UseFont = true;
        topTitleLabel.Appearance.Options.UseForeColor = true;
        topTitleLabel.Appearance.Options.UseTextOptions = true;

        var topSubtitleLabel = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Margin = new Padding(0, 0, 0, 6),
            Text = "IMAX & VIP Salonlarda Gösterimde"
        };
        topSubtitleLabel.Appearance.Font = CineSeatTheme.CreateFont(9f);
        topSubtitleLabel.Appearance.ForeColor = CineSeatTheme.TextSecondary;
        topSubtitleLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        topSubtitleLabel.Appearance.Options.UseFont = true;
        topSubtitleLabel.Appearance.Options.UseForeColor = true;
        topSubtitleLabel.Appearance.Options.UseTextOptions = true;

        // 5 posterli perspektif vitrin
        var carouselTable = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = CineSeatTheme.BackgroundPrimary,
            Padding = new Padding(0, 2, 0, 4)
        };
        carouselTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 1f));
        carouselTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        carouselTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 0.72f));
        carouselTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 0.90f));
        carouselTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1.36f));
        carouselTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 0.90f));
        carouselTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 0.72f));
        carouselTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        var prevButton = new SimpleButton
        {
            Text = "‹",
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 8, 0)
        };
        CineSeatTheme.StyleArrowButton(prevButton);
        prevButton.Click += (_, _) => RotateCarousel(-1);

        var nextButton = new SimpleButton
        {
            Text = "›",
            Anchor = AnchorStyles.None,
            Margin = new Padding(8, 0, 0, 0)
        };
        CineSeatTheme.StyleArrowButton(nextButton);
        nextButton.Click += (_, _) => RotateCarousel(1);

        carouselTable.Controls.Add(prevButton);
        carouselTable.SetCell(prevButton, 0, 0);
        carouselTable.Controls.Add(nextButton);
        carouselTable.SetCell(nextButton, 0, 6);

        centerSpotlightFrame = new PanelControl
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(8, 0, 8, 0),
            Padding = new Padding(2),
            BorderStyle = BorderStyles.NoBorder
        };
        centerSpotlightFrame.Appearance.BackColor = CineSeatTheme.SurfaceCard;
        centerSpotlightFrame.Appearance.Options.UseBackColor = true;
        PanelControl spotlightFrameRef = centerSpotlightFrame;
        centerSpotlightFrame.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, spotlightFrameRef.Width - 1, spotlightFrameRef.Height - 1);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 10);
            using var pen = new Pen(CineSeatTheme.GoldBorder, 1.5f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(centerSpotlightFrame, 10);

        spotlightActionButton = new SimpleButton
        {
            Dock = DockStyle.Bottom,
            Text = "▶  Detayları Gör / Bilet Al"
        };
        CineSeatTheme.StyleSecondaryOutlineButton(
            spotlightActionButton,
            fontSize: 8.8f,
            cornerRadius: 8,
            horizontalPadding: 14,
            minHeight: 34);
        spotlightActionButton.Appearance.BackColor = Color.FromArgb(22, 27, 42);
        spotlightActionButton.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
        spotlightActionButton.Appearance.BorderColor = CineSeatTheme.GoldBorder;
        spotlightActionButton.Click += (_, _) =>
        {
            if (_featuredFilms.Count > 0)
            {
                FilmTicketRequested?.Invoke(this, _featuredFilms[_spotlightIndex]);
            }
        };

        int[] verticalMargins = { 32, 16, 0, 16, 32 };
        for (int slotIndex = 0; slotIndex < 5; slotIndex++)
        {
            int capturedOffset = slotIndex - 2;
            var picture = new PictureEdit
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyles.NoBorder,
                Cursor = Cursors.Hand
            };
            picture.Properties.SizeMode = PictureSizeMode.Stretch;
            picture.Properties.ReadOnly = true;
            picture.Properties.ShowMenu = false;
            picture.Properties.AllowFocused = false;
            picture.Properties.Appearance.BackColor = CineSeatTheme.SurfaceCard;
            picture.Properties.Appearance.Options.UseBackColor = true;

            picture.Click += (_, _) =>
            {
                if (_featuredFilms.Count == 0)
                {
                    return;
                }

                if (capturedOffset == 0)
                {
                    FilmTicketRequested?.Invoke(this, _featuredFilms[_spotlightIndex]);
                }
                else
                {
                    RotateCarousel(capturedOffset);
                }
            };

            _carouselSlots[slotIndex] = picture;

            // Kutu boyutu değiştikçe afiş, gerçek piksel boyutunda yeniden çizilir
            int capturedSlot = slotIndex;
            picture.SizeChanged += (_, _) => RenderSlot(capturedSlot);

            if (slotIndex == 2)
            {
                centerSpotlightFrame.Controls.Add(picture);
                centerSpotlightFrame.Controls.Add(spotlightActionButton);
                carouselTable.Controls.Add(centerSpotlightFrame);
                carouselTable.SetCell(centerSpotlightFrame, 0, 3);
            }
            else
            {
                var sideWrapper = new PanelControl
                {
                    Dock = DockStyle.Fill,
                    BorderStyle = BorderStyles.NoBorder,
                    Margin = new Padding(6, verticalMargins[slotIndex], 6, verticalMargins[slotIndex]),
                    Padding = new Padding(1)
                };
                sideWrapper.Appearance.BackColor = CineSeatTheme.BorderSubtle;
                sideWrapper.Appearance.Options.UseBackColor = true;
                CineSeatTheme.AttachRoundedRegion(sideWrapper, 8);
                sideWrapper.Controls.Add(picture);

                carouselTable.Controls.Add(sideWrapper);
                carouselTable.SetCell(sideWrapper, 0, slotIndex + 1);
            }
        }

        var emblemLabel = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Margin = new Padding(0, 6, 0, 0),
            Text = "✦"
        };
        emblemLabel.Appearance.Font = CineSeatTheme.CreateFont(12f, FontStyle.Bold);
        emblemLabel.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
        emblemLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        emblemLabel.Appearance.Options.UseFont = true;
        emblemLabel.Appearance.Options.UseForeColor = true;
        emblemLabel.Appearance.Options.UseTextOptions = true;

        var heroHeading = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            AllowHtmlString = true,
            Margin = new Padding(0, 0, 0, 4),
            Text = "<b><color=#FFFFFF>Sinemanın </color><color=#F5B700>Büyülü Dünyası</color></b>"
        };
        heroHeading.Appearance.Font = CineSeatTheme.CreateFont(20f, FontStyle.Bold);
        heroHeading.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        heroHeading.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        heroHeading.Appearance.Options.UseFont = true;
        heroHeading.Appearance.Options.UseTextOptions = true;

        var heroDescription = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Margin = new Padding(0, 0, 0, 8),
            Text = "En sevdiğin filmleri keşfet, seansını seç ve koltuğunu anında ayırt."
        };
        heroDescription.Appearance.Font = CineSeatTheme.CreateFont(9.5f);
        heroDescription.Appearance.ForeColor = CineSeatTheme.TextSecondary;
        heroDescription.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        heroDescription.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        heroDescription.Appearance.Options.UseFont = true;
        heroDescription.Appearance.Options.UseForeColor = true;
        heroDescription.Appearance.Options.UseTextOptions = true;

        var ctaHost = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary,
            Margin = new Padding(0, 0, 0, 4)
        };
        ctaHost.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        ctaHost.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        ctaHost.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        ctaHost.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        var exploreButton = new SimpleButton
        {
            Text = "Filmleri Keşfet  ›",
            Anchor = AnchorStyles.None,
            Margin = new Padding(0)
        };
        CineSeatTheme.StylePrimaryGoldButton(
            exploreButton,
            fontSize: 9.5f,
            cornerRadius: 20,
            horizontalPadding: 26,
            minHeight: 40);
        exploreButton.Click += (_, _) => ExploreFilmsRequested?.Invoke(this, EventArgs.Empty);

        ctaHost.Controls.Add(exploreButton);
        ctaHost.SetCell(exploreButton, 0, 1);

        heroStack.Controls.Add(topTitleLabel);
        heroStack.SetCell(topTitleLabel, 0, 0);
        heroStack.Controls.Add(topSubtitleLabel);
        heroStack.SetCell(topSubtitleLabel, 1, 0);
        heroStack.Controls.Add(carouselTable);
        heroStack.SetCell(carouselTable, 2, 0);
        heroStack.Controls.Add(emblemLabel);
        heroStack.SetCell(emblemLabel, 3, 0);
        heroStack.Controls.Add(heroHeading);
        heroStack.SetCell(heroHeading, 4, 0);
        heroStack.Controls.Add(heroDescription);
        heroStack.SetCell(heroDescription, 5, 0);
        heroStack.Controls.Add(ctaHost);
        heroStack.SetCell(ctaHost, 6, 0);

        heroPanel.Controls.Add(heroStack);
        return heroPanel;
    }

    private PanelControl BuildFeaturedSection(
        out FlowLayoutPanel featuredCardsPanel,
        out LabelControl emptyStateLabel)
    {
        var sectionPanel = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Margin = Padding.Empty,
            Padding = new Padding(8, 4, 8, 2)
        };
        sectionPanel.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        sectionPanel.Appearance.Options.UseBackColor = true;

        var headerTable = new TablePanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary,
            Padding = new Padding(0, 2, 0, 6)
        };
        headerTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        headerTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        headerTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        var sectionTitle = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            AllowHtmlString = true,
            Margin = new Padding(0, 6, 12, 0),
            Text = "<color=#F5B700>★</color>  <b><color=#FFFFFF>Öne Çıkan Filmler</color></b>"
        };
        sectionTitle.Appearance.Font = CineSeatTheme.CreateFont(13.5f, FontStyle.Bold);
        sectionTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        sectionTitle.Appearance.Options.UseFont = true;
        sectionTitle.Appearance.Options.UseTextOptions = true;

        var viewAllButton = new SimpleButton
        {
            Text = "Tüm Filmleri Gör  →",
            Anchor = AnchorStyles.Right,
            Margin = new Padding(12, 0, 0, 0)
        };
        CineSeatTheme.StyleSecondaryOutlineButton(
            viewAllButton,
            fontSize: 9f,
            cornerRadius: 18,
            horizontalPadding: 20,
            minHeight: 36);
        viewAllButton.Click += (_, _) => ExploreFilmsRequested?.Invoke(this, EventArgs.Empty);

        headerTable.Controls.Add(sectionTitle);
        headerTable.SetCell(sectionTitle, 0, 0);
        headerTable.Controls.Add(viewAllButton);
        headerTable.SetCell(viewAllButton, 0, 1);

        emptyStateLabel = new LabelControl
        {
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Visible = false,
            Padding = new Padding(0, 16, 0, 16),
            Text = "Gösterimde öne çıkan film bulunamadı."
        };
        emptyStateLabel.Appearance.Font = CineSeatTheme.CreateFont(9.5f);
        emptyStateLabel.Appearance.ForeColor = CineSeatTheme.TextSecondary;
        emptyStateLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        emptyStateLabel.Appearance.Options.UseFont = true;
        emptyStateLabel.Appearance.Options.UseForeColor = true;
        emptyStateLabel.Appearance.Options.UseTextOptions = true;

        featuredCardsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = CineSeatTheme.BackgroundPrimary,
            WrapContents = true,
            AutoScroll = false,
            Padding = new Padding(0, 2, 0, 0)
        };

        sectionPanel.Controls.Add(featuredCardsPanel);
        sectionPanel.Controls.Add(emptyStateLabel);
        sectionPanel.Controls.Add(headerTable);
        _featuredHeader = headerTable;

        return sectionPanel;
    }

    private PanelControl BuildFooterSection()
    {
        var footerPanel = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Margin = Padding.Empty,
            Padding = new Padding(8, 6, 8, 4)
        };
        footerPanel.Appearance.BackColor = CineSeatTheme.HeaderBackground;
        footerPanel.Appearance.Options.UseBackColor = true;
        footerPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(CineSeatTheme.BorderSubtle, 1f);
            e.Graphics.DrawLine(pen, 0, 0, footerPanel.Width, 0);
        };

        var footerTable = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground
        };
        footerTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        footerTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        footerTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        footerTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        var brandLabel = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Horizontal,
            AllowHtmlString = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 2, 16, 2),
            Text = "<b><color=#FFFFFF>Cine</color><color=#F5B700>Seat</color></b>"
        };
        brandLabel.Appearance.Font = CineSeatTheme.CreateFont(11.5f, FontStyle.Bold);
        brandLabel.Appearance.Options.UseFont = true;

        var linksLabel = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            MinimumSize = new Size(0, 24),
            Height = 24,
            Margin = new Padding(8, 2, 8, 2),
            Text = "Ana Sayfa   •   Filmler   •   Seanslar   •   Biletlerim   •   Hakkında"
        };
        linksLabel.Appearance.Font = CineSeatTheme.CreateFont(8.5f);
        linksLabel.Appearance.ForeColor = CineSeatTheme.TextMuted;
        linksLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        linksLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        linksLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        linksLabel.Appearance.Options.UseFont = true;
        linksLabel.Appearance.Options.UseForeColor = true;
        linksLabel.Appearance.Options.UseTextOptions = true;

        var copyrightLabel = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Horizontal,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(10, 2, 0, 2),
            Text = "© 2026 CineSeat • Tüm hakları saklıdır."
        };
        copyrightLabel.Appearance.Font = CineSeatTheme.CreateFont(8.5f);
        copyrightLabel.Appearance.ForeColor = CineSeatTheme.TextMuted;
        copyrightLabel.Appearance.Options.UseFont = true;
        copyrightLabel.Appearance.Options.UseForeColor = true;

        footerTable.Controls.Add(brandLabel);
        footerTable.SetCell(brandLabel, 0, 0);
        footerTable.Controls.Add(linksLabel);
        footerTable.SetCell(linksLabel, 0, 1);
        footerTable.Controls.Add(copyrightLabel);
        footerTable.SetCell(copyrightLabel, 0, 2);

        footerPanel.Controls.Add(footerTable);
        return footerPanel;
    }

    private void RotateCarousel(int delta)
    {
        if (_featuredFilms.Count == 0)
        {
            return;
        }

        _spotlightIndex = ((_spotlightIndex + delta) % _featuredFilms.Count + _featuredFilms.Count)
            % _featuredFilms.Count;
        RenderCarousel();
    }

    private void RenderCarousel()
    {
        if (_featuredFilms.Count == 0)
        {
            _spotlightActionButton.Enabled = false;
            return;
        }

        _spotlightActionButton.Enabled = true;

        for (int slotIndex = 0; slotIndex < _carouselSlots.Length; slotIndex++)
        {
            RenderSlot(slotIndex);
        }

        _centerSpotlightFrame.Invalidate();
    }

    private void RenderSlot(int slotIndex)
    {
        PictureEdit slot = _carouselSlots[slotIndex];
        if (_featuredFilms.Count == 0 || slot.ClientSize.Width <= 0 || slot.ClientSize.Height <= 0)
        {
            return;
        }

        int offset = slotIndex - 2;
        int filmIndex = ((_spotlightIndex + offset) % _featuredFilms.Count + _featuredFilms.Count)
            % _featuredFilms.Count;

        Bitmap newBitmap = CineSeatTheme.CreateFilmVisual(
            _featuredFilms[filmIndex],
            slot.ClientSize,
            showBadges: false,
            isSpotlight: true);

        slot.Image = newBitmap;
        _slotBitmaps[slotIndex]?.Dispose();
        _slotBitmaps[slotIndex] = newBitmap;
    }

    private void RenderFeaturedCards()
    {
        _featuredCardsPanel.SuspendLayout();

        foreach (Control existing in _featuredCardsPanel.Controls)
        {
            existing.Dispose();
        }

        _featuredCardsPanel.Controls.Clear();

        if (_featuredFilms.Count == 0)
        {
            _emptyStateLabel.Visible = true;
        }
        else
        {
            _emptyStateLabel.Visible = false;
            foreach (FilmSummaryDto film in _featuredFilms)
            {
                var card = new MovieCardControl(film);
                card.TicketRequested += (_, selectedFilm) => FilmTicketRequested?.Invoke(this, selectedFilm);
                _featuredCardsPanel.Controls.Add(card);
            }
        }

        _featuredCardsPanel.ResumeLayout(performLayout: true);
        SyncLayoutToViewport();
    }

    private void SyncLayoutToViewport()
    {
        int viewportWidth = _scrollContainer.ClientSize.Width;
        if (viewportWidth <= 0)
        {
            return;
        }

        // Dikey kaydırma çubuğu açıldığında sağ kenar kesilmesini önleyen güvenli genişlik
        int targetWidth = Math.Max(viewportWidth - SystemInformation.VerticalScrollBarWidth - 2, 680);
        if (_pageLayout.Width != targetWidth)
        {
            _pageLayout.MinimumSize = Size.Empty;
            _pageLayout.MaximumSize = new Size(targetWidth, int.MaxValue);
            _pageLayout.MinimumSize = new Size(targetWidth, 0);
            _pageLayout.Width = targetWidth;
        }

        RecalculateFeaturedGridHeight(targetWidth);

        // İçerik ve kaydırma alanını tam olarak footer'ın altına (Bottom + 8) sabitle
        _pageLayout.PerformLayout();
        int contentBottom = Math.Max(_footerSectionPanel.Bottom, _pageLayout.PreferredSize.Height);
        if (contentBottom > 0)
        {
            _pageLayout.Height = contentBottom;
            _scrollContainer.AutoScrollMinSize = new Size(0, contentBottom + 8);
        }
    }

    private void RecalculateFeaturedGridHeight(int contentWidth)
    {
        if (_featuredFilms.Count == 0 || _featuredCardsPanel.Controls.Count == 0)
        {
            _featuredSectionPanel.Height = 140;
            return;
        }

        Control sampleCard = _featuredCardsPanel.Controls[0];
        int cardFootprintWidth = sampleCard.Width + sampleCard.Margin.Horizontal;
        int cardFootprintHeight = sampleCard.Height + sampleCard.Margin.Vertical;

        int innerWidth = Math.Max(contentWidth - _featuredSectionPanel.Padding.Horizontal - 4, cardFootprintWidth);
        int cardsPerRow = Math.Max(1, innerWidth / cardFootprintWidth);
        int rowCount = (int)Math.Ceiling(_featuredFilms.Count / (double)cardsPerRow);

        // Kartların gerçek alt koordinatına göre sıkı yükseklik hesabı (alt boşluk birikmez)
        _featuredCardsPanel.Width = innerWidth;
        _featuredCardsPanel.PerformLayout();
        int measuredBottom = 0;
        foreach (Control c in _featuredCardsPanel.Controls)
        {
            if (c.Bottom > measuredBottom)
            {
                measuredBottom = c.Bottom;
            }
        }

        int fallbackGridHeight = (rowCount * sampleCard.Height)
            + (Math.Max(0, rowCount - 1) * sampleCard.Margin.Vertical)
            + _featuredCardsPanel.Padding.Top;
        int gridHeight = measuredBottom > 0 ? measuredBottom : fallbackGridHeight;

        _featuredSectionPanel.Height = _featuredHeader.Height + gridHeight + _featuredSectionPanel.Padding.Vertical + 4;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            for (int i = 0; i < _slotBitmaps.Length; i++)
            {
                _carouselSlots[i].Image = null;
                _slotBitmaps[i]?.Dispose();
                _slotBitmaps[i] = null;
            }
        }

        base.Dispose(disposing);
    }
}
