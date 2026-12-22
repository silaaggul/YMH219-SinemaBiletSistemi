using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using CineSeat.Application.DTOs;
using DevExpress.LookAndFeel;
using DevExpress.UserSkins;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Microsoft.Extensions.Caching.Memory;

namespace CineSeat.WinForms.Theme;

public static class CineSeatTheme
{
    public static readonly Color BackgroundPrimary = Color.FromArgb(11, 15, 26);       // #0B0F1A
    public static readonly Color HeaderBackground = Color.FromArgb(13, 18, 32);        // #0D1220
    public static readonly Color SurfaceCard = Color.FromArgb(18, 25, 43);             // #12192B
    public static readonly Color SurfaceCardHover = Color.FromArgb(24, 34, 58);        // #18223A
    public static readonly Color SurfaceElevated = Color.FromArgb(22, 31, 52);         // #161F34
    public static readonly Color BorderSubtle = Color.FromArgb(34, 46, 74);            // #222E4A

    public static readonly Color GoldPrimary = Color.FromArgb(245, 183, 0);            // #F5B700
    public static readonly Color GoldHover = Color.FromArgb(255, 200, 36);             // #FFC824
    public static readonly Color GoldSoftFill = Color.FromArgb(46, 36, 16);            // #2E2410
    public static readonly Color GoldBorder = Color.FromArgb(186, 136, 18);            // #BA8812

