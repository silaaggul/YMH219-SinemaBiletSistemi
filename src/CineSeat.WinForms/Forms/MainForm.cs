using System.Drawing;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.WinForms.Controls;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Forms;

public sealed class MainForm : XtraForm
{
    private readonly IFilmService _filmService;
    private readonly HomeViewControl _homeView;
    private readonly Dictionary<string, SimpleButton> _navButtons = new(StringComparer.Ordinal);
    private string _activeSection = "Ana Sayfa";

    public MainForm(IFilmService filmService)
    {
        _filmService = filmService ?? throw new ArgumentNullException(nameof(filmService));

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

        var contentHost = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder
        };
        contentHost.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        contentHost.Appearance.Options.UseBackColor = true;

        _homeView = new HomeViewControl();
        _homeView.FilmTicketRequested += OnFilmTicketRequested;
        _homeView.ExploreFilmsRequested += (_, _) => ShowUpcomingModuleMessage(
            "Filmler",
            "Tüm Filmler kataloğu ve tür filtreleme ekranı bir sonraki aşamada eklenecektir.");

        contentHost.Controls.Add(_homeView);

        Controls.Add(contentHost);
        Controls.Add(topNavbar);

        Shown += OnMainFormShown;
    }

    private PanelControl BuildTopNavbar()
    {
        var navbar = new PanelControl
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(32, 12, 32, 12)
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
        layout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));  // 0: Logo
        layout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));  // 1: Orta menü
        layout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 1f));  // 2: Sağ butonlar

        // Sol: CineSeat marka logosu
        var brandLabel = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Horizontal,
            AllowHtmlString = true,
            Anchor = AnchorStyles.Left,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 4, 24, 4),
            Text = "<b><color=#FFFFFF>Cine</color><color=#F5B700>Seat</color></b>"
        };
        brandLabel.Appearance.Font = CineSeatTheme.CreateFont(14.5f, FontStyle.Bold);
        brandLabel.Appearance.Options.UseFont = true;
        brandLabel.Click += (_, _) => SetActiveNavTab("Ana Sayfa");

        // Orta: Metin boyutuna göre otomatik genişleyen navigasyon butonları
        var navFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground,
            WrapContents = false,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0)
        };

        string[] navItems = { "Ana Sayfa", "Filmler", "Seanslar", "Biletlerim", "Hakkında" };
        foreach (string item in navItems)
        {
            var navButton = new SimpleButton
            {
                Text = item,
                Margin = new Padding(4, 0, 4, 0)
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

        // Sağ: Giriş Yap ve Üye Ol butonları (otomatik ölçümlü, kesilmez)
        var rightFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.HeaderBackground,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(20, 0, 0, 0)
        };

        var loginButton = new SimpleButton
        {
            Text = "Giriş Yap",
            Margin = new Padding(0, 0, 10, 0)
        };
        CineSeatTheme.StyleSecondaryOutlineButton(
            loginButton,
            fontSize: 9f,
            cornerRadius: 17,
            horizontalPadding: 18,
            minHeight: 35);
        loginButton.Click += (_, _) => ShowUpcomingModuleMessage(
            "Giriş Yap",
            "Müşteri giriş ekranı sonraki aşamada eklenecektir.");

        var registerButton = new SimpleButton
        {
            Text = "Üye Ol",
            Margin = new Padding(0)
        };
        CineSeatTheme.StylePrimaryGoldButton(
            registerButton,
            fontSize: 9f,
            cornerRadius: 17,
            horizontalPadding: 20,
            minHeight: 35);
        registerButton.Click += (_, _) => ShowUpcomingModuleMessage(
            "Üye Ol",
            "Müşteri üyelik ve hızlı bilet profili ekranı sonraki aşamada eklenecektir.");

        rightFlow.Controls.Add(loginButton);
        rightFlow.Controls.Add(registerButton);

        layout.Controls.Add(brandLabel);
        layout.SetCell(brandLabel, 0, 0);
        layout.Controls.Add(centerHost);
        layout.SetCell(centerHost, 0, 1);
        layout.Controls.Add(rightFlow);
        layout.SetCell(rightFlow, 0, 2);

        navbar.Controls.Add(layout);
        return navbar;
    }

    private async void OnMainFormShown(object? sender, EventArgs e)
    {
        try
        {
            UseWaitCursor = true;
            await _homeView.LoadFeaturedFilmsAsync(_filmService);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                this,
                $"Öne çıkan filmler yüklenirken bir hata oluştu:\n{ex.Message}",
                "CineSeat – Veri Yükleme Hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private void HandleNavigationClick(string sectionName)
    {
        if (sectionName == "Ana Sayfa")
        {
            SetActiveNavTab("Ana Sayfa");
            return;
        }

        string description = sectionName switch
        {
            "Filmler" => "Tüm Filmler ekranı (14+ film, arama ve tür filtreleme) sonraki aşamada eklenecektir.",
            "Seanslar" => "Aktif Seanslar ve Salon Programı ekranı sonraki aşamada eklenecektir.",
            "Biletlerim" => "PNR kodu veya e-posta ile satın alınmış biletleri görüntüleme ekranı sonraki aşamada eklenecektir.",
            "Hakkında" => "CineSeat salon teknolojileri (IMAX Laser, Dolby Atmos, Gold Class VIP) tanıtım ekranı sonraki aşamada eklenecektir.",
            _ => "Bu modül sonraki geliştirme aşamasında eklenecektir."
        };

        ShowUpcomingModuleMessage(sectionName, description);
    }

    private void SetActiveNavTab(string sectionName)
    {
        _activeSection = sectionName;
        foreach ((string key, SimpleButton button) in _navButtons)
        {
            CineSeatTheme.StyleNavButton(button, key == sectionName);
        }
    }

    private void OnFilmTicketRequested(object? sender, FilmSummaryDto film)
    {
        string hallInfo = string.IsNullOrWhiteSpace(film.PrimaryHallName)
            ? "Salon bilgisi seans ekranında seçilecektir"
            : film.PrimaryHallName;

        string subtitleLine = string.IsNullOrWhiteSpace(film.Subtitle)
            ? string.Empty
            : $" ({film.Subtitle})";

        XtraMessageBox.Show(
            this,
            $"Seçilen Film: {film.Title}{subtitleLine}\n"
            + $"IMDb Puanı: ★ {film.ImdbRating:0.0}  •  Süre: {film.FormattedDuration}\n"
            + $"Tür: {film.Genres}\n"
            + $"Salon: {hallInfo}\n\n"
            + "Film Detay, Seans Saati ve 60 Koltuklu Salon Seçimi ekranı bir sonraki adımda bu butona bağlanacaktır.",
            "CineSeat – Bilet Al",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void ShowUpcomingModuleMessage(string title, string message)
    {
        XtraMessageBox.Show(
            this,
            message,
            $"CineSeat – {title}",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }
}
