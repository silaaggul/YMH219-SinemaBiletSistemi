using System.Drawing;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.WinForms.Controls;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Forms;

public sealed class MainForm : XtraForm
{
    private readonly ScopedServiceRunner _runner;
    private readonly UserSessionService _session;
    private readonly PanelControl _contentHost;
    private readonly HomeViewControl _homeView;
    private readonly Dictionary<string, SimpleButton> _navButtons = new(StringComparer.Ordinal);
    private FlowLayoutPanel _authButtonsFlow = null!;

    private MoviesViewControl? _moviesView;
    private SessionsViewControl? _sessionsView;
    private AiRecommendationsViewControl? _aiRecommendationsView;
    private MyTicketsViewControl? _myTicketsView;
    private AuthViewControl? _authView;
    private Control? _currentView;
    private Control? _transientView;
    private string _activeSection = "Ana Sayfa";

    public MainForm(ScopedServiceRunner runner, UserSessionService session)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _session.SessionChanged += OnSessionChanged;

        Text = "CineSeat – Sinema Bilet Satış ve Koltuk Takip Sistemi";
        StartPosition = FormStartPosition.CenterScreen;

        Rectangle workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 840);
        ClientSize = new Size(
            Math.Min(1360, Math.Max(1100, workingArea.Width - 60)),
            Math.Min(840, Math.Max(700, workingArea.Height - 60)));
        MinimumSize = new Size(1040, 680);

        BackColor = CineSeatTheme.BackgroundPrimary;
        Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        Appearance.Options.UseBackColor = true;

        PanelControl topNavbar = BuildTopNavbar();

        _contentHost = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder
        };
        _contentHost.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        _contentHost.Appearance.Options.UseBackColor = true;

        _homeView = new HomeViewControl();
        _homeView.FilmTicketRequested += (_, film) => Navigate(() => OpenFilmDetailAsync(film.Id));
        _homeView.ExploreFilmsRequested += (_, _) => Navigate(() => ShowMoviesAsync("Filmler"));

        Controls.Add(_contentHost);
        Controls.Add(topNavbar);

        ShowView(_homeView, transient: false);
        Shown += OnMainFormShown;
    }

    private async void OnMainFormShown(object? sender, EventArgs e)
    {
        try
        {
            UseWaitCursor = true;
            await _runner.RunAsync<IFilmService>(service => _homeView.LoadFeaturedFilmsAsync(service));
        }
        catch (Exception ex)
        {
            ShowError("Veri Yükleme Hatası", $"Öne çıkan filmler yüklenirken bir hata oluştu:\n{ex.Message}");
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async void Navigate(Func<Task> navigation)
    {
        try
        {
            UseWaitCursor = true;
            await navigation();
        }
        catch (Exception ex)
        {
            ShowError("Sayfa Yüklenemedi", $"Sayfa açılırken bir hata oluştu:\n{ex.Message}");
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private void ShowHome()
    {
        SetActiveNavTab("Ana Sayfa");
        ShowView(_homeView, transient: false);
    }

    private async Task ShowMoviesAsync(string activeSection)
    {
        if (_moviesView is null)
        {
            _moviesView = new MoviesViewControl(_runner);
            _moviesView.FilmSelected += (_, film) => Navigate(() => OpenFilmDetailAsync(film.Id));
        }

        await _moviesView.LoadAsync();
        SetActiveNavTab(activeSection);
        ShowView(_moviesView, transient: false);
    }

    private async Task ShowSessionsAsync()
    {
        if (_sessionsView is null)
        {
            _sessionsView = new SessionsViewControl(_runner);
            _sessionsView.ScreeningSelected += (_, screening) => Navigate(() => OpenSeatSelectionAsync(screening));
        }

        await _sessionsView.LoadAsync();
        SetActiveNavTab("Seanslar");
        ShowView(_sessionsView, transient: false);
    }

    private async Task OpenSeatSelectionAsync(ScreeningSummaryDto screening)
    {
        var seatView = new SeatSelectionViewControl(_runner, screening, embeddedMode: false);
        seatView.BackRequested += (_, _) => Navigate(ShowSessionsAsync);

        try
        {
            await seatView.LoadAsync();
        }
        catch
        {
            seatView.Dispose();
            throw;
        }

        SetActiveNavTab("Seanslar");
        ShowView(seatView, transient: true);
    }

    private async Task OpenFilmDetailAsync(int filmId)
    {
        FilmDetailDto film = await _runner.RunAsync<IFilmService, FilmDetailDto>(
            service => service.GetFilmDetailAsync(filmId));

        var detailView = new FilmDetailViewControl(_runner, film);
        detailView.BackRequested += (_, _) => Navigate(() => ShowMoviesAsync("Filmler"));

        try
        {
            await detailView.LoadInitialScreeningAsync();
        }
        catch
        {
            detailView.Dispose();
            throw;
        }

        SetActiveNavTab("Filmler");
        ShowView(detailView, transient: true);
    }

    private void ShowView(Control view, bool transient)
    {
        _contentHost.SuspendLayout();

        if (_currentView is not null)
        {
            _contentHost.Controls.Remove(_currentView);
            if (ReferenceEquals(_currentView, _transientView))
            {
                _currentView.Dispose();
            }
        }

        view.Dock = DockStyle.Fill;
        _contentHost.Controls.Add(view);
        _currentView = view;
        _transientView = transient ? view : null;

        _contentHost.ResumeLayout(performLayout: true);
    }

    private async Task ShowAiRecommendationsAsync()
    {
        if (_aiRecommendationsView is null)
        {
            _aiRecommendationsView = new AiRecommendationsViewControl(_runner);
            _aiRecommendationsView.FilmSelected += (_, filmId) => Navigate(() => OpenFilmDetailAsync(filmId));
        }

        SetActiveNavTab("AI Öneriler");
        ShowView(_aiRecommendationsView, transient: false);
        await _aiRecommendationsView.InitializeAsync();
    }

    private void ShowMyTickets()
    {
        _myTicketsView ??= new MyTicketsViewControl(_runner);
        SetActiveNavTab("Biletlerim");
        ShowView(_myTicketsView, transient: false);

        if (_session.CurrentUser is not null)
        {
            _ = _myTicketsView.LoadForEmailAsync(_session.CurrentUser.Email);
        }
    }

    private void HandleNavigationClick(string sectionName)
    {
        switch (sectionName)
        {
            case "Ana Sayfa":
                ShowHome();
                break;

            case "Filmler":
                Navigate(() => ShowMoviesAsync("Filmler"));
                break;

            case "Seanslar":
                Navigate(ShowSessionsAsync);
                break;

            case "AI Öneriler":
                Navigate(ShowAiRecommendationsAsync);
                break;

            case "Biletlerim":
                ShowMyTickets();
                break;
        }
    }

    private void SetActiveNavTab(string sectionName)
    {
        _activeSection = sectionName;
        foreach ((string key, SimpleButton button) in _navButtons)
        {
            CineSeatTheme.StyleNavButton(button, key == sectionName);
        }
    }

    private PanelControl BuildTopNavbar()
    {
        var navbar = new PanelControl
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(20, 12, 20, 12)
        };
        navbar.Appearance.BackColor = CineSeatTheme.HeaderBackground;
        navbar.Appearance.Options.UseBackColor = true;
        navbar.Paint += (_, e) =>
        {
            using var pen = new Pen(CineSeatTheme.BorderSubtle, 1f);
            e.Graphics.DrawLine(pen, 0, navbar.Height - 1, navbar.Width, navbar.Height - 1);
        };

        var layout = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground
        };
        layout.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        layout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        layout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        layout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));

        var brandLabel = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Horizontal,
            AllowHtmlString = true,
            Anchor = AnchorStyles.Left,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 4, 12, 4),
            Text = "<b><color=#FFFFFF>Cine</color><color=#F5B700>Seat</color></b>"
        };
        brandLabel.Appearance.Font = CineSeatTheme.CreateFont(14.5f, FontStyle.Bold);
        brandLabel.Appearance.Options.UseFont = true;
        brandLabel.Click += (_, _) => ShowHome();

        var navFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground,
            WrapContents = false,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0)
        };

        string[] navItems = { "Ana Sayfa", "Filmler", "Seanslar", "AI Öneriler", "Biletlerim" };
        foreach (string item in navItems)
        {
            var navButton = new SimpleButton
            {
                Text = item,
                Margin = new Padding(2, 0, 2, 0)
            };

            CineSeatTheme.StyleNavButton(navButton, item == _activeSection);

            string capturedName = item;
            navButton.Click += (_, _) => HandleNavigationClick(capturedName);

            _navButtons[item] = navButton;
            navFlow.Controls.Add(navButton);
        }

        var centerHost = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground
        };
        centerHost.Rows.Add(new TablePanelRow(TablePanelEntityStyle.AutoSize, 1f));
        centerHost.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        centerHost.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));
        centerHost.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        centerHost.Controls.Add(navFlow);
        centerHost.SetCell(navFlow, 0, 1);

        _authButtonsFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(10, 0, 0, 0)
        };
        RefreshAuthButtons();

        layout.Controls.Add(brandLabel);
        layout.SetCell(brandLabel, 0, 0);
        layout.Controls.Add(centerHost);
        layout.SetCell(centerHost, 0, 1);
        layout.Controls.Add(_authButtonsFlow);
        layout.SetCell(_authButtonsFlow, 0, 2);

        navbar.Controls.Add(layout);
        return navbar;
    }

    private void RefreshAuthButtons()
    {
        _authButtonsFlow.SuspendLayout();
        foreach (Control existing in _authButtonsFlow.Controls.Cast<Control>().ToList())
        {
            existing.Dispose();
        }

        _authButtonsFlow.Controls.Clear();

        UserSessionInfo? user = _session.CurrentUser;
        if (user is null)
        {
            var loginButton = new SimpleButton { Text = "Giriş Yap", Margin = new Padding(0, 0, 6, 0) };
            CineSeatTheme.StyleSecondaryOutlineButton(loginButton, 9f, 17, 14, 34);
            loginButton.Click += (_, _) => ShowAuthView(AuthViewMode.Login);

            var registerButton = new SimpleButton { Text = "Üye Ol", Margin = new Padding(0) };
            CineSeatTheme.StylePrimaryGoldButton(registerButton, 9f, 17, 16, 34);
            registerButton.Click += (_, _) => ShowAuthView(AuthViewMode.Register);

            _authButtonsFlow.Controls.Add(loginButton);
            _authButtonsFlow.Controls.Add(registerButton);
        }
        else
        {
            var profileButton = new SimpleButton
            {
                Text = user.FullName,
                Margin = new Padding(0, 0, 6, 0)
            };
            CineSeatTheme.StyleSecondaryOutlineButton(profileButton, 9f, 17, 14, 34);
            profileButton.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
            profileButton.Appearance.BorderColor = CineSeatTheme.GoldBorder;
            profileButton.Click += (_, _) => ShowMyTickets();

            var logoutButton = new SimpleButton { Text = "Çıkış Yap", Margin = new Padding(0) };
            CineSeatTheme.StyleSecondaryOutlineButton(logoutButton, 9f, 17, 14, 34);
            logoutButton.Click += (_, _) => _session.Logout();

            _authButtonsFlow.Controls.Add(profileButton);
            _authButtonsFlow.Controls.Add(logoutButton);
        }

        _authButtonsFlow.ResumeLayout(performLayout: true);
    }

    private void ShowAuthView(AuthViewMode mode)
    {
        if (_authView is null)
        {
            _authView = new AuthViewControl(_session, mode);
            _authView.BackHomeRequested += (_, _) => ShowHome();
            _authView.AuthCompleted += (_, _) => ShowHome();
        }
        else
        {
            _authView.SetMode(mode);
        }

        SetActiveNavTab(string.Empty);
        ShowView(_authView, transient: false);
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (IsDisposed)
        {
            return;
        }

        RefreshAuthButtons();

        if (_session.CurrentUser is not null && ReferenceEquals(_currentView, _myTicketsView) && _myTicketsView is not null)
        {
            _ = _myTicketsView.LoadForEmailAsync(_session.CurrentUser.Email);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _session.SessionChanged -= OnSessionChanged;
        }

        base.Dispose(disposing);
    }

    private void ShowError(string title, string message)
    {
        XtraMessageBox.Show(
            this,
            message,
            $"CineSeat – {title}",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
