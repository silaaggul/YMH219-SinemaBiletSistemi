using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CineSeat.WinForms.Theme;

namespace CineSeat.WinForms.Controls;

/// <summary>
/// 3D perspektif hissi veren dönen poster karuseli için film veri modeli.
/// </summary>
public sealed class CarouselFilmItem : IDisposable
{
    private bool _disposed;

    public CarouselFilmItem(
        int filmId,
        string title,
        string subtitle,
        Image? posterImage,
        bool ownsPosterImage = true)
    {
        FilmId = filmId;
        Title = title ?? string.Empty;
        Subtitle = subtitle ?? string.Empty;
        PosterImage = posterImage;
        OwnsPosterImage = ownsPosterImage;
    }

    public int FilmId { get; }

    public string Title { get; }

    public string Subtitle { get; }

    public Image? PosterImage { get; private set; }

    public bool OwnsPosterImage { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (OwnsPosterImage)
        {
            PosterImage?.Dispose();
        }

        PosterImage = null;
    }
}

/// <summary>
/// Saf C# WinForms + GDI+ ile geliştirilmiş, kendi kendine dönen,
/// cos/sin açı-derinlik hesaplı ve Z-sıralamalı 3D perspektif poster karuseli.
/// </summary>
public sealed class RotatingCarouselControl : Control
{
    private const int TimerIntervalMs = 16;          // ~60 FPS akıcı animasyon
    private const double AutoRotateCardsPerSec = 0.17; // Sakin, oturaklı ve akıcı sinematik dönüş hızı
    private const double ManualEaseFactor = 0.18;    // Ok/kart tıklamasında yumuşak geçiş ivmesi

    private readonly List<CarouselFilmItem> _items = new();
    private readonly List<RenderedCardHitBox> _hitBoxes = new();
    private readonly System.Windows.Forms.Timer _animationTimer;
    private readonly Stopwatch _frameClock = new();

    private double _currentPosition;
    private double _targetPosition;
    private bool _isManualTransition;
    private int _lastReportedCenterIndex = -1;
    private bool _isMouseHovered;
    private int _hoveredItemIndex = -1;

    private Font _titleFont;
    private Font _subtitleFont;
    private Font _fallbackTitleFont;

    public event EventHandler<CarouselFilmItem>? CenterFilmChanged;

    public event EventHandler<CarouselFilmItem>? FilmClicked;

