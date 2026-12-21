using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Web;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace CineSeat.WinForms.Forms;

/// <summary>
/// 16:9 uygulama içi fragman modal penceresi.
/// Öncelik sırası:
/// 1) Yerel MP4 dosyası (Assets/Trailers/{slug}.mp4)
/// 2) WebView2 üzerinde HTTPS sanal host (https://cineseat.local) ile YouTube nocookie embed
/// 3) Hata, engelleme veya eksik runtime durumunda kesintisiz sinematik afiş oynatıcısı (Ken Burns)
/// </summary>
public sealed class TrailerModalForm : XtraForm
{
    private const int TopBarHeight = 48;
    private const int BottomBarHeight = 38;
    private const double TrailerDurationSeconds = 90.0;
    private const string VirtualHostName = "cineseat.local";
    private const string LocalTrailersHostName = "trailers.cineseat.local";

    private static readonly Dictionary<string, string> SlugByTitle = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Dune"] = "dune-part-two",
        ["The Dark Knight"] = "the-dark-knight",
        ["Inception"] = "inception",
        ["Interstellar"] = "interstellar",
        ["Oppenheimer"] = "oppenheimer",
        ["Avatar"] = "avatar-way-of-water",
        ["Ters Yüz 2"] = "inside-out-2",
        ["The Batman"] = "the-batman",
        ["Ayla"] = "ayla",
        ["G.O.R.A."] = "gora",
        ["Kış Uykusu"] = "kis-uykusu",
        ["Örümcek-Adam"] = "spider-man-across-spider-verse",
        ["La La Land"] = "la-la-land",
        ["1 Erkeği 10 Günde Nasıl Kaybedersin"] = "how-to-lose-a-guy"
    };

    private static readonly Dictionary<string, string> DefaultTrailerUrlByTitle = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Dune"] = "https://www.youtube.com/watch?v=Way9Dexny3w",
        ["The Dark Knight"] = "https://www.youtube.com/watch?v=EXeTwQWrcwY",
        ["Inception"] = "https://www.youtube.com/watch?v=YoHD9XEInc0",
        ["Interstellar"] = "https://www.youtube.com/watch?v=zSWdZVtXT7E",
        ["Oppenheimer"] = "https://www.youtube.com/watch?v=uYPbbksJxIg",
        ["Avatar"] = "https://www.youtube.com/watch?v=d9MyW72ELq0",
        ["Ters Yüz 2"] = "https://www.youtube.com/watch?v=LEjhY15eCx0",
        ["The Batman"] = "https://www.youtube.com/watch?v=mqqft2x_Aa4",
        ["Ayla"] = "https://www.youtube.com/watch?v=1gC-22y6V0M",
        ["G.O.R.A."] = "https://www.youtube.com/watch?v=TvR5f1f6e3E",
        ["Kış Uykusu"] = "https://www.youtube.com/watch?v=0Q0oX4uX7uM",
        ["Örümcek-Adam"] = "https://www.youtube.com/watch?v=cqGjhVJWtEg",
        ["La La Land"] = "https://www.youtube.com/watch?v=0pdqf4P9MB8",
        ["1 Erkeği 10 Günde Nasıl Kaybedersin"] = "https://www.youtube.com/watch?v=2ZMGk_YlCDg"
    };

    private readonly string _filmTitle;
    private readonly string? _filmSubtitle;
    private readonly string _originalUrl;
    private readonly string? _videoSlug;
    private readonly string? _localMp4Path;
    private readonly string? _youTubeVideoId;
    private readonly Rectangle _referenceBounds;
    private readonly Size _normalSize;

    private readonly PanelControl _videoHost;
    private readonly CinematicTrailerCanvas _fallbackCanvas;
    private readonly LabelControl _modeStatusLabel;
    private readonly LabelControl _titleLabel;
    private readonly LabelControl _subtitleLabel;
    private readonly ExpandToggleButton _expandButton;
    private readonly SimpleButton? _youtubeButton;

    private FloatingCloseWindow? _floatingCloseWindow;
    private WebView2? _webView;
    private System.Windows.Forms.Timer? _embedWatchdog;
    private bool _isExpanded;
    private bool _closing;
    private bool _fallbackActivated;

    private TrailerModalForm(
        string filmTitle,
        string? filmSubtitle,
        string trailerUrl,
        Size normalSize,
        Rectangle referenceBounds)
    {
        _filmTitle = filmTitle;
        _filmSubtitle = filmSubtitle;
        _originalUrl = ResolveTrailerUrl(filmTitle, trailerUrl);
        _normalSize = normalSize;
        _referenceBounds = referenceBounds;
        _videoSlug = ResolveSlug(filmTitle);
        _localMp4Path = ResolveLocalMp4Path(_videoSlug);
        _youTubeVideoId = TryExtractYouTubeVideoId(_originalUrl);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        KeyPreview = true;
        DoubleBuffered = true;
        MinimumSize = Size.Empty;
        MaximumSize = Size.Empty;
        Bounds = ComputeCenteredBounds(_normalSize, _referenceBounds);
        BackColor = Color.FromArgb(10, 14, 24);
        Padding = new Padding(1);

        CineSeatTheme.AttachRoundedRegion(this, 12);

        PanelControl topBar = BuildTopBar(Width - 2, out _titleLabel, out _subtitleLabel, out _expandButton);
        PanelControl bottomBar = BuildBottomBar(Width - 2, out _modeStatusLabel, out _youtubeButton);

        _videoHost = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder
        };
        _videoHost.Appearance.BackColor = Color.Black;
        _videoHost.Appearance.Options.UseBackColor = true;

        Bitmap artwork = LoadLocalPosterOrFallback(filmTitle, filmSubtitle, _videoSlug, normalSize);
        _fallbackCanvas = new CinematicTrailerCanvas(filmTitle, filmSubtitle, artwork)
        {
            Dock = DockStyle.Fill
        };
        _videoHost.Controls.Add(_fallbackCanvas);

        Controls.Add(_videoHost);
        Controls.Add(bottomBar);
        Controls.Add(topBar);

        Resize += (_, _) =>
        {
            LayoutChrome();
            SyncVideoSurfaceBounds();
            RepositionFloatingCloseWindow();
            Invalidate();
        };
        LocationChanged += (_, _) => RepositionFloatingCloseWindow();
        Shown += async (_, _) =>
        {
            ShowFloatingCloseWindow();
            await TryStartRealVideoAsync();
        };
        FormClosing += (_, _) => CleanupResources();
    }

    public static void ShowModal(IWin32Window? owner, string filmTitle, string? filmSubtitle, string trailerUrl)
    {
        Form? ownerForm = owner as Form;
        Rectangle referenceBounds = ownerForm?.Bounds
            ?? Screen.PrimaryScreen?.WorkingArea
            ?? new Rectangle(0, 0, 1280, 720);

        int chromeHeight = TopBarHeight + BottomBarHeight + 2;
        int maxVideoWidth = Math.Max(480, referenceBounds.Width - 160);
        int maxVideoHeight = Math.Max(270, referenceBounds.Height - chromeHeight - 100);

        int videoWidth = Math.Clamp((int)(referenceBounds.Width * 0.68), 640, 880);
        videoWidth = Math.Min(videoWidth, maxVideoWidth);
        int videoHeight = (int)Math.Round(videoWidth * 9.0 / 16.0);

        if (videoHeight > maxVideoHeight)
        {
            videoHeight = maxVideoHeight;
            videoWidth = (int)Math.Round(videoHeight * 16.0 / 9.0);
        }

        var normalSize = new Size(videoWidth + 2, chromeHeight + videoHeight);

        if (ownerForm is null)
        {
            using var standalone = new TrailerModalForm(filmTitle, filmSubtitle, trailerUrl, normalSize, referenceBounds);
            standalone.ShowDialog();
            return;
        }

        using var backdrop = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Bounds = ownerForm.Bounds,
            BackColor = Color.FromArgb(6, 9, 16),
            Opacity = 0.78,
            ShowInTaskbar = false,
            MinimizeBox = false,
            MaximizeBox = false
        };

        using var modal = new TrailerModalForm(filmTitle, filmSubtitle, trailerUrl, normalSize, referenceBounds);

        backdrop.Click += (_, _) =>
        {
            if (!modal.IsDisposed)
            {
                modal.Close();
            }
        };

        try
        {
            backdrop.Show(ownerForm);
            modal.ShowDialog(backdrop);
        }
        finally
        {
            modal.CleanupResources();
            if (!backdrop.IsDisposed)
            {
                backdrop.Close();
            }

            if (!ownerForm.IsDisposed)
            {
                ownerForm.Activate();
            }
        }
    }

    private PanelControl BuildTopBar(
        int innerWidth,
        out LabelControl titleLabel,
        out LabelControl subtitleLabel,
        out ExpandToggleButton expandButton)
    {
        var bar = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = TopBarHeight,
            BorderStyle = BorderStyles.NoBorder
        };
        bar.Appearance.BackColor = Color.FromArgb(10, 14, 24);
        bar.Appearance.Options.UseBackColor = true;

        int maxTextWidth = Math.Max(180, innerWidth - 96);

        titleLabel = CineSeatTheme.CreateLabel(
            _filmTitle,
            10.8f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold);
        titleLabel.AutoSizeMode = LabelAutoSizeMode.None;
        titleLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        titleLabel.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;
        titleLabel.Bounds = new Rectangle(16, 6, maxTextWidth, 20);

        string subtitleText = string.IsNullOrWhiteSpace(_filmSubtitle) ? "Resmi Fragman" : _filmSubtitle;
        subtitleLabel = CineSeatTheme.CreateLabel(
            subtitleText,
            8.4f,
            CineSeatTheme.TextSecondary);
        subtitleLabel.AutoSizeMode = LabelAutoSizeMode.None;
        subtitleLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        subtitleLabel.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;
        subtitleLabel.Bounds = new Rectangle(16, 26, maxTextWidth, 16);

        expandButton = new ExpandToggleButton
        {
            Size = new Size(28, 28),
            Location = new Point(innerWidth - 72, (TopBarHeight - 28) / 2),
            Cursor = Cursors.Hand
        };
        expandButton.Click += (_, _) => ToggleExpand();

        var tip = new ToolTip();
        tip.SetToolTip(expandButton, "Büyüt / Küçült");
        FormClosed += (_, _) => tip.Dispose();

        bar.Controls.Add(titleLabel);
        bar.Controls.Add(subtitleLabel);
        bar.Controls.Add(expandButton);
        return bar;
    }

    private PanelControl BuildBottomBar(
        int innerWidth,
        out LabelControl statusLabel,
        out SimpleButton? youtubeButton)
    {
        var bar = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = BottomBarHeight,
            BorderStyle = BorderStyles.NoBorder
        };
        bar.Appearance.BackColor = Color.FromArgb(10, 14, 24);
        bar.Appearance.Options.UseBackColor = true;

        statusLabel = CineSeatTheme.CreateLabel(
            "● Fragman hazırlanıyor...",
            8.2f,
            CineSeatTheme.TextSecondary);
        statusLabel.AutoSizeMode = LabelAutoSizeMode.Horizontal;
        statusLabel.Location = new Point(16, 11);
        bar.Controls.Add(statusLabel);

        if (IsValidHttpUrl(_originalUrl))
        {
            youtubeButton = new SimpleButton { Text = "YouTube'da Aç" };
            CineSeatTheme.StyleSecondaryOutlineButton(youtubeButton, 8f, 8, 12, 26);
            youtubeButton.Location = new Point(innerWidth - youtubeButton.Width - 14, (BottomBarHeight - youtubeButton.Height) / 2);
            youtubeButton.Click += (_, _) => OpenInExternalBrowser();
            bar.Controls.Add(youtubeButton);
        }
        else
        {
            youtubeButton = null;
        }

        return bar;
    }

    private void LayoutChrome()
    {
        int innerWidth = Math.Max(200, Width - 2);
        int maxTextWidth = Math.Max(160, innerWidth - 96);

        _titleLabel.Bounds = new Rectangle(16, 6, maxTextWidth, 20);
        _subtitleLabel.Bounds = new Rectangle(16, 26, maxTextWidth, 16);
        _expandButton.Location = new Point(innerWidth - 72, (TopBarHeight - _expandButton.Height) / 2);

        if (_youtubeButton is not null)
        {
            _youtubeButton.Location = new Point(
                innerWidth - _youtubeButton.Width - 14,
                (BottomBarHeight - _youtubeButton.Height) / 2);
        }
    }

    private void ToggleExpand()
    {
        _isExpanded = !_isExpanded;
        _expandButton.IsExpanded = _isExpanded;

        MinimumSize = Size.Empty;
        MaximumSize = Size.Empty;

        Rectangle workingArea = Screen.FromRectangle(_referenceBounds).WorkingArea;

        Rectangle targetBounds;
        if (_isExpanded)
        {
            int targetW = Math.Max(_normalSize.Width + 120, workingArea.Width - 48);
            int targetH = Math.Max(_normalSize.Height + 80, workingArea.Height - 48);
            targetW = Math.Min(targetW, workingArea.Width - 24);
            targetH = Math.Min(targetH, workingArea.Height - 24);
            targetBounds = ComputeCenteredBounds(new Size(targetW, targetH), workingArea);
        }
        else
        {
            targetBounds = ComputeCenteredBounds(_normalSize, _referenceBounds);
        }

        SuspendLayout();
        Bounds = targetBounds;
        ResumeLayout(performLayout: true);
        PerformLayout();

        LayoutChrome();
        SyncVideoSurfaceBounds();
        RepositionFloatingCloseWindow();
        Invalidate(true);
    }

    private void SyncVideoSurfaceBounds()
    {
        if (_videoHost is null || _videoHost.IsDisposed)
        {
            return;
        }

        Size client = _videoHost.ClientSize;
        if (_webView is not null && !_webView.IsDisposed)
        {
            _webView.Bounds = new Rectangle(Point.Empty, client);
        }

        if (_fallbackCanvas is not null && !_fallbackCanvas.IsDisposed)
        {
            _fallbackCanvas.Bounds = new Rectangle(Point.Empty, client);
            _fallbackCanvas.Invalidate();
        }
    }

    private static Rectangle ComputeCenteredBounds(Size size, Rectangle container)
    {
        int x = container.Left + Math.Max(0, (container.Width - size.Width) / 2);
        int y = container.Top + Math.Max(0, (container.Height - size.Height) / 2);
        return new Rectangle(x, y, size.Width, size.Height);
    }

    // ------------------------------------------------------------------ Yüzen (×) Kapatma Penceresi

    private void ShowFloatingCloseWindow()
    {
        if (_closing || IsDisposed)
        {
            return;
        }

        DisposeFloatingCloseWindow();

        _floatingCloseWindow = new FloatingCloseWindow();
        _floatingCloseWindow.CloseRequested += (_, _) =>
        {
            if (!_closing && !IsDisposed)
            {
                Close();
            }
        };

        RepositionFloatingCloseWindow();
        _floatingCloseWindow.Show(this);
        RepositionFloatingCloseWindow();
    }

    private void RepositionFloatingCloseWindow()
    {
        if (_floatingCloseWindow is null || _floatingCloseWindow.IsDisposed || IsDisposed)
        {
            return;
        }

        int x = Right - _floatingCloseWindow.Width - 10;
        int y = Top + ((TopBarHeight - _floatingCloseWindow.Height) / 2) + 1;
        _floatingCloseWindow.Location = new Point(x, y);
    }

    private void DisposeFloatingCloseWindow()
    {
        if (_floatingCloseWindow is null)
        {
            return;
        }

        try
        {
            if (!_floatingCloseWindow.IsDisposed)
            {
                _floatingCloseWindow.Close();
                _floatingCloseWindow.Dispose();
            }
        }
        catch
        {
            // Temiz kapatma sırasında oluşan olası hatalar kullanıcıyı kesmez.
        }
        finally
        {
            _floatingCloseWindow = null;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
            new Rectangle(0, 0, Width - 1, Height - 1), 12);
        using var pen = new Pen(Color.FromArgb(40, 52, 76), 1f);
        e.Graphics.DrawPath(pen, path);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            Close();
            return true;
        }

        if (keyData == Keys.Space && (_webView is null || !_webView.Visible))
        {
            _fallbackCanvas.TogglePlayPause();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ------------------------------------------------------------------ Gerçek Video / Fallback Akışı

    private async Task TryStartRealVideoAsync()
    {
        bool hasLocalMp4 = !string.IsNullOrWhiteSpace(_localMp4Path) && File.Exists(_localMp4Path);
        bool hasYouTube = !string.IsNullOrWhiteSpace(_youTubeVideoId);

        if (!hasLocalMp4 && !hasYouTube)
        {
            ActivateCinematicFallback();
            return;
        }

        if (!IsWebView2RuntimeAvailable())
        {
            ActivateCinematicFallback();
            return;
        }

        try
        {
            string appDataRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CineSeat");
            string userDataFolder = Path.Combine(appDataRoot, "WebView2");
            string hostFolder = Path.Combine(appDataRoot, "TrailerHost");
            Directory.CreateDirectory(userDataFolder);
            Directory.CreateDirectory(hostFolder);

            CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: userDataFolder);

            if (_closing || IsDisposed)
            {
                return;
            }

            _webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.Black,
                Visible = false
            };

            _webView.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    Close();
                }
            };

            _videoHost.Controls.Add(_webView);
            await _webView.EnsureCoreWebView2Async(env);

            if (_closing || IsDisposed || _webView.CoreWebView2 is null)
            {
                return;
            }

            CoreWebView2 core = _webView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                hostFolder,
                CoreWebView2HostResourceAccessKind.Allow);

            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (!string.IsNullOrWhiteSpace(e.Uri))
                {
                    TryLaunchExternalUri(e.Uri);
                }
            };

            core.WebMessageReceived += (_, e) =>
            {
                if (_closing || IsDisposed)
                {
                    return;
                }

                string msg = e.TryGetWebMessageAsString();
                if (string.Equals(msg, "close", StringComparison.OrdinalIgnoreCase))
                {
                    Close();
                }
                else if (string.Equals(msg, "ready", StringComparison.OrdinalIgnoreCase))
                {
                    StopWatchdog();
                    ShowRealVideo(hasLocalMp4 ? "● Yerel Fragman (MP4)" : "● YouTube Fragman");
                }
                else if (string.Equals(msg, "error", StringComparison.OrdinalIgnoreCase))
                {
                    ActivateCinematicFallback();
                }
            };

            core.NavigationCompleted += (_, e) =>
            {
                if (_closing || IsDisposed)
                {
                    return;
                }

                if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    ActivateCinematicFallback();
                }
            };

            string htmlFile = Path.Combine(hostFolder, "player.html");
            if (hasLocalMp4)
            {
                string trailersDir = Path.GetDirectoryName(_localMp4Path!)!;
                string mp4FileName = Path.GetFileName(_localMp4Path!);
                core.SetVirtualHostNameToFolderMapping(
                    LocalTrailersHostName,
                    trailersDir,
                    CoreWebView2HostResourceAccessKind.Allow);

                string mp4Url = $"https://{LocalTrailersHostName}/{Uri.EscapeDataString(mp4FileName)}";
                await File.WriteAllTextAsync(htmlFile, BuildLocalVideoHtml(mp4Url));
                StartWatchdog(4500);
            }
            else
            {
                await File.WriteAllTextAsync(htmlFile, BuildYouTubeEmbedHtml(_youTubeVideoId!));
                StartWatchdog(6500);
            }

            if (_closing || IsDisposed)
            {
                return;
            }

            core.Navigate($"https://{VirtualHostName}/player.html?t={DateTime.UtcNow.Ticks}");
        }
        catch
        {
            ActivateCinematicFallback();
        }
    }

    private void StartWatchdog(int milliseconds)
    {
        StopWatchdog();
        _embedWatchdog = new System.Windows.Forms.Timer { Interval = milliseconds };
        _embedWatchdog.Tick += (_, _) =>
        {
            StopWatchdog();
            if (!_closing && !IsDisposed && (_webView is null || !_webView.Visible))
            {
                ActivateCinematicFallback();
            }
        };
        _embedWatchdog.Start();
    }

    private void StopWatchdog()
    {
        if (_embedWatchdog is null)
        {
            return;
        }

        _embedWatchdog.Stop();
        _embedWatchdog.Dispose();
        _embedWatchdog = null;
    }

    private void ShowRealVideo(string statusText)
    {
        if (_closing || IsDisposed || _fallbackActivated || _webView is null)
        {
            return;
        }

        _fallbackCanvas.StopPlayback();
        _fallbackCanvas.Visible = false;
        _webView.Visible = true;
        _webView.BringToFront();
        _modeStatusLabel.Text = statusText;
        _modeStatusLabel.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
        RepositionFloatingCloseWindow();
    }

    private void ActivateCinematicFallback()
    {
        if (_closing || IsDisposed)
        {
            return;
        }

        _fallbackActivated = true;
        StopWatchdog();
        DisposeWebViewSafely();

        _fallbackCanvas.Visible = true;
        _fallbackCanvas.BringToFront();
        _fallbackCanvas.StartPlayback();
        _modeStatusLabel.Text = "● Sinematik Fragman Önizleme";
        _modeStatusLabel.Appearance.ForeColor = CineSeatTheme.TextSecondary;
    }

    private static bool IsWebView2RuntimeAvailable()
    {
        try
        {
            return !string.IsNullOrWhiteSpace(CoreWebView2Environment.GetAvailableBrowserVersionString());
        }
        catch
        {
            return false;
        }
    }

    private static string BuildLocalVideoHtml(string mp4Url)
    {
        return $$"""
<!DOCTYPE html>
<html lang="tr">
<head>
<meta charset="utf-8" />
<style>
  html, body { margin: 0; padding: 0; width: 100%; height: 100%; background: #000; overflow: hidden; }
  video { width: 100%; height: 100%; object-fit: contain; background: #000; }
</style>
</head>
<body>
  <video id="v" src="{{mp4Url}}" autoplay controls playsinline></video>
  <script>
    const v = document.getElementById('v');
    v.addEventListener('loadeddata', () => window.chrome.webview.postMessage('ready'));
    v.addEventListener('error', () => window.chrome.webview.postMessage('error'));
    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') window.chrome.webview.postMessage('close');
    });
  </script>
</body>
</html>
""";
    }

    private static string BuildYouTubeEmbedHtml(string videoId)
    {
        string origin = $"https://{VirtualHostName}";
        string embedUrl =
            $"https://www.youtube-nocookie.com/embed/{videoId}?autoplay=1&rel=0&modestbranding=1&playsinline=1&fs=1&enablejsapi=1&origin={Uri.EscapeDataString(origin)}";

        return $$"""
<!DOCTYPE html>
<html lang="tr">
<head>
<meta charset="utf-8" />
<meta name="referrer" content="strict-origin-when-cross-origin" />
<style>
  html, body, iframe { margin: 0; padding: 0; width: 100%; height: 100%; border: 0; background: #000; overflow: hidden; }
</style>
</head>
<body>
  <iframe
    id="ytplayer"
    src="{{embedUrl}}"
    referrerpolicy="strict-origin-when-cross-origin"
    allow="autoplay; encrypted-media; picture-in-picture; fullscreen"
    allowfullscreen>
  </iframe>
  <script>
    let notified = false;
    function post(msg) {
      if (notified && (msg === 'ready' || msg === 'error')) return;
      if (msg === 'ready' || msg === 'error') notified = true;
      if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage(msg);
    }

    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') post('close');
    });

    const tag = document.createElement('script');
    tag.src = 'https://www.youtube.com/iframe_api';
    tag.onerror = () => post('error');
    document.head.appendChild(tag);

    window.onYouTubeIframeAPIReady = function () {
      try {
        new YT.Player('ytplayer', {
          events: {
            onReady: function (ev) {
              try { ev.target.playVideo(); } catch {}
              post('ready');
            },
            onError: function () {
              post('error');
            }
          }
        });
      } catch {
        post('error');
      }
    };
  </script>
</body>
</html>
""";
    }

    private void OpenInExternalBrowser()
    {
        TryLaunchExternalUri(_originalUrl);
    }

    private void TryLaunchExternalUri(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                this,
                $"Bağlantı tarayıcıda açılamadı:\n{ex.Message}",
                "CineSeat – Fragman",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void CleanupResources()
    {
        if (_closing)
        {
            DisposeFloatingCloseWindow();
            return;
        }

        _closing = true;
        StopWatchdog();
        _fallbackCanvas.StopPlayback();
        DisposeFloatingCloseWindow();
        DisposeWebViewSafely();
    }

    private void DisposeWebViewSafely()
    {
        if (_webView is null)
        {
            return;
        }

        try
        {
            _videoHost.Controls.Remove(_webView);
            _webView.Dispose();
        }
        catch
        {
            // Pencere kapatılırken veya fallback'e geçerken temizlik hataları kullanıcıyı kesmez.
        }
        finally
        {
            _webView = null;
        }
    }

    // ------------------------------------------------------------------ Yardımcılar

    private static string ResolveTrailerUrl(string filmTitle, string? trailerUrl)
    {
        if (IsValidHttpUrl(trailerUrl))
        {
            return trailerUrl!.Trim();
        }

        if (!string.IsNullOrWhiteSpace(filmTitle)
            && DefaultTrailerUrlByTitle.TryGetValue(filmTitle.Trim(), out string? mapped))
        {
            return mapped;
        }

        return string.Empty;
    }

    private static string? ResolveSlug(string filmTitle)
    {
        if (string.IsNullOrWhiteSpace(filmTitle))
        {
            return null;
        }

        return SlugByTitle.TryGetValue(filmTitle.Trim(), out string? slug) ? slug : null;
    }

    private static string? ResolveLocalMp4Path(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return null;
        }

        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Trailers", $"{slug}.mp4");
        return File.Exists(path) ? path : null;
    }

    private static bool IsValidHttpUrl(string? url)
    {
        return !string.IsNullOrWhiteSpace(url)
            && Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }

    internal static string? TryExtractYouTubeVideoId(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl)
            || !Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }

        string host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host[4..];
        }

        if (host.StartsWith("m.", StringComparison.Ordinal))
        {
            host = host[2..];
        }

        string? videoId = null;
        string[] segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (host == "youtu.be" && segments.Length >= 1)
        {
            videoId = segments[0];
        }
        else if (host is "youtube.com" or "youtube-nocookie.com")
        {
            if (segments.Length >= 2 && (segments[0].Equals("embed", StringComparison.OrdinalIgnoreCase)
                || segments[0].Equals("shorts", StringComparison.OrdinalIgnoreCase)
                || segments[0].Equals("live", StringComparison.OrdinalIgnoreCase)))
            {
                videoId = segments[1];
            }
            else if (segments.Length >= 1 && segments[0].Equals("watch", StringComparison.OrdinalIgnoreCase))
            {
                var query = HttpUtility.ParseQueryString(uri.Query);
                videoId = query["v"];
            }
        }

        if (string.IsNullOrWhiteSpace(videoId))
        {
            return null;
        }

        videoId = videoId.Trim();
        foreach (char c in videoId)
        {
            if (!char.IsLetterOrDigit(c) && c != '-' && c != '_')
            {
                return null;
            }
        }

        return videoId;
    }

    private static Bitmap LoadLocalPosterOrFallback(string filmTitle, string? filmSubtitle, string? slug, Size targetSize)
    {
        if (!string.IsNullOrWhiteSpace(slug))
        {
            string fullPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Posters", $"{slug}.jpg");
            if (File.Exists(fullPath))
            {
                try
                {
                    using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using Image raw = Image.FromStream(stream);
                    return new Bitmap(raw);
                }
                catch
                {
                    // Yerel dosya okunamazsa sinematik yedek görsel üretilir.
                }
            }
        }

        return FilmArtworkGenerator.RenderMovieScene(
            filmTitle,
            filmSubtitle,
            "Sinema",
            new Size(Math.Max(960, targetSize.Width), Math.Max(540, targetSize.Height)));
    }

    // ------------------------------------------------------------------ Yüzen 28x28 Yarı Saydam Kapatma (×) Penceresi

    private sealed class FloatingCloseWindow : Form
    {
        private bool _hovered;

        public event EventHandler? CloseRequested;

        public FloatingCloseWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Size = new Size(28, 28);
            MinimumSize = new Size(28, 28);
            MaximumSize = new Size(28, 28);
            BackColor = Color.FromArgb(16, 22, 36);
            Opacity = 0.88;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;

            using var circlePath = new GraphicsPath();
            circlePath.AddEllipse(0, 0, Width, Height);
            Region = new Region(circlePath);

            MouseEnter += (_, _) =>
            {
                _hovered = true;
                Opacity = 0.98;
                Invalidate();
            };
            MouseLeave += (_, _) =>
            {
                _hovered = false;
                Opacity = 0.88;
                Invalidate();
            };
            Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                CloseRequested?.Invoke(this, EventArgs.Empty);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var ring = new Rectangle(1, 1, Width - 3, Height - 3);
            Color fill = _hovered ? Color.FromArgb(30, 41, 62) : Color.FromArgb(18, 25, 40);
            Color stroke = _hovered ? CineSeatTheme.GoldPrimary : Color.FromArgb(235, 241, 245, 249);

            using (var fillBrush = new SolidBrush(fill))
            {
                g.FillEllipse(fillBrush, ring);
            }

            using (var borderPen = new Pen(stroke, 1.3f))
            {
                g.DrawEllipse(borderPen, ring);
            }

            using var xPen = new Pen(stroke, 1.75f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            float cx = Width / 2f;
            float cy = Height / 2f;
            const float arm = 4.6f;
            g.DrawLine(xPen, cx - arm, cy - arm, cx + arm, cy + arm);
            g.DrawLine(xPen, cx + arm, cy - arm, cx - arm, cy + arm);
        }
    }

    // ------------------------------------------------------------------ Büyüt / Küçült (⛶) Butonu

    private sealed class ExpandToggleButton : Control
    {
        private bool _hovered;
        private bool _isExpanded;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                _isExpanded = value;
                Invalidate();
            }
        }

        public ExpandToggleButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);

            BackColor = Color.FromArgb(10, 14, 24);
            MouseEnter += (_, _) =>
            {
                _hovered = true;
                Invalidate();
            };
            MouseLeave += (_, _) =>
            {
                _hovered = false;
                Invalidate();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var ring = new Rectangle(1, 1, Width - 3, Height - 3);
            Color fill = _hovered ? Color.FromArgb(210, 30, 41, 62) : Color.FromArgb(115, 24, 33, 52);
            Color stroke = _hovered ? CineSeatTheme.GoldPrimary : Color.FromArgb(220, 226, 232, 240);

            using (var fillBrush = new SolidBrush(fill))
            {
                g.FillEllipse(fillBrush, ring);
            }

            using (var borderPen = new Pen(Color.FromArgb(_hovered ? 220 : 120, stroke), 1.15f))
            {
                g.DrawEllipse(borderPen, ring);
            }

            using var pen = new Pen(stroke, 1.5f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };

            int l = 8;
            int t = 8;
            int r = Width - 9;
            int b = Height - 9;
            const int seg = 4;

            if (!_isExpanded)
            {
                // Köşe dışa dönük büyütme (⛶) çerçevesi
                g.DrawLine(pen, l, t, l + seg, t);
                g.DrawLine(pen, l, t, l, t + seg);

                g.DrawLine(pen, r, t, r - seg, t);
                g.DrawLine(pen, r, t, r, t + seg);

                g.DrawLine(pen, l, b, l + seg, b);
                g.DrawLine(pen, l, b, l, b - seg);

                g.DrawLine(pen, r, b, r - seg, b);
                g.DrawLine(pen, r, b, r, b - seg);
            }
            else
            {
                // İçe dönük küçültme (restore) çerçevesi
                g.DrawLine(pen, l + seg, t + seg, l, t + seg);
                g.DrawLine(pen, l + seg, t + seg, l + seg, t);

                g.DrawLine(pen, r - seg, t + seg, r, t + seg);
                g.DrawLine(pen, r - seg, t + seg, r - seg, t);

                g.DrawLine(pen, l + seg, b - seg, l, b - seg);
                g.DrawLine(pen, l + seg, b - seg, l + seg, b);

                g.DrawLine(pen, r - seg, b - seg, r, b - seg);
                g.DrawLine(pen, r - seg, b - seg, r - seg, b);
            }
        }
    }

    // ------------------------------------------------------------------ Sinematik Afiş Fallback Oynatıcısı

    private sealed class CinematicTrailerCanvas : Panel
    {
        private readonly Bitmap _artwork;
        private readonly string[] _subtitleCues;
        private readonly System.Windows.Forms.Timer _timer;

        private bool _isPlaying = true;
        private bool _isMuted;
        private bool _subtitlesEnabled = true;
        private bool _isDraggingSeek;
        private double _elapsedSeconds;
        private int _tickCount;

        private Rectangle _playPauseRect;
        private Rectangle _seekBarRect;
        private Rectangle _muteRect;
        private Rectangle _subtitleToggleRect;
        private Rectangle _controlBarRect;

        private bool _hoverPlayPause;
        private bool _hoverMute;
        private bool _hoverSubtitles;

        public CinematicTrailerCanvas(string filmTitle, string? filmSubtitle, Bitmap artwork)
        {
            _artwork = artwork;
            _subtitleCues = new[]
            {
                $"CİNESEAT SUNAR  •  {filmTitle.ToUpperInvariant()}",
                "Büyük perdede nefes kesen görsel ve ses deneyimi başlıyor...",
                "IMAX Laser ve Dolby Atmos salonlarında üstün görüntü kalitesi.",
                "Unutulmaz sahneler, yüksek dinamik aralık ve 360° çevresel ses.",
                $"{filmTitle} — Şimdi CineSeat salonlarında gösterimde."
            };

            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.Black;

            _timer = new System.Windows.Forms.Timer { Interval = 33 };
            _timer.Tick += OnAnimationTick;
            _timer.Start();

            UpdateHitTargets();
        }

        public void TogglePlayPause()
        {
            _isPlaying = !_isPlaying;
            Invalidate();
        }

        public void StartPlayback()
        {
            if (!_timer.Enabled)
            {
                _timer.Start();
            }
        }

        public void StopPlayback()
        {
            _timer.Stop();
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateHitTargets();
        }

        private void UpdateHitTargets()
        {
            int w = Math.Max(Width, 320);
            int h = Math.Max(Height, 180);

            const int barHeight = 46;
            _controlBarRect = new Rectangle(0, h - barHeight, w, barHeight);
            int cy = _controlBarRect.Top + (barHeight / 2);

            _playPauseRect = new Rectangle(14, cy - 14, 28, 28);

            int rightX = w - 14;
            _subtitleToggleRect = new Rectangle(rightX - 34, cy - 12, 34, 24);
            rightX = _subtitleToggleRect.Left - 8;

            _muteRect = new Rectangle(rightX - 44, cy - 12, 44, 24);
            rightX = _muteRect.Left - 12;

            int seekLeft = _playPauseRect.Right + 12;
            int seekRight = Math.Max(seekLeft + 80, rightX - 88);
            _seekBarRect = new Rectangle(seekLeft, cy - 10, seekRight - seekLeft, 20);
        }

        private void OnAnimationTick(object? sender, EventArgs e)
        {
            _tickCount++;
            if (_isPlaying && !_isDraggingSeek)
            {
                _elapsedSeconds += 0.033;
                if (_elapsedSeconds >= TrailerDurationSeconds)
                {
                    _elapsedSeconds = 0;
                }
            }

            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_isDraggingSeek)
            {
                SeekToPoint(e.X);
                return;
            }

            bool prevPlay = _hoverPlayPause;
            bool prevMute = _hoverMute;
            bool prevSub = _hoverSubtitles;

            _hoverPlayPause = _playPauseRect.Contains(e.Location);
            _hoverMute = _muteRect.Contains(e.Location);
            _hoverSubtitles = _subtitleToggleRect.Contains(e.Location);

            bool overInteractive = _hoverPlayPause || _hoverMute || _hoverSubtitles || _seekBarRect.Contains(e.Location);
            Cursor = overInteractive ? Cursors.Hand : Cursors.Default;

            if (prevPlay != _hoverPlayPause || prevMute != _hoverMute || prevSub != _hoverSubtitles)
            {
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverPlayPause = _hoverMute = _hoverSubtitles = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            if (_playPauseRect.Contains(e.Location))
            {
                TogglePlayPause();
                return;
            }

            if (_seekBarRect.Contains(e.Location))
            {
                _isDraggingSeek = true;
                SeekToPoint(e.X);
                return;
            }

            if (_muteRect.Contains(e.Location))
            {
                _isMuted = !_isMuted;
                Invalidate();
                return;
            }

            if (_subtitleToggleRect.Contains(e.Location))
            {
                _subtitlesEnabled = !_subtitlesEnabled;
                Invalidate();
                return;
            }

            if (!_controlBarRect.Contains(e.Location))
            {
                TogglePlayPause();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _isDraggingSeek = false;
        }

        private void SeekToPoint(int x)
        {
            if (_seekBarRect.Width <= 0)
            {
                return;
            }

            double ratio = Math.Clamp((double)(x - _seekBarRect.Left) / _seekBarRect.Width, 0.0, 1.0);
            _elapsedSeconds = ratio * TrailerDurationSeconds;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int w = Width;
            int h = Height;
            if (w <= 20 || h <= 20)
            {
                return;
            }

            g.Clear(Color.Black);
            DrawKenBurnsArtwork(g, w, h);
            DrawCinemaGradients(g, w, h);

            if (!_isPlaying)
            {
                DrawCenterPausedBadge(g, w, h);
            }

            if (_subtitlesEnabled)
            {
                DrawSubtitleBand(g, w);
            }

            DrawControlBar(g);
        }

        private void DrawKenBurnsArtwork(Graphics g, int w, int h)
        {
            double progress = (_elapsedSeconds % TrailerDurationSeconds) / TrailerDurationSeconds;
            double wave = 0.5 - (0.5 * Math.Cos(progress * Math.PI * 2.0));
            float zoom = 1.04f + (float)(wave * 0.14);
            float panX = (float)(Math.Sin(progress * Math.PI * 2.0) * 0.035);
            float panY = (float)((wave - 0.5) * 0.05);

            float targetRatio = (float)w / h;
            float imageRatio = (float)_artwork.Width / _artwork.Height;

            float baseCropW;
            float baseCropH;
            if (imageRatio > targetRatio)
            {
                baseCropH = _artwork.Height;
                baseCropW = baseCropH * targetRatio;
            }
            else
            {
                baseCropW = _artwork.Width;
                baseCropH = baseCropW / targetRatio;
            }

            float cropW = baseCropW / zoom;
            float cropH = baseCropH / zoom;

            float maxX = Math.Max(0f, _artwork.Width - cropW);
            float maxY = Math.Max(0f, _artwork.Height - cropH);

            float srcX = Math.Clamp((maxX * 0.5f) + (panX * _artwork.Width), 0f, maxX);
            float srcY = Math.Clamp((maxY * 0.28f) + (panY * _artwork.Height), 0f, maxY);

            using var attrs = new ImageAttributes();
            attrs.SetWrapMode(WrapMode.TileFlipXY);

            g.DrawImage(
                _artwork,
                new[]
                {
                    new PointF(0, 0),
                    new PointF(w, 0),
                    new PointF(0, h)
                },
                new RectangleF(srcX, srcY, cropW, cropH),
                GraphicsUnit.Pixel,
                attrs);
        }

        private static void DrawCinemaGradients(Graphics g, int w, int h)
        {
            int bottomH = Math.Min(135, h / 2);
            using var bottomGrad = new LinearGradientBrush(
                new Rectangle(0, h - bottomH, w, bottomH),
                Color.FromArgb(0, 6, 9, 16),
                Color.FromArgb(230, 6, 9, 16),
                LinearGradientMode.Vertical);
            g.FillRectangle(bottomGrad, 0, h - bottomH, w, bottomH);
        }

        private static void DrawCenterPausedBadge(Graphics g, int w, int h)
        {
            const int size = 60;
            var circle = new Rectangle((w - size) / 2, ((h - 36) - size) / 2, size, size);

            using (var fill = new SolidBrush(Color.FromArgb(175, 11, 15, 26)))
            {
                g.FillEllipse(fill, circle);
            }

            using (var border = new Pen(CineSeatTheme.GoldPrimary, 2f))
            {
                g.DrawEllipse(border, circle);
            }

            float cx = circle.Left + (circle.Width / 2f);
            float cy = circle.Top + (circle.Height / 2f);
            PointF[] triangle =
            {
                new PointF(cx - 7f, cy - 11f),
                new PointF(cx - 7f, cy + 11f),
                new PointF(cx + 12f, cy)
            };
            using var playBrush = new SolidBrush(CineSeatTheme.GoldPrimary);
            g.FillPolygon(playBrush, triangle);
        }

        private void DrawSubtitleBand(Graphics g, int w)
        {
            int cueIndex = (int)(_elapsedSeconds / (TrailerDurationSeconds / _subtitleCues.Length));
            cueIndex = Math.Clamp(cueIndex, 0, _subtitleCues.Length - 1);
            string cue = _subtitleCues[cueIndex];

            using Font subFont = CineSeatTheme.CreateFont(9.2f, FontStyle.Bold);
            SizeF textSize = g.MeasureString(cue, subFont, Math.Max(220, w - 96));

            int pillW = Math.Min(w - 48, (int)Math.Ceiling(textSize.Width) + 28);
            int pillH = (int)Math.Ceiling(textSize.Height) + 12;
            var pillRect = new Rectangle((w - pillW) / 2, _controlBarRect.Top - pillH - 10, pillW, pillH);

            using (GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(pillRect, 7))
            using (var bg = new SolidBrush(Color.FromArgb(182, 6, 9, 16)))
            using (var border = new Pen(Color.FromArgb(65, 245, 183, 0), 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            using var textBrush = new SolidBrush(Color.FromArgb(245, 248, 250, 252));
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString(cue, subFont, textBrush, pillRect, sf);
        }

        private void DrawControlBar(Graphics g)
        {
            using (var barBg = new SolidBrush(Color.FromArgb(185, 8, 12, 22)))
            {
                g.FillRectangle(barBg, _controlBarRect);
            }

            DrawPlayPauseButton(g);
            DrawSeekBar(g);

            string timeText = $"{FormatTime(_elapsedSeconds)} / {FormatTime(TrailerDurationSeconds)}";
            using (Font timeFont = CineSeatTheme.CreateFont(8.2f, FontStyle.Bold))
            using (var timeBrush = new SolidBrush(Color.FromArgb(210, 226, 232, 240)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                var timeRect = new Rectangle(_seekBarRect.Right + 6, _controlBarRect.Top, 82, _controlBarRect.Height);
                g.DrawString(timeText, timeFont, timeBrush, timeRect, sf);
            }

            DrawMuteAndAudioBars(g);
            DrawSubtitleToggleButton(g);
        }

        private void DrawPlayPauseButton(Graphics g)
        {
            Color fg = _hoverPlayPause ? CineSeatTheme.GoldPrimary : Color.FromArgb(241, 245, 249);
            using var brush = new SolidBrush(fg);

            float cx = _playPauseRect.Left + (_playPauseRect.Width / 2f);
            float cy = _playPauseRect.Top + (_playPauseRect.Height / 2f);

            if (_isPlaying)
            {
                g.FillRectangle(brush, cx - 5.5f, cy - 6.5f, 3.8f, 13f);
                g.FillRectangle(brush, cx + 1.7f, cy - 6.5f, 3.8f, 13f);
            }
            else
            {
                PointF[] tri =
                {
                    new PointF(cx - 4.5f, cy - 7f),
                    new PointF(cx - 4.5f, cy + 7f),
                    new PointF(cx + 7.5f, cy)
                };
                g.FillPolygon(brush, tri);
            }
        }

        private void DrawSeekBar(Graphics g)
        {
            int trackY = _seekBarRect.Top + (_seekBarRect.Height / 2) - 2;
            const int trackH = 4;
            var trackRect = new Rectangle(_seekBarRect.Left, trackY, _seekBarRect.Width, trackH);

            using (GraphicsPath trackPath = CineSeatTheme.CreateRoundedRectanglePath(trackRect, 2))
            using (var trackBrush = new SolidBrush(Color.FromArgb(95, 148, 163, 184)))
            {
                g.FillPath(trackBrush, trackPath);
            }

            double ratio = Math.Clamp(_elapsedSeconds / TrailerDurationSeconds, 0.0, 1.0);
            int filledW = Math.Max(4, (int)Math.Round(_seekBarRect.Width * ratio));
            var filledRect = new Rectangle(_seekBarRect.Left, trackY, filledW, trackH);

            using (GraphicsPath fillPath = CineSeatTheme.CreateRoundedRectanglePath(filledRect, 2))
            using (var fillBrush = new SolidBrush(CineSeatTheme.GoldPrimary))
            {
                g.FillPath(fillBrush, fillPath);
            }

            int knobX = _seekBarRect.Left + filledW;
            var knobRect = new Rectangle(knobX - 5, trackY - 3, 10, 10);
            using (var knobBrush = new SolidBrush(Color.White))
            using (var knobBorder = new Pen(CineSeatTheme.GoldPrimary, 1.5f))
            {
                g.FillEllipse(knobBrush, knobRect);
                g.DrawEllipse(knobBorder, knobRect);
            }
        }

        private void DrawMuteAndAudioBars(Graphics g)
        {
            using (GraphicsPath bgPath = CineSeatTheme.CreateRoundedRectanglePath(_muteRect, 6))
            using (var bg = new SolidBrush(_hoverMute ? Color.FromArgb(45, 58, 86) : Color.FromArgb(24, 32, 48)))
            {
                g.FillPath(bg, bgPath);
            }

            Color iconColor = _isMuted
                ? Color.FromArgb(148, 163, 184)
                : (_hoverMute ? CineSeatTheme.GoldPrimary : Color.FromArgb(241, 245, 249));

            int x = _muteRect.Left + 8;
            int cy = _muteRect.Top + (_muteRect.Height / 2);

            PointF[] speaker =
            {
                new PointF(x, cy - 3),
                new PointF(x + 3, cy - 3),
                new PointF(x + 7, cy - 6),
                new PointF(x + 7, cy + 6),
                new PointF(x + 3, cy + 3),
                new PointF(x, cy + 3)
            };
            using (var spkBrush = new SolidBrush(iconColor))
            {
                g.FillPolygon(spkBrush, speaker);
            }

            if (_isMuted)
            {
                using var mutePen = new Pen(Color.FromArgb(248, 113, 113), 1.6f);
                g.DrawLine(mutePen, x + 12, cy - 4, x + 20, cy + 4);
                g.DrawLine(mutePen, x + 20, cy - 4, x + 12, cy + 4);
                return;
            }

            using var barBrush = new SolidBrush(CineSeatTheme.GoldPrimary);
            for (int i = 0; i < 4; i++)
            {
                double phase = (_tickCount * 0.25) + (i * 1.35);
                int barH = _isPlaying
                    ? 4 + (int)Math.Round((Math.Sin(phase) * 0.5 + 0.5) * 9)
                    : 4;
                int bx = x + 11 + (i * 4);
                g.FillRectangle(barBrush, bx, cy + 6 - barH, 2.4f, barH);
            }
        }

        private void DrawSubtitleToggleButton(Graphics g)
        {
            Color bgColor = _subtitlesEnabled
                ? Color.FromArgb(52, 42, 20)
                : (_hoverSubtitles ? Color.FromArgb(34, 45, 68) : Color.FromArgb(24, 32, 48));
            Color borderColor = _subtitlesEnabled
                ? CineSeatTheme.GoldPrimary
                : Color.FromArgb(55, 68, 94);
            Color textColor = _subtitlesEnabled
                ? CineSeatTheme.GoldPrimary
                : Color.FromArgb(148, 163, 184);

            using (GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(_subtitleToggleRect, 6))
            using (var fill = new SolidBrush(bgColor))
            using (var border = new Pen(borderColor, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            using Font ccFont = CineSeatTheme.CreateFont(7.8f, FontStyle.Bold);
            using var brush = new SolidBrush(textColor);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("CC", ccFont, brush, _subtitleToggleRect, sf);
        }

        private static string FormatTime(double totalSeconds)
        {
            int secs = Math.Max(0, (int)Math.Floor(totalSeconds));
            return $"{secs / 60:00}:{secs % 60:00}";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                _artwork.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
