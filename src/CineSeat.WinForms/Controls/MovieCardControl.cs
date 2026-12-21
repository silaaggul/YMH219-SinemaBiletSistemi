using System.Drawing;
using System.Drawing.Drawing2D;
using CineSeat.Application.DTOs;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public sealed class MovieCardControl : XtraUserControl
{
    public const int DefaultCardWidth = 300;
    public const int DefaultCardHeight = 450;
    private const int PosterHeight = 250;

    private readonly FilmSummaryDto _film;
    private readonly PanelControl _cardContainer;
    private readonly PictureEdit _posterEdit;
    private readonly TablePanel _infoLayout;
    private readonly TablePanel _bottomRow;
    private readonly SimpleButton _buyTicketButton;
    private Bitmap? _posterBitmap;
    private bool _isHovered;

    public event EventHandler<FilmSummaryDto>? TicketRequested;

    public MovieCardControl(FilmSummaryDto film)
    {
        _film = film ?? throw new ArgumentNullException(nameof(film));

        Size = new Size(DefaultCardWidth, DefaultCardHeight);
        MinimumSize = new Size(242, 410);
        Margin = new Padding(0, 0, 10, 10);
        BackColor = CineSeatTheme.BackgroundPrimary;
        Cursor = Cursors.Hand;

        _cardContainer = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(1)
        };
        _cardContainer.Appearance.BackColor = CineSeatTheme.SurfaceCard;
        _cardContainer.Appearance.Options.UseBackColor = true;
        _cardContainer.Paint += OnCardContainerPaint;
        CineSeatTheme.AttachRoundedRegion(_cardContainer, 12);

        _posterEdit = new PictureEdit
        {
            Dock = DockStyle.Top,
            Height = PosterHeight,
            BorderStyle = BorderStyles.NoBorder,
            Cursor = Cursors.Hand
        };
        _posterEdit.Properties.SizeMode = PictureSizeMode.Stretch;
        _posterEdit.Properties.ReadOnly = true;
        _posterEdit.Properties.ShowMenu = false;
        _posterEdit.Properties.AllowFocused = false;
        _posterEdit.Properties.Appearance.BackColor = CineSeatTheme.SurfaceCard;
        _posterEdit.Properties.Appearance.Options.UseBackColor = true;

        // Afiş, kutunun gerçek (DPI ölçekli) piksel boyutunda crop-to-fill ile çizilir; ezilme olmaz
        _posterEdit.SizeChanged += (_, _) => RenderPoster();
        RenderPoster();

        _infoLayout = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = CineSeatTheme.SurfaceCard,
            Padding = new Padding(12, 10, 12, 10)
        };
        _infoLayout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        _infoLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));  // 0: Meta
        _infoLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));  // 1: Title
        _infoLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));  // 2: Subtitle
        _infoLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 1f));  // 3: Esnek boşluk
        _infoLayout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));  // 4: Tür + Bilet Al

        var metaLabel = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Margin = new Padding(0, 0, 0, 3),
            Text = $"{_film.ReleaseYear}  •  {_film.FormattedDuration}"
        };
        metaLabel.Appearance.Font = CineSeatTheme.CreateFont(8.2f);
        metaLabel.Appearance.ForeColor = CineSeatTheme.TextSecondary;
        metaLabel.Appearance.Options.UseFont = true;
        metaLabel.Appearance.Options.UseForeColor = true;

        var titleLabel = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Margin = new Padding(0, 0, 0, 2),
            Text = _film.Title
        };
        titleLabel.Appearance.Font = CineSeatTheme.CreateFont(10.2f, FontStyle.Bold);
        titleLabel.Appearance.ForeColor = CineSeatTheme.TextPrimary;
        titleLabel.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        titleLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        titleLabel.Appearance.Options.UseFont = true;
        titleLabel.Appearance.Options.UseForeColor = true;
        titleLabel.Appearance.Options.UseTextOptions = true;

        _infoLayout.Controls.Add(metaLabel);
        _infoLayout.SetCell(metaLabel, 0, 0);

        _infoLayout.Controls.Add(titleLabel);
        _infoLayout.SetCell(titleLabel, 1, 0);

        if (!string.IsNullOrWhiteSpace(_film.Subtitle))
        {
            var subtitleLabel = new LabelControl
            {
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.Vertical,
                Margin = new Padding(0, 0, 0, 2),
                Text = _film.Subtitle
            };
            subtitleLabel.Appearance.Font = CineSeatTheme.CreateFont(8.5f, FontStyle.Regular);
            subtitleLabel.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
            subtitleLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
            subtitleLabel.Appearance.Options.UseFont = true;
            subtitleLabel.Appearance.Options.UseForeColor = true;
            subtitleLabel.Appearance.Options.UseTextOptions = true;

            _infoLayout.Controls.Add(subtitleLabel);
            _infoLayout.SetCell(subtitleLabel, 2, 0);
        }

        _bottomRow = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = CineSeatTheme.SurfaceCard,
            Margin = new Padding(0, 6, 0, 0)
        };
        _bottomRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        _bottomRow.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        _bottomRow.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));

        var genreLabel = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 24,
            Margin = new Padding(0, 0, 6, 0),
            Text = _film.Genres
        };
        genreLabel.Appearance.Font = CineSeatTheme.CreateFont(8.2f);
        genreLabel.Appearance.ForeColor = CineSeatTheme.TextMuted;
        genreLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        genreLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        genreLabel.Appearance.Options.UseFont = true;
        genreLabel.Appearance.Options.UseForeColor = true;
        genreLabel.Appearance.Options.UseTextOptions = true;

        _buyTicketButton = new SimpleButton
        {
            Text = "Bilet Al ›",
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0)
        };
        CineSeatTheme.StyleGoldLinkButton(_buyTicketButton, 8.8f);
        _buyTicketButton.Click += (_, _) => RaiseTicketRequested();

        _bottomRow.Controls.Add(genreLabel);
        _bottomRow.SetCell(genreLabel, 0, 0);
        _bottomRow.Controls.Add(_buyTicketButton);
        _bottomRow.SetCell(_buyTicketButton, 0, 1);

        _infoLayout.Controls.Add(_bottomRow);
        _infoLayout.SetCell(_bottomRow, 4, 0);

        _cardContainer.Controls.Add(_infoLayout);
        _cardContainer.Controls.Add(_posterEdit);
        Controls.Add(_cardContainer);

        WireHoverAndClick(this);
    }

    private void RenderPoster()
    {
        Size size = _posterEdit.ClientSize;
        if (size.Width <= 0 || size.Height <= 0 || _posterBitmap?.Size == size)
        {
            return;
        }

        Bitmap newBitmap = CineSeatTheme.CreateFilmVisual(
            _film,
            size,
            showBadges: true,
            isSpotlight: false,
            uiScale: DeviceDpi / 96f);

        _posterEdit.Image = newBitmap;
        _posterBitmap?.Dispose();
        _posterBitmap = newBitmap;
    }

    private void WireHoverAndClick(Control root)
    {
        void SetHover(bool hovered)
        {
            if (_isHovered == hovered)
            {
                return;
            }

            _isHovered = hovered;
            Color targetColor = hovered ? CineSeatTheme.SurfaceCardHover : CineSeatTheme.SurfaceCard;
            _cardContainer.Appearance.BackColor = targetColor;
            _infoLayout.BackColor = targetColor;
            _bottomRow.BackColor = targetColor;
            _buyTicketButton.Appearance.BackColor = targetColor;
            _cardContainer.Invalidate();
        }

        void AttachRecursive(Control control)
        {
            control.MouseEnter += (_, _) => SetHover(true);
            control.MouseLeave += (_, _) =>
            {
                if (!ClientRectangle.Contains(PointToClient(Cursor.Position)))
                {
                    SetHover(false);
                }
            };

            if (control != _buyTicketButton)
            {
                control.Click += (_, _) => RaiseTicketRequested();
            }

            foreach (Control child in control.Controls)
            {
                AttachRecursive(child);
            }
        }

        AttachRecursive(root);
    }

    private void OnCardContainerPaint(object? sender, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, _cardContainer.Width - 1, _cardContainer.Height - 1);
        using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 12);
        using var pen = new Pen(
            _isHovered ? CineSeatTheme.GoldBorder : CineSeatTheme.BorderSubtle,
            _isHovered ? 1.4f : 1f);
        e.Graphics.DrawPath(pen, path);
    }

    private void RaiseTicketRequested()
    {
        TicketRequested?.Invoke(this, _film);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _posterEdit.Image = null;
            _posterBitmap?.Dispose();
            _posterBitmap = null;
        }

        base.Dispose(disposing);
    }
}