    public static readonly Color TextPrimary = Color.White;
    public static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);        // #94A3B8
    public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);            // #64748B

    public const string FontFamilyName = "Segoe UI";

    private static readonly MemoryCache PosterCache = new(new MemoryCacheOptions());
    private static readonly object PosterCacheLock = new();
    private static bool _postersEnsured;

    public static void ApplyGlobalLookAndFeel()
    {
        BonusSkins.Register();
        WindowsFormsSettings.ForceDirectXPaint();
        WindowsFormsSettings.AllowAutoScale = DefaultBoolean.True;
        WindowsFormsSettings.ScrollUIMode = ScrollUIMode.Fluent;
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI, SkinSvgPalette.WXI.Darkness);
        EnsureRuntimePosters();
    }

    public static void EnsureRuntimePosters()
    {
        if (_postersEnsured)
        {
            return;
        }

        try
        {
            string runtimePostersDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Posters");
            FilmArtworkGenerator.EnsurePosterFilesExist(runtimePostersDir);
            _postersEnsured = true;
        }
        catch
        {
            // Yazma izni olmayan ortamlarda bellek içi üretim devreye girer.
        }
    }

    public static Bitmap CreatePlayBadgeIcon(int diameter = 22)
    {
        var bmp = new Bitmap(diameter, diameter);
        bmp.SetResolution(96f, 96f);
        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var circleBrush = new SolidBrush(GoldPrimary))
        {
            g.FillEllipse(circleBrush, 1, 1, diameter - 2, diameter - 2);
        }

        float cx = diameter / 2f;
        float cy = diameter / 2f;
        float r = diameter * 0.22f;
        PointF[] triangle =
        {
            new(cx - r * 0.65f, cy - r),
            new(cx - r * 0.65f, cy + r),
            new(cx + r * 1.05f, cy)
        };

        using (var triBrush = new SolidBrush(BackgroundPrimary))
        {
            g.FillPolygon(triBrush, triangle);
        }

        return bmp;
    }

    public static string FormatPrice(decimal amount)
    {
        CultureInfo tr = CultureInfo.GetCultureInfo("tr-TR");
        string text = amount % 1m == 0m ? amount.ToString("0", tr) : amount.ToString("0.00", tr);
        return $"{text} ₺";
    }

    public static LabelControl CreateLabel(
        string text,
        float fontSize,
        Color color,
        FontStyle style = FontStyle.Regular,
        HorzAlignment align = HorzAlignment.Near,
        bool wrap = false,
        bool html = false)
    {
        var label = new LabelControl { Text = text, AllowHtmlString = html };
        label.Appearance.Font = CreateFont(fontSize, style);
        label.Appearance.ForeColor = color;
        label.Appearance.TextOptions.HAlignment = align;
        label.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        label.Appearance.Options.UseTextOptions = true;

        if (wrap)
        {
            label.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            label.AutoSizeMode = LabelAutoSizeMode.Vertical;
        }

        return label;
    }

    public static PanelControl CreateChip(
        string htmlText,
        string plainText,
        Color foreColor,
        Color borderColor,
        Color backColor,
        float fontSize = 8.5f,
        FontStyle style = FontStyle.Bold)
    {
        LabelControl label = CreateLabel(htmlText, fontSize, foreColor, style, HorzAlignment.Center, html: true);
        label.AutoSizeMode = LabelAutoSizeMode.None;
        label.Dock = DockStyle.Fill;
        label.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        label.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        label.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;

        using Font font = CreateFont(fontSize, style);
        Size textSize = TextRenderer.MeasureText(
            plainText,
            font,
            Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

        var panel = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Size = new Size(textSize.Width + 34, Math.Max(34, textSize.Height + 16)),
            Margin = new Padding(0, 0, 8, 0),
            Padding = new Padding(10, 2, 10, 2)
        };
        panel.Appearance.BackColor = backColor;
        panel.Appearance.Options.UseBackColor = true;

        panel.Controls.Add(label);

        panel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CreateRoundedRectanglePath(
                new Rectangle(0, 0, panel.Width - 1, panel.Height - 1), 9);
            using var pen = new Pen(borderColor, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        AttachRoundedRegion(panel, 9);
        return panel;
    }

    public static PanelControl CreateDivider()
    {
        var divider = new PanelControl
        {
            Dock = DockStyle.Fill,
            Height = 1,
            BorderStyle = BorderStyles.NoBorder,
            Margin = new Padding(0, 12, 0, 12)
        };
        divider.Appearance.BackColor = BorderSubtle;
        divider.Appearance.Options.UseBackColor = true;
        return divider;
    }

    public static Font CreateFont(float size, FontStyle style = FontStyle.Regular)
    {
        return new Font(FontFamilyName, size, style, GraphicsUnit.Point);
    }

    public static Font CreatePixelFont(float pixelSize, FontStyle style = FontStyle.Regular)
    {
        return new Font(FontFamilyName, pixelSize, style, GraphicsUnit.Pixel);
    }

    public static void SizeButtonToText(
        SimpleButton button,
        int horizontalPadding = 18,
        int verticalPadding = 8,
        int minWidth = 0,
        int minHeight = 34)
    {
        Font font = button.Appearance.Font ?? button.Font;
        Size textSize = TextRenderer.MeasureText(
            button.Text,
            font,
            new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

        int width = Math.Max(minWidth, textSize.Width + (horizontalPadding * 2));
        int height = Math.Max(minHeight, textSize.Height + (verticalPadding * 2));

        button.Size = new Size(width, height);
        button.MinimumSize = new Size(width, height);
    }

    public static void StylePrimaryGoldButton(
        SimpleButton button,
        float fontSize = 9.5f,
        int cornerRadius = 18,
        int horizontalPadding = 22,
        int minHeight = 38)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.NoBorder;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = GoldPrimary;
        button.Appearance.ForeColor = BackgroundPrimary;
        button.Appearance.Font = CreateFont(fontSize, FontStyle.Bold);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseTextOptions = true;

        button.AppearanceHovered.BackColor = GoldHover;
        button.AppearanceHovered.ForeColor = BackgroundPrimary;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;

        button.AppearancePressed.BackColor = GoldBorder;
        button.AppearancePressed.ForeColor = BackgroundPrimary;
        button.AppearancePressed.Options.UseBackColor = true;
        button.AppearancePressed.Options.UseForeColor = true;

        SizeButtonToText(button, horizontalPadding, 8, minHeight: minHeight);
        AttachRoundedRegion(button, cornerRadius);
    }

    public static void StyleSecondaryOutlineButton(
        SimpleButton button,
        float fontSize = 9f,
        int cornerRadius = 16,
        int horizontalPadding = 18,
        int minHeight = 36)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.UltraFlat;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = SurfaceCard;
        button.Appearance.ForeColor = TextPrimary;
        button.Appearance.BorderColor = BorderSubtle;
        button.Appearance.Font = CreateFont(fontSize, FontStyle.Bold);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseTextOptions = true;

        button.AppearanceHovered.BackColor = SurfaceCardHover;
        button.AppearanceHovered.ForeColor = GoldPrimary;
        button.AppearanceHovered.BorderColor = GoldBorder;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;

        SizeButtonToText(button, horizontalPadding, 8, minHeight: minHeight);
        AttachRoundedRegion(button, cornerRadius);
    }

    public static void StyleNavButton(SimpleButton button, bool isActive)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        if (isActive)
        {
            button.ButtonStyle = BorderStyles.UltraFlat;
            button.Appearance.BackColor = GoldSoftFill;
            button.Appearance.ForeColor = GoldPrimary;
            button.Appearance.BorderColor = GoldBorder;
            button.Appearance.Font = CreateFont(9f, FontStyle.Bold);
        }
        else
        {
            button.ButtonStyle = BorderStyles.NoBorder;
            button.Appearance.BackColor = HeaderBackground;
            button.Appearance.ForeColor = TextSecondary;
            button.Appearance.BorderColor = HeaderBackground;
            button.Appearance.Font = CreateFont(9f, FontStyle.Regular);
        }

        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseTextOptions = true;

        button.AppearanceHovered.BackColor = isActive ? GoldSoftFill : SurfaceCard;
        button.AppearanceHovered.ForeColor = isActive ? GoldPrimary : TextPrimary;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;

        SizeButtonToText(button, horizontalPadding: 13, verticalPadding: 7, minWidth: 72, minHeight: 34);
        AttachRoundedRegion(button, 16);
    }

    public static void StyleGoldLinkButton(SimpleButton button, float fontSize = 8.5f)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.NoBorder;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = SurfaceCard;
        button.Appearance.ForeColor = GoldPrimary;
        button.Appearance.Font = CreateFont(fontSize, FontStyle.Bold);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseTextOptions = true;

        button.AppearanceHovered.BackColor = SurfaceCardHover;
        button.AppearanceHovered.ForeColor = GoldHover;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;

        SizeButtonToText(button, horizontalPadding: 6, verticalPadding: 2, minWidth: 64, minHeight: 24);
    }

    public static void StyleArrowButton(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.UltraFlat;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = SurfaceCard;
        button.Appearance.ForeColor = TextSecondary;
        button.Appearance.BorderColor = BorderSubtle;
        button.Appearance.Font = CreateFont(12f, FontStyle.Bold);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseTextOptions = true;

        button.AppearanceHovered.BackColor = GoldSoftFill;
        button.AppearanceHovered.ForeColor = GoldPrimary;
        button.AppearanceHovered.BorderColor = GoldBorder;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;

        button.Size = new Size(36, 36);
        button.MinimumSize = new Size(36, 36);
        AttachRoundedRegion(button, 18);
    }

    public static void AttachRoundedRegion(Control control, int radius)
    {
        if (control.Tag is string tag && tag == "__rounded_attached__")
        {
            ApplyRoundedRegionNow(control, radius);
            return;
        }

        control.Tag = "__rounded_attached__";
        control.SizeChanged += (_, _) => ApplyRoundedRegionNow(control, radius);
        control.HandleCreated += (_, _) => ApplyRoundedRegionNow(control, radius);
        ApplyRoundedRegionNow(control, radius);
    }

    private static void ApplyRoundedRegionNow(Control control, int radius)
    {
        if (control.Width <= 0 || control.Height <= 0)
        {
            return;
        }

        using GraphicsPath path = CreateRoundedRectanglePath(
            new Rectangle(0, 0, control.Width, control.Height),
            radius);

        Region? oldRegion = control.Region;
        control.Region = new Region(path);
        oldRegion?.Dispose();
    }

    public static GraphicsPath CreateRoundedRectanglePath(Rectangle bounds, int radius)
    {
        int diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();

        if (diameter <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Bitmap LoadFilmPoster(FilmDetailDto film, bool isBackdrop = true)
    {
        ArgumentNullException.ThrowIfNull(film);

        var summary = new FilmSummaryDto(
            film.Id,
            film.Title,
            film.Subtitle,
            film.Genres,
            film.ReleaseYear,
            film.DurationMinutes,
            film.FormattedDuration,
            film.ImdbRating,
            film.PosterPath,
            film.IsFeatured,
            film.PrimaryHallName);

        return LoadFilmPoster(summary, isBackdrop);
    }

    public static Bitmap LoadFilmPoster(FilmSummaryDto film, bool isBackdrop = false)
    {
        ArgumentNullException.ThrowIfNull(film);
        EnsureRuntimePosters();

        string cacheKey = $"poster:{film.Id}:{film.Title}:{film.PosterPath}:backdrop={isBackdrop}";

        lock (PosterCacheLock)
        {
            if (PosterCache.TryGetValue(cacheKey, out Bitmap? cached) && cached is not null)
            {
                return new Bitmap(cached);
            }

            Size targetSize = isBackdrop ? new Size(1600, 900) : new Size(960, 630);
            Bitmap baseBitmap;

            Image? loadedFromFile = TryLoadPosterImage(film.PosterPath)
                ?? TryLoadPosterImage(ResolvePosterPathByTitle(film.Title));

            if (loadedFromFile is not null)
            {
                using (loadedFromFile)
                {
                    baseBitmap = new Bitmap(targetSize.Width, targetSize.Height);
                    baseBitmap.SetResolution(96f, 96f);
                    using Graphics g = Graphics.FromImage(baseBitmap);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    DrawImageCover(g, loadedFromFile, new Rectangle(0, 0, targetSize.Width, targetSize.Height));
                }
            }
            else
            {
                baseBitmap = FilmArtworkGenerator.RenderMovieScene(
                    film.Title,
                    film.Subtitle,
                    film.Genres,
                    targetSize);
            }

            var entryOptions = new MemoryCacheEntryOptions()
                .SetSlidingExpiration(TimeSpan.FromMinutes(30))
                .RegisterPostEvictionCallback((_, value, _, _) => (value as IDisposable)?.Dispose());

            PosterCache.Set(cacheKey, baseBitmap, entryOptions);
            return new Bitmap(baseBitmap);
        }
    }

    public static Bitmap CreateFilmVisual(
        FilmSummaryDto film,
        Size size,
        bool showBadges = true,
        bool isSpotlight = false,
        float uiScale = 1f)
    {
        // Bitmap kutuyla aynı boyutta olmalı; büyük bir alt sınır dar kutularda görseli ezer
        int width = Math.Max(size.Width, 8);
        int height = Math.Max(size.Height, 8);

        var bitmap = new Bitmap(width, height);
        bitmap.SetResolution(96f, 96f);

        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        DrawPosterFromSource(g, film, new Rectangle(0, 0, width, height));

        // Alt kısma kartla yumuşak bütünleşen koyu sinematik gradyan
        using (var bottomFade = new LinearGradientBrush(
            new Rectangle(0, height / 3, width, height - (height / 3)),
            Color.FromArgb(0, 11, 15, 26),
            Color.FromArgb(isSpotlight ? 230 : 195, 14, 20, 35),
            LinearGradientMode.Vertical))
        {
            g.FillRectangle(bottomFade, 0, height / 3, width, height - (height / 3));
        }

        // Afişin kendi başlığı varsa üzerine ikinci bir başlık çizilmez (yazı çakışmasını önler)
        if (isSpotlight && !HasLocalPoster(film))
        {
            DrawSpotlightTypography(g, film, width, height);
        }

        if (showBadges)
        {
            DrawImdbBadge(g, film.ImdbRating, width, uiScale);

            if (!string.IsNullOrWhiteSpace(film.PrimaryHallName))
            {
                DrawHallBadge(g, film.PrimaryHallName, width, height, uiScale);
            }
        }

        return bitmap;
    }

    /// <summary>
    /// Afişi orijinal dosyasından tek adımda (tek yeniden örnekleme) hedef alana crop-to-fill çizer.
    /// </summary>
    private static void DrawPosterFromSource(Graphics g, FilmSummaryDto film, Rectangle target)
    {
        EnsureRuntimePosters();
        string cacheKey = $"source:{film.Id}:{film.Title}:{film.PosterPath}";

        lock (PosterCacheLock)
        {
            if (!PosterCache.TryGetValue(cacheKey, out Image? source) || source is null)
            {
                source = TryLoadPosterImage(film.PosterPath)
                    ?? TryLoadPosterImage(ResolvePosterPathByTitle(film.Title));

                if (source is not null)
                {
                    var options = new MemoryCacheEntryOptions()
                        .SetSlidingExpiration(TimeSpan.FromMinutes(30))
                        .RegisterPostEvictionCallback((_, value, _, _) => (value as IDisposable)?.Dispose());

                    PosterCache.Set(cacheKey, source, options);
                }
            }

            if (source is not null)
            {
                DrawImageCover(g, source, target);
                return;
            }
        }

        // Dosya yoksa üretilen sahne illüstrasyonu kullanılır
        using Bitmap fallback = LoadFilmPoster(film, isBackdrop: false);
        DrawImageCover(g, fallback, target);
    }

    private static bool HasLocalPoster(FilmSummaryDto film)
    {
        string?[] relatives = { film.PosterPath, ResolvePosterPathByTitle(film.Title) };
        foreach (string? relative in relatives)
        {
            if (string.IsNullOrWhiteSpace(relative))
            {
                continue;
            }

            if (File.Exists(relative)
                || File.Exists(Path.Combine(AppContext.BaseDirectory, relative))
                || File.Exists(Path.Combine(Environment.CurrentDirectory, relative)))
            {
                return true;
            }
        }

        return false;
    }

    private static string? ResolvePosterPathByTitle(string title)
    {
        string key = title.ToLowerInvariant();
        string? file = key switch
        {
            var s when s.Contains("dune") => "dune-part-two.jpg",
            var s when s.Contains("dark knight") => "the-dark-knight.jpg",
            var s when s.Contains("inception") => "inception.jpg",
            var s when s.Contains("interstellar") => "interstellar.jpg",
            var s when s.Contains("oppenheimer") => "oppenheimer.jpg",
            var s when s.Contains("avatar") => "avatar-way-of-water.jpg",
            var s when s.Contains("ters yüz") || s.Contains("inside out") => "inside-out-2.jpg",
            var s when s.Contains("batman") => "the-batman.jpg",
            var s when s.Contains("ayla") => "ayla.jpg",
            var s when s.Contains("g.o.r.a") || s.Contains("gora") => "gora.jpg",
            var s when s.Contains("kış uykusu") || s.Contains("kis uykusu") => "kis-uykusu.jpg",
            var s when s.Contains("örümcek") || s.Contains("spider") => "spider-man-across-spider-verse.jpg",
            var s when s.Contains("la la land") => "la-la-land.jpg",
            var s when s.Contains("10 günde") || s.Contains("how to lose") => "how-to-lose-a-guy.jpg",
            _ => null
        };

        return file is null ? null : Path.Combine("Assets", "Posters", file);
    }

    private static Image? TryLoadPosterImage(string? posterPath)
    {
        if (string.IsNullOrWhiteSpace(posterPath))
        {
            return null;
        }

        string[] candidates =
        {
            posterPath,
            Path.Combine(AppContext.BaseDirectory, posterPath),
            Path.Combine(Environment.CurrentDirectory, posterPath)
        };

        foreach (string path in candidates)
        {
            if (File.Exists(path))
            {
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                    // Akış kapanmadan önce belleğe tam kopyalanır (GDI+ tembel okuma hatasını önler)
                    using Image decoded = Image.FromStream(stream);
                    return new Bitmap(decoded);
                }
                catch
                {
                    return null;
                }
            }
        }

        return null;
    }

    private static void DrawImageCover(Graphics g, Image image, Rectangle target)
    {
        float targetRatio = (float)target.Width / target.Height;
        float imageRatio = (float)image.Width / image.Height;

        // Dikey afişlerde yüzlerin/ana görselin bulunduğu üst-orta bölgeyi koru; yatay görselde tam ortala
        float focalY = image.Height > image.Width ? 0.28f : 0.5f;

        Rectangle srcRect;
        if (imageRatio > targetRatio)
        {
            int newWidth = (int)(image.Height * targetRatio);
            int offsetX = (image.Width - newWidth) / 2;
            srcRect = new Rectangle(offsetX, 0, newWidth, image.Height);
        }
        else
        {
            int newHeight = (int)(image.Width / targetRatio);
            int offsetY = (int)((image.Height - newHeight) * focalY);
            srcRect = new Rectangle(0, offsetY, image.Width, newHeight);
        }

        // Boşluksız (crop-to-fill), ezilmeden ve kenar hale oluşturmadan yüksek kaliteli çizim
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        using var attributes = new System.Drawing.Imaging.ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(
            image,
            target,
            srcRect.X,
            srcRect.Y,
            srcRect.Width,
            srcRect.Height,
            GraphicsUnit.Pixel,
            attributes);
    }

    private static void DrawCinematicPlaceholderBackdrop(
        Graphics g,
        FilmSummaryDto film,
        int width,
        int height,
        bool isSpotlight)
    {
        (Color topLeft, Color bottomRight, Color glowColor) = GetGenrePalette(film.Title, film.Genres);

        using (var bgBrush = new LinearGradientBrush(
            new Rectangle(0, 0, width, height),
            topLeft,
            bottomRight,
            LinearGradientMode.ForwardDiagonal))
        {
            g.FillRectangle(bgBrush, 0, 0, width, height);
        }

        using (var glowPath = new GraphicsPath())
        {
            int glowSize = Math.Max(width, height);
            glowPath.AddEllipse(width / 2 - glowSize / 2, -glowSize / 3, glowSize, glowSize);
            using var glowBrush = new PathGradientBrush(glowPath)
            {
                CenterColor = Color.FromArgb(isSpotlight ? 115 : 90, glowColor),
                SurroundColors = new[] { Color.FromArgb(0, glowColor) }
            };
            g.FillPath(glowBrush, glowPath);
        }

        using (var accentPen = new Pen(Color.FromArgb(24, 255, 255, 255), 1.5f))
        {
            g.DrawLine(accentPen, -20, height * 0.72f, width * 0.65f, -10);
            g.DrawLine(accentPen, width * 0.35f, height + 10, width + 20, height * 0.25f);
        }

        if (!isSpotlight)
        {
            float titlePx = Math.Clamp(width * 0.068f, 16f, 24f);
            float subPx = Math.Clamp(width * 0.036f, 10f, 14f);

            using var titleFont = CreatePixelFont(titlePx, FontStyle.Bold);
            using var subFont = CreatePixelFont(subPx, FontStyle.Bold);
            using var textBrush = new SolidBrush(Color.FromArgb(238, 255, 255, 255));
            using var goldBrush = new SolidBrush(Color.FromArgb(225, GoldPrimary));
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter
            };

            g.DrawString(
                film.Title.ToUpperInvariant(),
                titleFont,
                textBrush,
                new RectangleF(18, height * 0.24f, width - 36, height * 0.34f),
                format);

            string tagLine = !string.IsNullOrWhiteSpace(film.Subtitle)
                ? film.Subtitle.ToUpperInvariant()
                : film.ReleaseYear.ToString();

            g.DrawString(
                tagLine,
                subFont,
                goldBrush,
                new RectangleF(18, height * 0.56f, width - 36, subPx + 8),
                format);
        }
    }

    private static void DrawSpotlightTypography(Graphics g, FilmSummaryDto film, int width, int height)
    {
        float titlePx = width >= 300 ? 22f : 16f;
        float subPx = width >= 300 ? 12.5f : 10.5f;

        using var titleFont = CreatePixelFont(titlePx, FontStyle.Bold);
        using var subFont = CreatePixelFont(subPx, FontStyle.Bold);
        using var whiteBrush = new SolidBrush(Color.White);
        using var goldBrush = new SolidBrush(GoldPrimary);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter
        };

        float titleTop = height * 0.56f;
        g.DrawString(
            film.Title.ToUpperInvariant(),
            titleFont,
            whiteBrush,
            new RectangleF(16, titleTop, width - 32, titlePx * 2.2f),
            format);

        if (!string.IsNullOrWhiteSpace(film.Subtitle))
        {
            g.DrawString(
                film.Subtitle.ToUpperInvariant(),
                subFont,
                goldBrush,
                new RectangleF(16, titleTop + (titlePx * 2.1f), width - 32, subPx + 8),
                format);
        }
    }

    private static void DrawImdbBadge(Graphics g, decimal imdbRating, int width, float uiScale = 1f)
    {
        string ratingText = $"{imdbRating:0.0}";
        using var font = CreatePixelFont(13f * uiScale, FontStyle.Bold);
        SizeF measured = g.MeasureString($"★ {ratingText}", font);
        int badgeWidth = (int)Math.Ceiling(measured.Width) + (int)(18 * uiScale);
        int badgeHeight = (int)(28 * uiScale);
        int margin = (int)(12 * uiScale);
        var rect = new Rectangle(width - badgeWidth - margin, margin, badgeWidth, badgeHeight);

        using GraphicsPath path = CreateRoundedRectanglePath(rect, (int)(11 * uiScale));
        using var bgBrush = new SolidBrush(Color.FromArgb(215, 11, 15, 26));
        using var borderPen = new Pen(Color.FromArgb(150, GoldPrimary), 1.2f);
        using var goldBrush = new SolidBrush(GoldPrimary);
        using var whiteBrush = new SolidBrush(Color.White);

        g.FillPath(bgBrush, path);
        g.DrawPath(borderPen, path);

        float textY = rect.Y + ((rect.Height - font.Height) / 2f) - 0.5f;
        g.DrawString("★", font, goldBrush, rect.X + (8 * uiScale), textY);
        g.DrawString(ratingText, font, whiteBrush, rect.X + (25 * uiScale), textY);
    }

    private static void DrawHallBadge(Graphics g, string hallName, int width, int height, float uiScale = 1f)
    {
        using var font = CreatePixelFont(11.5f * uiScale, FontStyle.Bold);
        SizeF measured = g.MeasureString(hallName, font);
        int maxBadgeWidth = Math.Max(120, width - (int)(24 * uiScale));
        int badgeWidth = Math.Min((int)Math.Ceiling(measured.Width) + (int)(18 * uiScale), maxBadgeWidth);
        int badgeHeight = (int)(26 * uiScale);
        int edge = (int)(12 * uiScale);
        var rect = new Rectangle(edge, height - badgeHeight - edge, badgeWidth, badgeHeight);

        using GraphicsPath path = CreateRoundedRectanglePath(rect, (int)(9 * uiScale));
        using var bgBrush = new SolidBrush(Color.FromArgb(220, 11, 15, 26));
        using var borderPen = new Pen(Color.FromArgb(120, 148, 163, 184), 1f);
        using var textBrush = new SolidBrush(Color.FromArgb(235, 241, 245, 249));
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };

        g.FillPath(bgBrush, path);
        g.DrawPath(borderPen, path);
        g.DrawString(
            hallName,
            font,
            textBrush,
            new RectangleF(rect.X + (9 * uiScale), rect.Y, rect.Width - (16 * uiScale), rect.Height),
            format);
    }

    private static (Color TopLeft, Color BottomRight, Color Glow) GetGenrePalette(string title, string genres)
    {
        string key = $"{title} {genres}".ToLowerInvariant();

        if (key.Contains("dune") || key.Contains("oppenheimer"))
        {
            return (Color.FromArgb(72, 34, 14), Color.FromArgb(15, 19, 32), Color.FromArgb(245, 130, 32));
        }

        if (key.Contains("interstellar") || key.Contains("inception"))
        {
            return (Color.FromArgb(20, 42, 74), Color.FromArgb(11, 15, 28), Color.FromArgb(96, 165, 250));
        }

        if (key.Contains("avatar"))
        {
            return (Color.FromArgb(12, 54, 72), Color.FromArgb(11, 19, 36), Color.FromArgb(34, 211, 238));
        }

        if (key.Contains("batman") || key.Contains("dark knight"))
        {
            return (Color.FromArgb(48, 18, 28), Color.FromArgb(12, 16, 28), Color.FromArgb(239, 68, 68));
        }

        if (key.Contains("romantik") || key.Contains("komedi") || key.Contains("la la"))
        {
            return (Color.FromArgb(58, 34, 78), Color.FromArgb(16, 20, 38), Color.FromArgb(245, 183, 0));
        }

        if (key.Contains("animasyon") || key.Contains("ters yüz"))
        {
            return (Color.FromArgb(30, 48, 92), Color.FromArgb(18, 18, 42), Color.FromArgb(251, 146, 60));
        }

        return (Color.FromArgb(24, 34, 62), Color.FromArgb(11, 15, 26), GoldPrimary);
    }
}
