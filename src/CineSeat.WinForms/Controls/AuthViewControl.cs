using System.Drawing;
using System.Drawing.Drawing2D;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public enum AuthViewMode
{
    Login,
    Register
}

/// <summary>
/// Ana içerik panelinde tam sayfa olarak açılan, ekran genişliğine orantılı (%45),
/// yüksek DPI uyumlu ve kesin görünür hata/onay bandına sahip Giriş Yap / Üye Ol görünümü.
/// </summary>
public sealed class AuthViewControl : XtraUserControl
{
    private static readonly Color PageBg = CineSeatTheme.BackgroundPrimary;
    private static readonly Color CardBg = Color.FromArgb(15, 21, 35);
    private static readonly Color CardBorder = Color.FromArgb(44, 60, 88);
    private static readonly Color InputBg = Color.FromArgb(24, 33, 52);
    private static readonly Color InputBorder = Color.FromArgb(74, 94, 130);

    private readonly UserSessionService _sessionService;
    private readonly Panel _scrollHost;
    private readonly PanelControl _card;
    private readonly TableLayoutPanel _rootStack;
    private readonly LabelControl _titleLabel;
    private readonly LabelControl _subtitleLabel;
    private readonly SimpleButton _loginTabButton;
    private readonly SimpleButton _registerTabButton;
    private TabUnderlineBar _tabUnderlineBar = null!;

    private readonly TableLayoutPanel _nameBlock;
    private readonly TextEdit _nameEdit = new();
    private readonly TextEdit _emailEdit = new();
    private readonly TextEdit _passwordEdit = new();
    private readonly SimpleButton _togglePasswordButton;
    private readonly TableLayoutPanel _confirmPasswordBlock;
    private readonly TextEdit _confirmPasswordEdit = new();

    private readonly AuthAlertBanner _errorBanner;
    private readonly SimpleButton _submitButton;
    private readonly LabelControl _switchPromptLabel;
    private readonly LabelControl _switchActionLabel;

    private AuthViewMode _mode;
    private bool _passwordVisible;
    private bool _isBusy;

    public event EventHandler? BackHomeRequested;

    public event EventHandler? AuthCompleted;

    public AuthViewControl(UserSessionService sessionService, AuthViewMode initialMode = AuthViewMode.Login)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _mode = initialMode;

        AutoScaleMode = AutoScaleMode.Dpi;
        Dock = DockStyle.Fill;
        BackColor = PageBg;

