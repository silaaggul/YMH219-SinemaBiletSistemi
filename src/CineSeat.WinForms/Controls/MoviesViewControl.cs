using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public sealed class MoviesViewControl : XtraUserControl
{
    private readonly ScopedServiceRunner _runner;
    private readonly LabelControl _titleLabel;
    private readonly TextEdit _searchEdit;
    private readonly XtraScrollableControl _scroll;
    private readonly FlowLayoutPanel _grid;
    private readonly LabelControl _emptyLabel;
    private readonly System.Windows.Forms.Timer _debounceTimer;
    private int _requestVersion;

    public event EventHandler<FilmSummaryDto>? FilmSelected;

    public MoviesViewControl(ScopedServiceRunner runner)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));

        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;

        // ---- Üst başlık alanı ----
        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(28, 22, 28, 10)
        };
        header.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        header.Appearance.Options.UseBackColor = true;

        var headerTable = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        headerTable.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        headerTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        headerTable.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        var titleStack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        titleStack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        _titleLabel = CineSeatTheme.CreateLabel(
            "Tüm Filmler",
            20f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            html: true);
        var descriptionLabel = CineSeatTheme.CreateLabel(
            "IMAX, Dolby Atmos ve Gold Class VIP salonlarımızda gösterimde olan tüm filmleri inceleyip koltuğunuzu hemen ayırtabilirsiniz.",
            9.5f,
            CineSeatTheme.TextSecondary,
            wrap: true);
        descriptionLabel.Dock = DockStyle.Fill;

        titleStack.AddAutoRow(_titleLabel, new Padding(0, 0, 0, 6));
        titleStack.AddAutoRow(descriptionLabel, new Padding(0, 0, 24, 0));

        _searchEdit = new TextEdit
        {
            Width = 260,
            MinimumSize = new Size(200, 0),
            Anchor = AnchorStyles.Right,
            Margin = new Padding(12, 4, 0, 0)
        };
        _searchEdit.Properties.NullValuePrompt = "Film adı, tür veya oyuncu ara...";
        _searchEdit.Properties.NullValuePromptShowForEmptyValue = true;
        _searchEdit.Properties.Appearance.Font = CineSeatTheme.CreateFont(10f);
        _searchEdit.Properties.Appearance.Options.UseFont = true;

        headerTable.Controls.Add(titleStack);
        headerTable.SetCell(titleStack, 0, 0);
        headerTable.Controls.Add(_searchEdit);
        headerTable.SetCell(_searchEdit, 0, 1);
        header.Controls.Add(headerTable);

        // ---- Kaydırılabilir kart ızgarası ----
        _scroll = new XtraScrollableControl
        {
            Dock = DockStyle.Fill,
            BackColor = CineSeatTheme.BackgroundPrimary,
            AutoScroll = true,
            AutoScrollMargin = new Size(28, 28)
        };

        _grid = new FlowLayoutPanel
        {
            Location = new Point(28, 12),
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = CineSeatTheme.BackgroundPrimary
        };

        _emptyLabel = CineSeatTheme.CreateLabel(
            "Aramanızla eşleşen film bulunamadı.",
            10.5f,
            CineSeatTheme.TextSecondary);
        _emptyLabel.Location = new Point(44, 28);
        _emptyLabel.Visible = false;

        _scroll.Controls.Add(_grid);
        _scroll.Controls.Add(_emptyLabel);
        _scroll.SizeChanged += (_, _) => FitGridWidth();

        Controls.Add(_scroll);
        Controls.Add(header);

        _debounceTimer = new System.Windows.Forms.Timer { Interval = 250 };
        _debounceTimer.Tick += OnDebounceTick;
        _searchEdit.EditValueChanged += (_, _) =>
        {
            _debounceTimer.Stop();
            _debounceTimer.Start();
        };
    }

    public async Task LoadAsync()
    {
        await ApplyFilterAsync();
    }

    private async void OnDebounceTick(object? sender, EventArgs e)
    {
        _debounceTimer.Stop();

        try
        {
            await ApplyFilterAsync();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                FindForm(),
                $"Filmler yüklenirken bir hata oluştu:\n{ex.Message}",
                "CineSeat – Veri Yükleme Hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private async Task ApplyFilterAsync()
    {
        int version = ++_requestVersion;
        string? term = string.IsNullOrWhiteSpace(_searchEdit.Text) ? null : _searchEdit.Text.Trim();

        IReadOnlyList<FilmSummaryDto> films =
            await _runner.RunAsync<IFilmService, IReadOnlyList<FilmSummaryDto>>(
                service => service.GetAllFilmsAsync(searchTerm: term));

        // Daha yeni bir arama başlatıldıysa bu sonucu yok say
        if (version != _requestVersion)
        {
            return;
        }

        RenderFilms(films);
    }

    private void RenderFilms(IReadOnlyList<FilmSummaryDto> films)
    {
        _titleLabel.Text = $"Tüm Filmler <color=#F5B700>({films.Count})</color>";

        _grid.SuspendLayout();

        foreach (Control existing in _grid.Controls.Cast<Control>().ToList())
        {
            existing.Dispose();
        }

        _grid.Controls.Clear();

        foreach (FilmSummaryDto film in films)
        {
            var card = new MovieCardControl(film);
            card.TicketRequested += (_, selected) => FilmSelected?.Invoke(this, selected);
            _grid.Controls.Add(card);
        }

        _emptyLabel.Visible = films.Count == 0;
        _grid.Visible = films.Count > 0;

        _grid.ResumeLayout(performLayout: true);
        FitGridWidth();
    }

    private void FitGridWidth()
    {
        int width = _scroll.ClientSize.Width - 56 - SystemInformation.VerticalScrollBarWidth - 8;
        _grid.MaximumSize = new Size(Math.Max(width, MovieCardControl.DefaultCardWidth + 20), 0);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _debounceTimer.Dispose();
        }

        base.Dispose(disposing);
    }
}
