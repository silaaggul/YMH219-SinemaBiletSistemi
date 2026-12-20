using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using CineSeat.Application.DTOs;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public sealed class FilmDetailViewControl : XtraUserControl
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Color DescriptionColor = Color.FromArgb(203, 213, 225);

    private readonly FilmDetailDto _film;
    private readonly ScrollablePage _page = new();
    private Bitmap? _posterBitmap;
    private PanelControl? _sessionsSection;

    public event EventHandler? BackRequested;

    public event EventHandler<ScreeningSummaryDto>? ScreeningSelected;

    public FilmDetailViewControl(FilmDetailDto film)
    {
        _film = film ?? throw new ArgumentNullException(nameof(film));

        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;

        _page.AddRow(BuildHero());
        _sessionsSection = BuildSessionsSection();
        _page.AddRow(_sessionsSection);

        Controls.Add(_page);
    }

    private PanelControl BuildHero()
    {
        var hero = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(40, 28, 40, 30)
        };
        hero.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        hero.Appearance.Options.UseBackColor = true;

        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        table.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1.15f));
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 0.85f));

        TablePanel info = BuildInfoStack();
        info.Margin = new Padding(0, 0, 32, 0);

        PanelControl poster = BuildPoster();

        table.Controls.Add(info);
        table.SetCell(info, 0, 0);
        table.Controls.Add(poster);
        table.SetCell(poster, 0, 1);

        hero.Controls.Add(table);
        return hero;
    }

    private PanelControl BuildPoster()
    {
        var summary = new FilmSummaryDto(
            _film.Id,
            _film.Title,
            _film.Subtitle,
            _film.Genres,
            _film.ReleaseYear,
            _film.DurationMinutes,
            _film.FormattedDuration,
            _film.ImdbRating,
            _film.PosterPath,
            _film.IsFeatured,
            _film.PrimaryHallName);

        _posterBitmap = CineSeatTheme.CreateFilmVisual(summary, new Size(640, 420), showBadges: false, isSpotlight: false);

        var frame = new PanelControl
        {
            Dock = DockStyle.Fill,
            MinimumSize = new Size(200, 380),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(1)
        };
        frame.Appearance.BackColor = CineSeatTheme.BorderSubtle;
        frame.Appearance.Options.UseBackColor = true;
        CineSeatTheme.AttachRoundedRegion(frame, 14);

        var picture = new PictureEdit
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Image = _posterBitmap
        };
        picture.Properties.SizeMode = PictureSizeMode.Stretch;
        picture.Properties.ReadOnly = true;
        picture.Properties.ShowMenu = false;
        picture.Properties.AllowFocused = false;
        frame.Controls.Add(picture);
        return frame;
    }

    private TablePanel BuildInfoStack()
    {
        var stack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        stack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        // 1) Geri butonu + yıl • süre • salon
        var navRow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = CineSeatTheme.BackgroundPrimary,
            Anchor = AnchorStyles.Left
        };
        var backButton = new SimpleButton { Text = "←  Filmlere Dön", Margin = new Padding(0, 0, 14, 0) };
        CineSeatTheme.StyleSecondaryOutlineButton(backButton, 9f, 16, 16, 34);
        backButton.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);

        string hall = string.IsNullOrWhiteSpace(_film.PrimaryHallName) ? string.Empty : $"  •  {_film.PrimaryHallName}";
        LabelControl metaLabel = CineSeatTheme.CreateLabel(
            $"{_film.ReleaseYear}  •  {_film.FormattedDuration}{hall}",
            9f,
            CineSeatTheme.TextSecondary);
        metaLabel.Margin = new Padding(0, 9, 0, 0);

        navRow.Controls.Add(backButton);
        navRow.Controls.Add(metaLabel);
        stack.AddAutoRow(navRow);

        // 2) Başlık
        LabelControl title = CineSeatTheme.CreateLabel(_film.Title, 26f, CineSeatTheme.TextPrimary, FontStyle.Bold, wrap: true);
        title.Dock = DockStyle.Fill;
        stack.AddAutoRow(title, new Padding(0, 18, 0, 0));

        // 3) Alt başlık
        if (!string.IsNullOrWhiteSpace(_film.Subtitle))
        {
            LabelControl subtitle = CineSeatTheme.CreateLabel(
                _film.Subtitle,
                11.5f,
                CineSeatTheme.TextSecondary,
                FontStyle.Italic,
                wrap: true);
            subtitle.Dock = DockStyle.Fill;
            stack.AddAutoRow(subtitle, new Padding(0, 2, 0, 0));
        }

        // 4) Tür etiketleri
        var chips = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = CineSeatTheme.BackgroundPrimary,
            Anchor = AnchorStyles.Left
        };
        foreach (string genre in _film.Genres.Split(new[] { '/', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            chips.Controls.Add(CineSeatTheme.CreateChip(
                genre,
                genre,
                CineSeatTheme.TextPrimary,
                CineSeatTheme.BorderSubtle,
                CineSeatTheme.SurfaceCard,
                8.5f,
                FontStyle.Regular));
        }

        stack.AddAutoRow(chips, new Padding(0, 14, 0, 0));

        // 5) Özet
        LabelControl description = CineSeatTheme.CreateLabel(_film.Description, 10.5f, DescriptionColor, wrap: true);
        description.Dock = DockStyle.Fill;
        stack.AddAutoRow(description, new Padding(0, 16, 0, 0));

        // 6) Yönetmen / Oyuncular
        LabelControl director = CineSeatTheme.CreateLabel(
            $"<color=#94A3B8>Yönetmen:</color>  <b><color=#FFFFFF>{_film.Director}</color></b>",
            9.5f,
            CineSeatTheme.TextPrimary,
            wrap: true,
            html: true);
        director.Dock = DockStyle.Fill;
        stack.AddAutoRow(director, new Padding(0, 18, 0, 0));

        if (!string.IsNullOrWhiteSpace(_film.Cast))
        {
            LabelControl cast = CineSeatTheme.CreateLabel(
                $"<color=#94A3B8>Oyuncular:</color>  <color=#CBD5E1>{_film.Cast}</color>",
                9.5f,
                CineSeatTheme.TextPrimary,
                wrap: true,
                html: true);
            cast.Dock = DockStyle.Fill;
            stack.AddAutoRow(cast, new Padding(0, 4, 0, 0));
        }

        // 7) IMDb + fiyat bilgileri
        stack.AddAutoRow(BuildRatingRow(), new Padding(0, 18, 0, 0));

        // 8) Aksiyon butonları
        stack.AddAutoRow(BuildActionRow(), new Padding(0, 20, 0, 0));

        return stack;
    }

    private FlowLayoutPanel BuildRatingRow()
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = CineSeatTheme.BackgroundPrimary,
            Anchor = AnchorStyles.Left
        };

        LabelControl star = CineSeatTheme.CreateLabel("★", 20f, CineSeatTheme.GoldPrimary, FontStyle.Bold);
        star.Margin = new Padding(0, 4, 6, 0);
        LabelControl rating = CineSeatTheme.CreateLabel(
            _film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture),
            24f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold);
        rating.Margin = new Padding(0, 0, 10, 0);
        LabelControl caption = CineSeatTheme.CreateLabel(
            $"IMDb Puanı\nx{_film.HallPriceMultiplier.ToString("0.00", CultureInfo.InvariantCulture)} Salon",
            8.5f,
            CineSeatTheme.TextSecondary);
        caption.Margin = new Padding(0, 4, 18, 0);

        row.Controls.Add(star);
        row.Controls.Add(rating);
        row.Controls.Add(caption);

        if (_film.StandardPrice > 0m)
        {
            string standard = CineSeatTheme.FormatPrice(_film.StandardPrice);
            string vip = CineSeatTheme.FormatPrice(_film.VipPrice);

            PanelControl standardChip = CineSeatTheme.CreateChip(
                $"<color=#94A3B8>Standart:</color> <b><color=#FFFFFF>{standard}</color></b>",
                $"Standart: {standard}",
                CineSeatTheme.TextPrimary,
                CineSeatTheme.BorderSubtle,
                CineSeatTheme.SurfaceCard,
                9f);
            standardChip.Margin = new Padding(0, 8, 8, 0);

            PanelControl vipChip = CineSeatTheme.CreateChip(
                $"<color=#F5B700>VIP:</color> <b><color=#F5B700>{vip}</color></b>",
                $"VIP: {vip}",
                CineSeatTheme.GoldPrimary,
                CineSeatTheme.GoldBorder,
                CineSeatTheme.GoldSoftFill,
                9f);
            vipChip.Margin = new Padding(0, 8, 0, 0);

            row.Controls.Add(standardChip);
            row.Controls.Add(vipChip);
        }

        return row;
    }

    private FlowLayoutPanel BuildActionRow()
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            BackColor = CineSeatTheme.BackgroundPrimary,
            Anchor = AnchorStyles.Left
        };

        var buyButton = new SimpleButton { Text = "BİLETİNİ AL", Margin = new Padding(0, 0, 14, 0) };
        CineSeatTheme.StylePrimaryGoldButton(buyButton, 10.5f, 14, 32, 46);
        buyButton.Click += (_, _) => ScrollToSessions();

        var trailerButton = new SimpleButton { Text = "▶  FRAGMAN", Margin = new Padding(0) };
        CineSeatTheme.StyleSecondaryOutlineButton(trailerButton, 10f, 14, 28, 46);
        trailerButton.Click += (_, _) => OpenTrailer();

        row.Controls.Add(buyButton);
        row.Controls.Add(trailerButton);
        return row;
    }

    private PanelControl BuildSessionsSection()
    {
        var section = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(40, 30, 40, 40)
        };
        section.Appearance.BackColor = CineSeatTheme.HeaderBackground;
        section.Appearance.Options.UseBackColor = true;

        var table = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground
        };
        table.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        // Başlık satırı
        var header = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground
        };
        header.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        header.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        header.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        var titleStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground
        };
        titleStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        titleStack.AddAutoRow(CineSeatTheme.CreateLabel("Seans Saati Seçin", 15f, CineSeatTheme.TextPrimary, FontStyle.Bold));
        titleStack.AddAutoRow(
            CineSeatTheme.CreateLabel(
                "Koltuk haritasını görüntülemek için uygun seans saatine tıklayın.",
                9f,
                CineSeatTheme.TextSecondary),
            new Padding(0, 4, 0, 0));

        header.Controls.Add(titleStack);
        header.SetCell(titleStack, 0, 0);

        if (!string.IsNullOrWhiteSpace(_film.PrimaryHallName))
        {
            PanelControl hallChip = CineSeatTheme.CreateChip(
                _film.PrimaryHallName,
                _film.PrimaryHallName,
                Color.FromArgb(125, 211, 252),
                Color.FromArgb(37, 99, 160),
                Color.FromArgb(14, 32, 58),
                8.5f);
            hallChip.Anchor = AnchorStyles.Right;
            hallChip.Margin = new Padding(16, 0, 0, 0);
            header.Controls.Add(hallChip);
            header.SetCell(hallChip, 0, 1);
        }

        table.AddAutoRow(header);

        // Seans kartları
        if (_film.Screenings.Count == 0)
        {
            LabelControl empty = CineSeatTheme.CreateLabel(
                "Bu film için şu anda aktif seans bulunmuyor.",
                10f,
                CineSeatTheme.TextSecondary);
            table.AddAutoRow(empty, new Padding(0, 24, 0, 0));
        }
        else
        {
            var cards = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                BackColor = CineSeatTheme.HeaderBackground,
                Anchor = AnchorStyles.Left
            };

            foreach (ScreeningSummaryDto screening in _film.Screenings)
            {
                cards.Controls.Add(CreateSessionCard(screening));
            }

            table.AddAutoRow(cards, new Padding(0, 22, 0, 0));
        }

        section.Controls.Add(table);
        return section;
    }

    private PanelControl CreateSessionCard(ScreeningSummaryDto screening)
    {
        bool soldOut = screening.AvailableSeats <= 0;
        bool hovered = false;

        var card = new PanelControl
        {
            Size = new Size(184, 88),
            Margin = new Padding(0, 0, 14, 14),
            BorderStyle = BorderStyles.NoBorder
        };
        card.Appearance.BackColor = CineSeatTheme.SurfaceCard;
        card.Appearance.Options.UseBackColor = true;

        LabelControl time = CineSeatTheme.CreateLabel(
            screening.StartTime.ToString("HH:mm", Tr),
            16f,
            soldOut ? CineSeatTheme.TextMuted : CineSeatTheme.TextPrimary,
            FontStyle.Bold);
        time.Location = new Point(16, 10);

        LabelControl availability = CineSeatTheme.CreateLabel(
            soldOut ? "Tükendi" : $"{screening.AvailableSeats} Boş Koltuk",
            8.5f,
            soldOut ? Color.FromArgb(248, 113, 113) : CineSeatTheme.TextSecondary);
        availability.Location = new Point(16, 46);

        LabelControl date = CineSeatTheme.CreateLabel(
            screening.StartTime.ToString("dd MMMM", Tr),
            8.5f,
            CineSeatTheme.GoldPrimary);
        date.Location = new Point(16, 64);

        card.Controls.Add(time);
        card.Controls.Add(availability);
        card.Controls.Add(date);

        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 12);
            using var pen = new Pen(hovered ? CineSeatTheme.GoldBorder : CineSeatTheme.BorderSubtle, hovered ? 1.5f : 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 12);

        if (!soldOut)
        {
            ControlInteraction.Wire(
                card,
                () => ScreeningSelected?.Invoke(this, screening),
                isHovered =>
                {
                    hovered = isHovered;
                    card.Appearance.BackColor = isHovered ? CineSeatTheme.SurfaceCardHover : CineSeatTheme.SurfaceCard;
                    card.Invalidate();
                });
        }

        return card;
    }

    private void ScrollToSessions()
    {
        if (_sessionsSection is not null)
        {
            _page.ScrollControlIntoView(_sessionsSection);
        }
    }

    private void OpenTrailer()
    {
        string? url = _film.TrailerUrl;
        if (!string.IsNullOrWhiteSpace(url)
            && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
        {
            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                return;
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show(
                    FindForm(),
                    $"Fragman açılamadı:\n{ex.Message}",
                    "CineSeat – Fragman",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }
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
            _posterBitmap?.Dispose();
            _posterBitmap = null;
        }

        base.Dispose(disposing);
    }
}