        _scrollHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = PageBg
        };

        _card = new PanelControl
        {
            AutoSize = false,
            Width = 560,
            MinimumSize = new Size(480, 380),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(40, 36, 40, 36)
        };
        _card.Appearance.BackColor = CardBg;
        _card.Appearance.Options.UseBackColor = true;
        _card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, _card.Width - 1, _card.Height - 1), 16);
            using var pen = new Pen(CardBorder, 1.2f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(_card, 16);

        _rootStack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        _rootStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        // 0. Üst geri dönüş butonu
        var backButton = new SimpleButton { Text = "←  Ana Sayfa'ya Dön" };
        CineSeatTheme.StyleSecondaryOutlineButton(backButton, 8.8f, 14, 14, 32);
        backButton.Anchor = AnchorStyles.Left;
        backButton.Margin = new Padding(0, 0, 0, 14);
        backButton.Click += (_, _) => BackHomeRequested?.Invoke(this, EventArgs.Empty);
        AddAutoRow(_rootStack, backButton);

        // 1. Marka + Başlık + Alt başlık
        var brand = CineSeatTheme.CreateLabel(
            "<b><color=#FFFFFF>Cine</color><color=#F5B700>Seat</color></b>",
            16f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            HorzAlignment.Center,
            html: true);
        brand.Dock = DockStyle.Fill;
        brand.Margin = new Padding(0, 0, 0, 6);
        AddAutoRow(_rootStack, brand);

        _titleLabel = CineSeatTheme.CreateLabel(
            string.Empty,
            17f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            HorzAlignment.Center);
        _titleLabel.Dock = DockStyle.Fill;
        _titleLabel.Margin = new Padding(0, 0, 0, 6);
        AddAutoRow(_rootStack, _titleLabel);

        _subtitleLabel = CineSeatTheme.CreateLabel(
            string.Empty,
            9.2f,
            CineSeatTheme.TextSecondary,
            FontStyle.Regular,
            HorzAlignment.Center,
            wrap: true);
        _subtitleLabel.Dock = DockStyle.Fill;
        _subtitleLabel.Margin = new Padding(0, 0, 0, 20);
        AddAutoRow(_rootStack, _subtitleLabel);

        // 2. Üst sekme çubuğu (Giriş Yap | Üye Ol — %50-%50 kesintisiz altın vurgu çizgisi)
        Panel tabBar = BuildModeTabBar(out _loginTabButton, out _registerTabButton, out _tabUnderlineBar);
        tabBar.Margin = new Padding(0, 0, 0, 18);
        AddAutoRow(_rootStack, tabBar);

        // 3. Form Alanları (tüm TextEdit Height=38, wrapper Height=44, tam genişlik)
        _nameBlock = BuildFieldBlock("Ad Soyad", _nameEdit, "Örn: Sıla Akgül");
        _nameBlock.Margin = new Padding(0, 0, 0, 14);
        AddAutoRow(_rootStack, _nameBlock);

        TableLayoutPanel emailBlock = BuildFieldBlock("E-posta Adresi", _emailEdit, "ornek@firat.edu.tr");
        emailBlock.Margin = new Padding(0, 0, 0, 14);
        AddAutoRow(_rootStack, emailBlock);

        TableLayoutPanel passwordBlock = BuildPasswordFieldBlock(
            "Şifre",
            _passwordEdit,
            "En az 6 karakter",
            out _togglePasswordButton);
        passwordBlock.Margin = new Padding(0, 0, 0, 14);
        AddAutoRow(_rootStack, passwordBlock);

        _confirmPasswordEdit.Properties.UseSystemPasswordChar = true;
        _confirmPasswordBlock = BuildFieldBlock("Şifre Tekrar", _confirmPasswordEdit, "Şifrenizi tekrar girin");
        _confirmPasswordBlock.Margin = new Padding(0, 0, 0, 14);
        AddAutoRow(_rootStack, _confirmPasswordBlock);

        // 4. Hata / Onay Mesaj Bandı (Butonun HEMEN ÜSTÜNDE, AutoSize=false, min 48px, kesin görünür)
        _errorBanner = new AuthAlertBanner
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 48,
            MinimumSize = new Size(0, 48),
            Visible = false,
            Margin = new Padding(0, 4, 0, 12)
        };
        AddAutoRow(_rootStack, _errorBanner);

        // 5. Tam genişlik altın "Giriş Yap" / "Üye Ol" butonu (50px yükseklik)
        _submitButton = new SimpleButton
        {
            Text = "Giriş Yap",
            Dock = DockStyle.Fill,
            Height = 50,
            MinimumSize = new Size(0, 50),
            Margin = new Padding(0, 6, 0, 16)
        };
        StylePrimarySubmitButton(_submitButton);
        _submitButton.Click += OnSubmitClicked;
        AddAutoRow(_rootStack, _submitButton);

        // 6. Alt geçiş bağlantısı
        var switchFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Anchor = AnchorStyles.None,
            BackColor = CardBg,
            Margin = Padding.Empty
        };

        _switchPromptLabel = CineSeatTheme.CreateLabel(string.Empty, 9.2f, CineSeatTheme.TextSecondary);
        _switchPromptLabel.Margin = new Padding(0, 0, 6, 0);

        _switchActionLabel = CineSeatTheme.CreateLabel(string.Empty, 9.2f, CineSeatTheme.GoldPrimary, FontStyle.Bold);
        _switchActionLabel.Cursor = Cursors.Hand;
        _switchActionLabel.Click += (_, _) =>
            SetMode(_mode == AuthViewMode.Login ? AuthViewMode.Register : AuthViewMode.Login);

        switchFlow.Controls.Add(_switchPromptLabel);
        switchFlow.Controls.Add(_switchActionLabel);
        AddAutoRow(_rootStack, switchFlow);

        _card.Controls.Add(_rootStack);
        _scrollHost.Controls.Add(_card);
        Controls.Add(_scrollHost);

        WireEnterSubmit(_nameEdit);
        WireEnterSubmit(_emailEdit);
        WireEnterSubmit(_passwordEdit);
        WireEnterSubmit(_confirmPasswordEdit);

        _scrollHost.SizeChanged += (_, _) => LayoutAndCenterCard();
        VisibleChanged += (_, _) =>
        {
            if (Visible)
            {
                LayoutAndCenterCard();
            }
        };

        ApplyMode();
        LayoutAndCenterCard();
    }

    public void SetMode(AuthViewMode mode)
    {
        if (_isBusy)
        {
            return;
        }

        _mode = mode;
        HideBanner();
        ApplyMode();
        LayoutAndCenterCard();
    }

    private void WireEnterSubmit(TextEdit edit)
    {
        edit.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !_isBusy)
            {
                e.SuppressKeyPress = true;
                OnSubmitClicked(this, EventArgs.Empty);
            }
        };
    }

    private void LayoutAndCenterCard()
    {
        if (_scrollHost is null || _card is null || IsDisposed)
        {
            return;
        }

        int hostW = Math.Max(_scrollHost.ClientSize.Width, 560);
        int hostH = Math.Max(_scrollHost.ClientSize.Height, 480);

        // Ekran genişliğinin %45'i kadar dengeli ve ferah genişlik (en az 500px, en fazla 760px)
        int targetCardW = Math.Clamp((int)(hostW * 0.45f), 500, 760);
        targetCardW = Math.Min(targetCardW, Math.Max(480, hostW - 48));

        int innerWidth = targetCardW - _card.Padding.Horizontal;
        if (_errorBanner.Visible)
        {
            _errorBanner.AdjustHeightForWidth(innerWidth);
        }

        if (_card.Width != targetCardW)
        {
            _card.Width = targetCardW;
        }

        _rootStack.Width = innerWidth;
        _rootStack.PerformLayout();

        Size preferredStack = _rootStack.GetPreferredSize(new Size(innerWidth, 0));
        int stackHeight = Math.Max(_rootStack.Height, preferredStack.Height);
        int targetCardH = stackHeight + _card.Padding.Vertical + 4;

        if (_card.Height != targetCardH)
        {
            _card.Height = targetCardH;
        }

        int x = Math.Max(24, (hostW - _card.Width) / 2);
        int y = Math.Max(28, (hostH - _card.Height) / 2);
        _card.Location = new Point(x, y);
        _scrollHost.AutoScrollMinSize = new Size(0, _card.Bottom + 28);
        _card.Invalidate();
    }

    private static void StylePrimarySubmitButton(SimpleButton button)
    {
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.NoBorder;
        button.AllowFocus = false;
        button.Cursor = Cursors.Hand;

        button.Appearance.BackColor = CineSeatTheme.GoldPrimary;
        button.Appearance.ForeColor = CineSeatTheme.BackgroundPrimary;
        button.Appearance.Font = CineSeatTheme.CreateFont(10.5f, FontStyle.Bold);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseTextOptions = true;

        button.AppearanceHovered.BackColor = CineSeatTheme.GoldHover;
        button.AppearanceHovered.ForeColor = CineSeatTheme.BackgroundPrimary;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;

        button.AppearancePressed.BackColor = CineSeatTheme.GoldBorder;
        button.AppearancePressed.ForeColor = CineSeatTheme.BackgroundPrimary;
        button.AppearancePressed.Options.UseBackColor = true;
        button.AppearancePressed.Options.UseForeColor = true;

        CineSeatTheme.AttachRoundedRegion(button, 12);
    }

    private Panel BuildModeTabBar(
        out SimpleButton loginTab,
        out SimpleButton registerTab,
        out TabUnderlineBar underlineBar)
    {
        var container = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            Height = 50,
            MinimumSize = new Size(0, 50),
            BackColor = Color.FromArgb(11, 16, 27),
            Padding = Padding.Empty
        };

        var outer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.FromArgb(11, 16, 27),
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 3f));

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.FromArgb(11, 16, 27),
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        loginTab = CreateSegmentButton("Giriş Yap");
        loginTab.Click += (_, _) => SetMode(AuthViewMode.Login);

        registerTab = CreateSegmentButton("Üye Ol");
        registerTab.Click += (_, _) => SetMode(AuthViewMode.Register);

        grid.Controls.Add(loginTab, 0, 0);
        grid.Controls.Add(registerTab, 1, 0);

        underlineBar = new TabUnderlineBar
        {
            Dock = DockStyle.Fill,
            Height = 3
        };

        outer.Controls.Add(grid, 0, 0);
        outer.Controls.Add(underlineBar, 0, 1);
        container.Controls.Add(outer);
        return container;
    }

    private static SimpleButton CreateSegmentButton(string text)
    {
        var button = new SimpleButton
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            AllowFocus = false,
            Cursor = Cursors.Hand
        };
        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.NoBorder;
        button.Appearance.Font = CineSeatTheme.CreateFont(9.6f, FontStyle.Bold);
        button.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        button.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        button.Appearance.Options.UseFont = true;
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseTextOptions = true;
        return button;
    }

    private static TableLayoutPanel BuildFieldBlock(string caption, TextEdit edit, string placeholder)
    {
        var block = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        block.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        block.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        block.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));

        var label = CineSeatTheme.CreateLabel(caption, 9f, CineSeatTheme.TextSecondary, FontStyle.Bold);
        label.Dock = DockStyle.Fill;
        label.Margin = new Padding(0, 0, 0, 6);

        BorderedInputHost wrapper = CreateInputWrapper(edit, placeholder);

        block.Controls.Add(label, 0, 0);
        block.Controls.Add(wrapper, 0, 1);
        return block;
    }

    private TableLayoutPanel BuildPasswordFieldBlock(
        string caption,
        TextEdit edit,
        string placeholder,
        out SimpleButton toggleButton)
    {
        var block = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = CardBg,
            Margin = Padding.Empty
        };
        block.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        block.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        block.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));

        var label = CineSeatTheme.CreateLabel(caption, 9f, CineSeatTheme.TextSecondary, FontStyle.Bold);
        label.Dock = DockStyle.Fill;
        label.Margin = new Padding(0, 0, 0, 6);

        edit.Properties.UseSystemPasswordChar = true;

        var wrapper = new BorderedInputHost(CardBg, InputBg, InputBorder, CineSeatTheme.GoldPrimary)
        {
            Dock = DockStyle.Fill,
            Height = 44,
            MinimumSize = new Size(0, 44),
            Padding = new Padding(12, 4, 6, 4)
        };

        var innerRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = InputBg,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        innerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        innerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82f));
        innerRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        ConfigureTextEdit(edit, placeholder);
        edit.Enter += (_, _) => wrapper.SetFocused(true);
        edit.Leave += (_, _) => wrapper.SetFocused(false);

        toggleButton = new SimpleButton
        {
            Text = "Göster",
            Dock = DockStyle.Fill,
            AllowFocus = false,
            Cursor = Cursors.Hand,
            Margin = new Padding(6, 2, 0, 2)
        };
        toggleButton.LookAndFeel.UseDefaultLookAndFeel = false;
        toggleButton.LookAndFeel.Style = LookAndFeelStyle.Flat;
        toggleButton.ButtonStyle = BorderStyles.NoBorder;
        toggleButton.Appearance.BackColor = Color.FromArgb(30, 42, 66);
        toggleButton.Appearance.ForeColor = CineSeatTheme.TextSecondary;
        toggleButton.Appearance.Font = CineSeatTheme.CreateFont(8.2f, FontStyle.Bold);
        toggleButton.Appearance.Options.UseBackColor = true;
        toggleButton.Appearance.Options.UseForeColor = true;
        toggleButton.Appearance.Options.UseFont = true;
        toggleButton.AppearanceHovered.BackColor = Color.FromArgb(40, 54, 84);
        toggleButton.AppearanceHovered.ForeColor = CineSeatTheme.GoldPrimary;
        toggleButton.AppearanceHovered.Options.UseBackColor = true;
        toggleButton.AppearanceHovered.Options.UseForeColor = true;
        toggleButton.Click += (_, _) => TogglePasswordVisibility();

        innerRow.Controls.Add(edit, 0, 0);
        innerRow.Controls.Add(toggleButton, 1, 0);
        wrapper.Controls.Add(innerRow);

        block.Controls.Add(label, 0, 0);
        block.Controls.Add(wrapper, 0, 1);
        return block;
    }

    private static BorderedInputHost CreateInputWrapper(TextEdit edit, string placeholder)
    {
        var wrapper = new BorderedInputHost(CardBg, InputBg, InputBorder, CineSeatTheme.GoldPrimary)
        {
            Dock = DockStyle.Fill,
            Height = 44,
            MinimumSize = new Size(0, 44),
            Padding = new Padding(12, 4, 12, 4)
        };

        ConfigureTextEdit(edit, placeholder);
        edit.Enter += (_, _) => wrapper.SetFocused(true);
        edit.Leave += (_, _) => wrapper.SetFocused(false);

        wrapper.Controls.Add(edit);
        return wrapper;
    }

    private static void ConfigureTextEdit(TextEdit edit, string placeholder)
    {
        edit.AutoSize = false;
        edit.Properties.AutoHeight = false;
        edit.MinimumSize = new Size(0, 36);
        edit.Height = 36;
        edit.Dock = DockStyle.Fill;
        edit.BorderStyle = BorderStyles.NoBorder;
        edit.Properties.NullValuePrompt = placeholder;
        edit.Properties.NullValuePromptShowForEmptyValue = true;
        edit.Properties.Appearance.BackColor = InputBg;
        edit.Properties.Appearance.ForeColor = CineSeatTheme.TextPrimary;
        edit.Properties.Appearance.Font = CineSeatTheme.CreateFont(9.8f);
        edit.Properties.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        edit.Properties.Appearance.Options.UseBackColor = true;
        edit.Properties.Appearance.Options.UseForeColor = true;
        edit.Properties.Appearance.Options.UseFont = true;
        edit.Properties.Appearance.Options.UseTextOptions = true;
        edit.HandleCreated += (_, _) =>
        {
            if (edit.MaskBox is not null)
            {
                edit.MaskBox.ShortcutsEnabled = true;
            }
        };
        if (edit.MaskBox is not null)
        {
            edit.MaskBox.ShortcutsEnabled = true;
        }
    }

    private static void AddAutoRow(TableLayoutPanel table, Control control)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control, 0, row);
    }

    private void TogglePasswordVisibility()
    {
        _passwordVisible = !_passwordVisible;
        _passwordEdit.Properties.UseSystemPasswordChar = !_passwordVisible;
        _confirmPasswordEdit.Properties.UseSystemPasswordChar = !_passwordVisible;
        _togglePasswordButton.Text = _passwordVisible ? "Gizle" : "Göster";
    }

    private void ApplyMode()
    {
        bool isRegister = _mode == AuthViewMode.Register;

        _titleLabel.Text = isRegister ? "Yeni Hesap Oluştur" : "Tekrar Hoş Geldiniz";
        _subtitleLabel.Text = isRegister
            ? "Üye olun, satın aldığınız biletleri tek ekranda takip edin."
            : "Biletlerinize ve rezervasyonlarınıza erişmek için giriş yapın.";

        _nameBlock.Visible = isRegister;
        _confirmPasswordBlock.Visible = isRegister;

        _submitButton.Text = isRegister ? "Üye Ol" : "Giriş Yap";

        _switchPromptLabel.Text = isRegister ? "Zaten hesabın var mı?" : "Hesabın yok mu?";
        _switchActionLabel.Text = isRegister ? "Giriş Yap" : "Üye Ol";

        StyleTabState(_loginTabButton, active: !isRegister);
        StyleTabState(_registerTabButton, active: isRegister);
        _tabUnderlineBar.SetActiveIndex(isRegister ? 1 : 0);
        _loginTabButton.Invalidate();
        _registerTabButton.Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if ((keyData & (Keys.Control | Keys.Alt)) == (Keys.Control | Keys.Alt))
        {
            return false;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static void StyleTabState(SimpleButton button, bool active)
    {
        button.Appearance.BackColor = active ? Color.FromArgb(52, 42, 20) : Color.FromArgb(11, 16, 27);
        button.Appearance.ForeColor = active ? CineSeatTheme.GoldPrimary : CineSeatTheme.TextSecondary;
    }

    private void ShowBanner(string message, bool isSuccess)
    {
        _errorBanner.SetMessage(message, isSuccess);
        _errorBanner.Visible = true;
        _errorBanner.BringToFront();
        LayoutAndCenterCard();
        _errorBanner.Invalidate();
        _errorBanner.Update();
    }

    private void HideBanner()
    {
        if (!_errorBanner.Visible)
        {
            return;
        }

        _errorBanner.Visible = false;
        LayoutAndCenterCard();
    }

    private static bool IsValidEmailFormat(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        int at = email.IndexOf('@');
        if (at <= 0 || at != email.LastIndexOf('@'))
        {
            return false;
        }

        int dot = email.IndexOf('.', at + 2);
        return dot > at + 1 && dot < email.Length - 1;
    }

    private async void OnSubmitClicked(object? sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        string email = _emailEdit.Text.Trim();
        string password = _passwordEdit.Text;

        if (_mode == AuthViewMode.Register)
        {
            string fullName = _nameEdit.Text.Trim();
            string confirm = _confirmPasswordEdit.Text;

            if (string.IsNullOrWhiteSpace(fullName)
                || string.IsNullOrWhiteSpace(email)
                || string.IsNullOrWhiteSpace(password)
                || string.IsNullOrWhiteSpace(confirm))
            {
                ShowBanner("Lütfen tüm alanları doldurun.", isSuccess: false);
                return;
            }

            if (!IsValidEmailFormat(email))
            {
                ShowBanner("Lütfen geçerli bir e-posta adresi girin.", isSuccess: false);
                _emailEdit.Focus();
                return;
            }

            if (password != confirm)
            {
                ShowBanner("Şifreler birbiriyle eşleşmiyor.", isSuccess: false);
                _confirmPasswordEdit.Focus();
                return;
            }

            if (password.Length < 6)
            {
                ShowBanner("Şifreniz en az 6 karakter olmalıdır.", isSuccess: false);
                _passwordEdit.Focus();
                return;
            }

            await RunAuthAsync(() => _sessionService.RegisterAsync(fullName, email, password));
            return;
        }

        // Giriş Yap doğrulamaları
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ShowBanner("Lütfen tüm alanları doldurun.", isSuccess: false);
            return;
        }

        if (!IsValidEmailFormat(email))
        {
            ShowBanner("Lütfen geçerli bir e-posta adresi girin.", isSuccess: false);
            _emailEdit.Focus();
            return;
        }

        await RunAuthAsync(() => _sessionService.LoginAsync(email, password));
    }

    private async Task RunAuthAsync(Func<Task<AuthResult>> operation)
    {
        _isBusy = true;
        UseWaitCursor = true;
        _submitButton.Enabled = false;

        try
        {
            AuthResult result = await operation();
            if (!result.Succeeded)
            {
                ShowBanner(result.ErrorMessage ?? "E-posta adresi veya şifre hatalı.", isSuccess: false);
                return;
            }

            string welcome = result.User is not null
                ? $"Hoş geldiniz, {result.User.FullName}! Oturumunuz başarıyla açıldı."
                : "Oturumunuz başarıyla açıldı.";
            ShowBanner(welcome, isSuccess: true);

            _passwordEdit.Text = string.Empty;
            _confirmPasswordEdit.Text = string.Empty;

            await Task.Delay(850);
            if (!IsDisposed)
            {
                AuthCompleted?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (Exception ex)
        {
            ShowBanner($"Beklenmeyen bir hata oluştu: {ex.Message}", isSuccess: false);
        }
        finally
        {
            _isBusy = false;
            UseWaitCursor = false;
            if (!IsDisposed)
            {
                _submitButton.Enabled = true;
            }
        }
    }

    private sealed class TabUnderlineBar : Control
    {
        private int _activeIndex;

        public TabUnderlineBar()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);
            DoubleBuffered = true;
            BackColor = Color.FromArgb(11, 16, 27);
        }

        public void SetActiveIndex(int index)
        {
            if (_activeIndex != index)
            {
                _activeIndex = index;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(38, 52, 78));

            int halfW = Width / 2;
            int x = _activeIndex == 0 ? 0 : halfW;
            int w = _activeIndex == 0 ? halfW : Width - halfW;
            using var gold = new SolidBrush(CineSeatTheme.GoldPrimary);
            g.FillRectangle(gold, x, 0, Math.Max(0, w), Height);
        }
    }

    private sealed class BorderedInputHost : Panel
    {
        private readonly Color _outerBg;
        private readonly Color _fillBg;
        private readonly Color _normalBorder;
        private readonly Color _focusedBorder;
        private bool _focused;

        public BorderedInputHost(Color outerBg, Color fillBg, Color normalBorder, Color focusedBorder)
        {
            _outerBg = outerBg;
            _fillBg = fillBg;
            _normalBorder = normalBorder;
            _focusedBorder = focusedBorder;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);
            DoubleBuffered = true;
            BackColor = fillBg;
        }

        public void SetFocused(bool focused)
        {
            if (_focused != focused)
            {
                _focused = focused;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(_outerBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 8);
            using var fill = new SolidBrush(_fillBg);
            using var pen = new Pen(_focused ? _focusedBorder : _normalBorder, _focused ? 1.5f : 1f);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
    }

    /// <summary>
    /// AutoSize çökmesi veya Region kırpılması yaşamayan, kendi metnini ve
    /// yuvarlatılmış kenarlığını doğrudan çizen yüksek kontrastlı hata/onay bandı.
    /// </summary>
    private sealed class AuthAlertBanner : Control
    {
        private static readonly Color ErrorBg = Color.FromArgb(59, 28, 36);      // #3B1C24
        private static readonly Color ErrorBorder = Color.FromArgb(224, 82, 96); // #E05260
        private static readonly Color ErrorFg = Color.FromArgb(255, 214, 220);   // #FFD6DC

        private static readonly Color SuccessBg = Color.FromArgb(16, 48, 36);
        private static readonly Color SuccessBorder = Color.FromArgb(34, 197, 94);
        private static readonly Color SuccessFg = Color.FromArgb(209, 250, 229);

        private string _message = string.Empty;
        private bool _isSuccess;

        public AuthAlertBanner()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);
            BackColor = CardBg;
            Height = 48;
            MinimumSize = new Size(0, 48);
        }

        public void SetMessage(string message, bool isSuccess)
        {
            _isSuccess = isSuccess;
            _message = (isSuccess ? "✓  " : "⚠  ") + (message ?? string.Empty);
            AdjustHeightForWidth(Math.Max(Width, 360));
            Invalidate();
        }

        public void AdjustHeightForWidth(int availableWidth)
        {
            int textWidth = Math.Max(220, availableWidth - 32);
            using Font font = CineSeatTheme.CreateFont(9f, FontStyle.Bold);
            Size measured = TextRenderer.MeasureText(
                _message,
                font,
                new Size(textWidth, 400),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

            int targetH = Math.Max(48, measured.Height + 22);
            if (Height != targetH || MinimumSize.Height != targetH)
            {
                MinimumSize = new Size(0, targetH);
                Height = targetH;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(CardBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 9);

            Color bg = _isSuccess ? SuccessBg : ErrorBg;
            Color border = _isSuccess ? SuccessBorder : ErrorBorder;
            Color fg = _isSuccess ? SuccessFg : ErrorFg;

            using (var fillBrush = new SolidBrush(bg))
            {
                g.FillPath(fillBrush, path);
            }

            using (var borderPen = new Pen(border, 1.4f))
            {
                g.DrawPath(borderPen, path);
            }

            using Font font = CineSeatTheme.CreateFont(9f, FontStyle.Bold);
            var textRect = new Rectangle(14, 6, Math.Max(40, Width - 28), Math.Max(20, Height - 12));
            TextRenderer.DrawText(
                g,
                _message,
                font,
                textRect,
                fg,
                TextFormatFlags.WordBreak | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
    }
}