    public RotatingCarouselControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint,
            true);
        DoubleBuffered = true;
        BackColor = CineSeatTheme.BackgroundPrimary;
        TabStop = false;

        _titleFont = CineSeatTheme.CreateFont(11f, FontStyle.Bold);
        _subtitleFont = CineSeatTheme.CreateFont(8.4f, FontStyle.Regular);
        _fallbackTitleFont = CineSeatTheme.CreateFont(11f, FontStyle.Bold);

        _animationTimer = new System.Windows.Forms.Timer
        {
            Interval = TimerIntervalMs
        };
        _animationTimer.Tick += OnAnimationTick;
    }

    public CarouselFilmItem? CurrentCenterFilm
    {
        get
        {
            if (_items.Count == 0)
            {
                return null;
            }

            double activePos = _isManualTransition ? _targetPosition : _currentPosition;
            return _items[GetWrappedIndex((int)Math.Round(activePos))];
        }
    }

    public int CurrentIndex
    {
        get
        {
            if (_items.Count == 0)
            {
                return -1;
            }

            double activePos = _isManualTransition ? _targetPosition : _currentPosition;
            return GetWrappedIndex((int)Math.Round(activePos));
        }
    }

    public void SetItems(IEnumerable<CarouselFilmItem> items, int initialIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(items);

        DisposeItems();
        _items.AddRange(items);
        _hitBoxes.Clear();
        _isManualTransition = false;
        _hoveredItemIndex = -1;

        if (_items.Count == 0)
        {
            _currentPosition = 0;
            _targetPosition = 0;
            _lastReportedCenterIndex = -1;
            _frameClock.Reset();
            _animationTimer.Stop();
            Invalidate();
            return;
        }

        int clampedStart = GetWrappedIndex(initialIndex);
        _currentPosition = clampedStart;
        _targetPosition = clampedStart;
        _lastReportedCenterIndex = clampedStart;

        _frameClock.Restart();
        UpdateTimerState();
        CenterFilmChanged?.Invoke(this, _items[clampedStart]);
        Invalidate();
    }

    public void MoveNext()
    {
        if (_items.Count <= 1)
        {
            return;
        }

        double basePos = _isManualTransition ? _targetPosition : _currentPosition;
        _targetPosition = Math.Round(basePos) + 1.0;
        _isManualTransition = true;
        NotifyCenterFilmChanged();
        UpdateTimerState();
        Invalidate();
    }

    public void MovePrevious()
    {
        if (_items.Count <= 1)
        {
            return;
        }

        double basePos = _isManualTransition ? _targetPosition : _currentPosition;
        _targetPosition = Math.Round(basePos) - 1.0;
        _isManualTransition = true;
        NotifyCenterFilmChanged();
        UpdateTimerState();
        Invalidate();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            _frameClock.Restart();
        }

        UpdateTimerState();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _isMouseHovered = true;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _isMouseHovered = false;
        _frameClock.Restart();
        if (_hoveredItemIndex != -1)
        {
            _hoveredItemIndex = -1;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        RenderedCardHitBox? hit = HitTestCard(e.Location);
        int nextHover = hit?.ItemIndex ?? -1;

        if (nextHover != _hoveredItemIndex)
        {
            _hoveredItemIndex = nextHover;
            Cursor = hit is not null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || _items.Count == 0)
        {
            return;
        }

        if (HitTestCard(e.Location) is not RenderedCardHitBox hit)
        {
            return;
        }

        int centerIndex = CurrentIndex;
        if (hit.ItemIndex == centerIndex)
        {
            FilmClicked?.Invoke(this, _items[hit.ItemIndex]);
        }
        else
        {
            _targetPosition = Math.Round(_currentPosition) + hit.RelativeOffset;
            _isManualTransition = true;
            NotifyCenterFilmChanged();
            UpdateTimerState();
            Invalidate();
        }
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (IsDisposed || !Visible || _items.Count <= 1)
        {
            return;
        }

        double dtSeconds = _frameClock.IsRunning
            ? Math.Clamp(_frameClock.Elapsed.TotalSeconds, 0.004, 0.05)
            : TimerIntervalMs / 1000.0;
        _frameClock.Restart();

        bool needsRedraw = false;

        if (_isManualTransition)
        {
            double diff = _targetPosition - _currentPosition;
            if (Math.Abs(diff) > 0.004)
            {
                _currentPosition += diff * ManualEaseFactor;
                needsRedraw = true;
            }
            else
            {
                _currentPosition = _targetPosition;
                _isManualTransition = false;
                NormalizePositions();
                needsRedraw = true;
            }
        }
        else if (!_isMouseHovered)
        {
            // Sürekli, kesintisiz ve gözle görülür 3D dönme akışı
            _currentPosition += AutoRotateCardsPerSec * dtSeconds;
            _targetPosition = _currentPosition;
            NormalizePositions();
            NotifyCenterFilmChanged();
            needsRedraw = true;
        }

        if (needsRedraw)
        {
            Invalidate();
        }
    }

    private void NormalizePositions()
    {
        if (_items.Count <= 0)
        {
            return;
        }

        // Uzun süreli çalışmada kayan nokta taşmasını önlemek için pozisyonu [0, Count) aralığında tut
        if (Math.Abs(_currentPosition) > _items.Count * 100)
        {
            double shift = Math.Floor(_currentPosition / _items.Count) * _items.Count;
            _currentPosition -= shift;
            _targetPosition -= shift;
        }
    }

    private void NotifyCenterFilmChanged()
    {
        if (_items.Count == 0)
        {
            return;
        }

        int nextIndex = CurrentIndex;
        if (nextIndex != _lastReportedCenterIndex)
        {
            _lastReportedCenterIndex = nextIndex;
            CenterFilmChanged?.Invoke(this, _items[nextIndex]);
        }
    }

    private void UpdateTimerState()
    {
        if (IsDisposed)
        {
            return;
        }

        if (Visible && _items.Count > 1)
        {
            if (!_animationTimer.Enabled)
            {
                _animationTimer.Start();
            }
        }
        else if (_animationTimer.Enabled)
        {
            _animationTimer.Stop();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        _hitBoxes.Clear();

        if (_items.Count == 0 || ClientSize.Width < 60 || ClientSize.Height < 60)
        {
            DrawEmptyPlaceholder(g);
            return;
        }

        // Hafif sahne ışıltısı (orta kartın arkasında sinematik altın/lacivert aura)
        DrawStageGlow(g);

        int count = _items.Count;
        int visibleSideCount = Math.Min(3, Math.Max(0, (count - 1) / 2));
        int baseIndex = (int)Math.Floor(_currentPosition);
        double fractional = _currentPosition - baseIndex;

        // Dikey sığdırma: üst glow/padding (10px) ve alt sayfa noktaları bandı (24px) ile tam oturma
        const float topPad = 10f;
        const float bottomDotsBand = 24f;
        float maxCardH = Math.Max(80f, ClientSize.Height - topPad - bottomDotsBand);
        float baseCardH = Math.Min(maxCardH, 240f);

        // Geniş pencerelerde (Maximize) kartın aşırı büyümesini ve oranının bozulmasını önleyen tavan/taban sınırları
        float minCardW = Math.Max(190f, baseCardH * 1.38f);
        float maxCardW = Math.Min(baseCardH * 1.68f, 410f);
        float baseCardW = Math.Clamp(ClientSize.Width * 0.34f, minCardW, Math.Max(minCardW, maxCardW));

        // Yumuşak bindirmeli (overlap) ve her genişlikte simetrik kalan yatay yarıçap
        float minRadiusX = baseCardW * 0.96f;
        float maxRadiusX = Math.Min((ClientSize.Width - baseCardW) * 0.45f, baseCardW * 1.50f);
        float radiusX = Math.Clamp(baseCardW * 1.44f, minRadiusX, Math.Max(minRadiusX, maxRadiusX));

        float stageCenterX = ClientSize.Width / 2f;
        float stageCenterY = topPad + (baseCardH / 2f);

        var cards = new List<ProjectedCard>(visibleSideCount * 2 + 2);
        var usedIndices = new HashSet<int>();

        for (int slot = -visibleSideCount - 1; slot <= visibleSideCount + 1; slot++)
        {
            double rel = slot - fractional;
            if (Math.Abs(rel) > visibleSideCount + 0.95)
            {
                continue;
            }

            int itemIndex = GetWrappedIndex(baseIndex + slot);
            if (!usedIndices.Add(itemIndex))
            {
                continue;
            }

            double angle = rel * (Math.PI / 5.0);
            double cosVal = Math.Cos(angle);
            double sinVal = Math.Sin(angle);
            double depth = Math.Clamp((cosVal + 1.0) * 0.5, 0.0, 1.0);

            // Merkez kart belirgin önde, yan kartlar kademeli küçülen silindirik ölçek
            float scale = (float)(0.56 + (0.44 * Math.Pow(depth, 1.38)));
            float cardW = baseCardW * scale;
            float cardH = baseCardH * scale;

            float cx = stageCenterX + (float)(sinVal * radiusX);
            float cy = stageCenterY + (float)((1.0 - depth) * 8.0);

            var bounds = new RectangleF(cx - (cardW / 2f), cy - (cardH / 2f), cardW, cardH);
            bool isCenter = Math.Abs(rel) < 0.45;

            cards.Add(new ProjectedCard(
                itemIndex,
                (int)Math.Round(rel),
                depth,
                scale,
                bounds,
                isCenter));
        }

        // Z-sıralama: en arkadaki kartlar önce, ortadaki aktif kart en üstte çizilir
        cards.Sort((a, b) => a.Depth.CompareTo(b.Depth));

        foreach (ProjectedCard card in cards)
        {
            DrawCard(g, card);
            _hitBoxes.Add(new RenderedCardHitBox(card.ItemIndex, card.RelativeOffset, card.Bounds));
        }

        // Sağ ve sol kenarlara doğru her boyutta simetrik koyu degrade erime
        float stageHalfWidth = Math.Min(ClientSize.Width / 2f, radiusX + (baseCardW * 0.34f));
        DrawEdgeFade(g, stageCenterX, stageHalfWidth);

        DrawIndicatorDots(g);
    }

    private void DrawEdgeFade(Graphics g, float stageCenterX, float stageHalfWidth)
    {
        int fadeHeight = Math.Max(1, ClientSize.Height - 24);
        int stageLeft = Math.Max(0, (int)Math.Floor(stageCenterX - stageHalfWidth));
        int stageRight = Math.Min(ClientSize.Width, (int)Math.Ceiling(stageCenterX + stageHalfWidth));
        int fadeWidth = Math.Clamp((int)(stageHalfWidth * 0.24f), 42, 120);

        using var solidBg = new SolidBrush(BackColor);
        if (stageLeft > 0)
        {
            g.FillRectangle(solidBg, 0, 0, stageLeft, fadeHeight);
        }

        if (stageRight < ClientSize.Width)
        {
            g.FillRectangle(solidBg, stageRight, 0, ClientSize.Width - stageRight, fadeHeight);
        }

        var leftRect = new Rectangle(stageLeft, 0, fadeWidth, fadeHeight);
        using (var leftBrush = new LinearGradientBrush(
            leftRect,
            Color.FromArgb(255, BackColor),
            Color.FromArgb(0, BackColor),
            LinearGradientMode.Horizontal))
        {
            g.FillRectangle(leftBrush, leftRect);
        }

        var rightRect = new Rectangle(Math.Max(0, stageRight - fadeWidth), 0, fadeWidth, fadeHeight);
        using (var rightBrush = new LinearGradientBrush(
            rightRect,
            Color.FromArgb(0, BackColor),
            Color.FromArgb(255, BackColor),
            LinearGradientMode.Horizontal))
        {
            g.FillRectangle(rightBrush, rightRect);
        }
    }

    private void DrawStageGlow(Graphics g)
    {
        float glowW = Math.Min(ClientSize.Width * 0.58f, 520f);
        float glowH = Math.Min(ClientSize.Height * 0.92f, 260f);
        var glowRect = new RectangleF(
            (ClientSize.Width - glowW) / 2f,
            (ClientSize.Height - glowH) / 2f,
            glowW,
            glowH);

        using var path = new GraphicsPath();
        path.AddEllipse(glowRect);
        using var pgb = new PathGradientBrush(path)
        {
            CenterColor = Color.FromArgb(34, CineSeatTheme.GoldPrimary),
            SurroundColors = new[] { Color.FromArgb(0, CineSeatTheme.BackgroundPrimary) }
        };
        g.FillPath(pgb, path);
    }

    private void DrawCard(Graphics g, ProjectedCard card)
    {
        CarouselFilmItem item = _items[card.ItemIndex];
        Rectangle rect = Rectangle.Round(card.Bounds);
        if (rect.Width < 12 || rect.Height < 12)
        {
            return;
        }

        int cornerRadius = Math.Max(6, (int)(12 * card.Scale));

        // 1. Kart gölgesi
        var shadowRect = new Rectangle(rect.X + 2, rect.Y + 6, rect.Width, rect.Height);
        using (GraphicsPath shadowPath = CineSeatTheme.CreateRoundedRectanglePath(shadowRect, cornerRadius))
        using (var shadowBrush = new SolidBrush(Color.FromArgb(card.IsCenter ? 150 : 95, 2, 5, 12)))
        {
            g.FillPath(shadowBrush, shadowPath);
        }

        // 2. Aktif kart altın dış parıltısı
        if (card.IsCenter)
        {
            var outerGlow = Rectangle.Inflate(rect, 3, 3);
            using GraphicsPath glowPath = CineSeatTheme.CreateRoundedRectanglePath(outerGlow, cornerRadius + 2);
            using var glowPen = new Pen(Color.FromArgb(75, CineSeatTheme.GoldPrimary), 4f);
            g.DrawPath(glowPen, glowPath);
        }

        // 3. Kart içeriği (yuvarlatılmış kırpma ile)
        using GraphicsPath cardPath = CineSeatTheme.CreateRoundedRectanglePath(rect, cornerRadius);
        GraphicsState savedState = g.Save();
        g.SetClip(cardPath);

        DrawPosterOrFallback(g, item, rect);

        // Alt bilgi ve aksiyon şeridi için zengin koyu degrade
        int gradientHeight = Math.Max(54, (int)(rect.Height * (card.IsCenter ? 0.50f : 0.40f)));
        var gradientRect = new Rectangle(rect.X, rect.Bottom - gradientHeight, rect.Width, gradientHeight);
        using (var gradBrush = new LinearGradientBrush(
            gradientRect,
            Color.FromArgb(0, 8, 12, 22),
            Color.FromArgb(card.IsCenter ? 242 : 220, 8, 12, 22),
            LinearGradientMode.Vertical))
        {
            g.FillRectangle(gradBrush, gradientRect);
        }

        // Yan kartlar derinliğe göre hafif karartılır
        if (!card.IsCenter)
        {
            int dimAlpha = Math.Clamp((int)((1.0 - card.Depth) * 165) + 34, 30, 178);
            if (_hoveredItemIndex == card.ItemIndex)
            {
                dimAlpha = Math.Max(16, dimAlpha - 35);
            }

            using var dimBrush = new SolidBrush(Color.FromArgb(dimAlpha, 7, 10, 19));
            g.FillRectangle(dimBrush, rect);
        }

        // Yalnızca merkezdeki aktif kartta film adı ve kısa alt bilgi çizilir (yan kartlardan metin taşmaz)
        if (card.IsCenter)
        {
            int textPad = 14;
            int titleHeight = (int)Math.Ceiling(_titleFont.GetHeight(g)) + 2;
            int subHeight = !string.IsNullOrWhiteSpace(item.Subtitle)
                ? (int)Math.Ceiling(_subtitleFont.GetHeight(g)) + 2
                : 0;

            int textWidth = Math.Max(20, rect.Width - (textPad * 2));
            int textBottom = rect.Bottom - 12;
            var titleRect = new Rectangle(
                rect.X + textPad,
                textBottom - titleHeight - subHeight,
                textWidth,
                titleHeight);

            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };

            using var titleBrush = new SolidBrush(Color.White);
            g.DrawString(item.Title, _titleFont, titleBrush, titleRect, sf);

            if (subHeight > 0)
            {
                var subRect = new Rectangle(
                    rect.X + textPad,
                    titleRect.Bottom,
                    textWidth,
                    subHeight);
                using var subBrush = new SolidBrush(CineSeatTheme.GoldPrimary);
                g.DrawString(item.Subtitle, _subtitleFont, subBrush, subRect, sf);
            }
        }

        g.Restore(savedState);

        // 4. Kart çerçevesi (aktif kartta altın sarısı vurgu çerçevesi)
        Color borderColor = card.IsCenter
            ? CineSeatTheme.GoldPrimary
            : (_hoveredItemIndex == card.ItemIndex ? CineSeatTheme.GoldBorder : CineSeatTheme.BorderSubtle);
        float borderWidth = card.IsCenter ? 2.2f : 1.1f;

        using var borderPen = new Pen(borderColor, borderWidth);
        g.DrawPath(borderPen, cardPath);
    }

    private void DrawPosterOrFallback(Graphics g, CarouselFilmItem item, Rectangle dest)
    {
        if (item.PosterImage is not null)
        {
            try
            {
                DrawImageCover(g, item.PosterImage, dest);
                return;
            }
            catch
            {
                // Bozuk veya bellek hatası veren görselde güvenli fallback'e düş
            }
        }

        using var bgBrush = new LinearGradientBrush(
            dest,
            Color.FromArgb(24, 34, 58),
            Color.FromArgb(12, 17, 30),
            LinearGradientMode.ForwardDiagonal);
        g.FillRectangle(bgBrush, dest);

        using var accentBrush = new SolidBrush(Color.FromArgb(40, CineSeatTheme.GoldPrimary));
        g.FillEllipse(accentBrush, dest.X - dest.Width / 4, dest.Y - dest.Height / 4, dest.Width, dest.Height);

        using var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter
        };
        using var textBrush = new SolidBrush(CineSeatTheme.TextSecondary);
        g.DrawString(item.Title, _fallbackTitleFont, textBrush, Rectangle.Inflate(dest, -12, -12), sf);
    }

    private static void DrawImageCover(Graphics g, Image image, Rectangle dest)
    {
        int imgW = image.Width;
        int imgH = image.Height;
        if (imgW <= 0 || imgH <= 0 || dest.Width <= 0 || dest.Height <= 0)
        {
            return;
        }

        float destAspect = (float)dest.Width / dest.Height;
        float imgAspect = (float)imgW / imgH;

        // Dikey (portrait) afişlerde kafa/yüz bölgesini korumak için üst %15-%25 odaklı (focalY = 0.22f) akıllı kırpma;
        // yatay (landscape/backdrop) görsellerde doğal merkezleme (0.50f)
        bool isPortrait = imgH > imgW;
        float focalY = isPortrait ? 0.22f : 0.50f;

        Rectangle srcRect;
        if (imgAspect > destAspect)
        {
            int scaledW = Math.Max(1, (int)Math.Round(imgH * destAspect));
            int offsetX = Math.Clamp((imgW - scaledW) / 2, 0, Math.Max(0, imgW - scaledW));
            srcRect = new Rectangle(offsetX, 0, scaledW, imgH);
        }
        else
        {
            int scaledH = Math.Max(1, (int)Math.Round(imgW / destAspect));
            int maxOffsetY = Math.Max(0, imgH - scaledH);
            int offsetY = Math.Clamp((int)Math.Round(maxOffsetY * focalY), 0, maxOffsetY);
            srcRect = new Rectangle(0, offsetY, imgW, scaledH);
        }

        using var attributes = new System.Drawing.Imaging.ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY);
        g.DrawImage(
            image,
            dest,
            srcRect.X,
            srcRect.Y,
            srcRect.Width,
            srcRect.Height,
            GraphicsUnit.Pixel,
            attributes);
    }

    private void DrawIndicatorDots(Graphics g)
    {
        if (_items.Count <= 1)
        {
            return;
        }

        int dotCount = Math.Min(_items.Count, 12);
        int activeIndex = GetWrappedIndex((int)Math.Round(_targetPosition)) % dotCount;

        int spacing = 12;
        int activeWidth = 18;
        int dotSize = 6;
        int totalWidth = ((dotCount - 1) * spacing) + activeWidth;
        int startX = (int)Math.Round((ClientSize.Width - totalWidth) / 2f);
        int y = ClientSize.Height - 12;

        int cursorX = startX;
        for (int i = 0; i < dotCount; i++)
        {
            bool isActive = i == activeIndex;
            int w = isActive ? activeWidth : dotSize;
            var dotRect = new Rectangle(cursorX, y, w, dotSize);

            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(dotRect, dotSize / 2);
            using var brush = new SolidBrush(isActive ? CineSeatTheme.GoldPrimary : Color.FromArgb(52, 68, 102));
            g.FillPath(brush, path);

            cursorX += w + (spacing - dotSize);
        }
    }

    private void DrawEmptyPlaceholder(Graphics g)
    {
        using var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        using var brush = new SolidBrush(CineSeatTheme.TextSecondary);
        g.DrawString("Vizyondaki filmler yükleniyor...", _subtitleFont, brush, ClientRectangle, sf);
    }

    private RenderedCardHitBox? HitTestCard(Point point)
    {
        // Z-sıralamasının tersinden (en üstteki aktif karttan başlayarak) tıklama kontrolü
        for (int i = _hitBoxes.Count - 1; i >= 0; i--)
        {
            if (_hitBoxes[i].Bounds.Contains(point))
            {
                return _hitBoxes[i];
            }
        }

        return null;
    }

    private int GetWrappedIndex(int index)
    {
        int count = _items.Count;
        if (count == 0)
        {
            return 0;
        }

        return ((index % count) + count) % count;
    }

    private void DisposeItems()
    {
        foreach (CarouselFilmItem item in _items)
        {
            item.Dispose();
        }

        _items.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animationTimer.Stop();
            _animationTimer.Tick -= OnAnimationTick;
            _animationTimer.Dispose();

            DisposeItems();

            _titleFont.Dispose();
            _subtitleFont.Dispose();
            _fallbackTitleFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private readonly record struct ProjectedCard(
        int ItemIndex,
        int RelativeOffset,
        double Depth,
        float Scale,
        RectangleF Bounds,
        bool IsCenter);

    private readonly record struct RenderedCardHitBox(
        int ItemIndex,
        int RelativeOffset,
        RectangleF Bounds);
}
