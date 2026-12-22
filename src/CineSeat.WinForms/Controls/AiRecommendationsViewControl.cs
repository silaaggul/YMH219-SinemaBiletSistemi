using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

/// <summary>
/// Tek akışlı, sohbet balonu + gömülü kompakt film önerisi satırlarına sahip
/// Gemini AI Film Asistanı ekranı.
/// </summary>
public sealed class AiRecommendationsViewControl : XtraUserControl
{
    private static readonly Color PageBg = CineSeatTheme.BackgroundPrimary;
    private static readonly Color SurfaceBg = Color.FromArgb(14, 20, 34);
    private static readonly Color AiBubbleBg = Color.FromArgb(18, 26, 44);
    private static readonly Color AiBubbleBorder = Color.FromArgb(38, 52, 80);
    private static readonly Color UserBubbleBg = Color.FromArgb(46, 36, 18);
    private static readonly Color UserBubbleBorder = Color.FromArgb(160, 118, 28);
    private static readonly Color FilmRowBg = Color.FromArgb(13, 19, 33);
    private static readonly Color FilmRowBorder = Color.FromArgb(34, 46, 72);
    private static readonly Color InputBg = Color.FromArgb(17, 24, 39);
    private static readonly Color InputBorder = Color.FromArgb(44, 58, 84);

    private static readonly string[] QuickPrompts =
    {
        "Üzgün hissediyorum",
        "Arkadaşlarla gülmek istiyoruz, 2 saati geçmesin",
        "Bilim kurgu ve düşündürücü bir film öner",
        "Romantik bir akşam için ne izlesem?",
        "Güçlü bir Türk filmi önerir misin?"
    };

    private readonly ScopedServiceRunner _runner;
    private readonly List<ChatTurnDto> _conversationHistory = new();
    private readonly List<Bitmap> _disposableBitmaps = new();

    private readonly Panel _chatScrollHost;
    private readonly Panel _chatStreamPanel;
    private readonly TextEdit _messageEdit = new();
    private readonly SimpleButton _sendButton;
    private readonly PanelControl _statusPill;
    private readonly LabelControl _statusLabel;
    private readonly LabelControl _modeHintLabel;

    private ChatMessageRow? _thinkingRow;
    private bool _isBusy;
    private bool _initialized;

    public event EventHandler<int>? FilmSelected;

    public AiRecommendationsViewControl(ScopedServiceRunner runner)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));

        AutoScaleMode = AutoScaleMode.Dpi;
        Dock = DockStyle.Fill;
        BackColor = PageBg;

        PanelControl topBar = BuildHeaderBar(out _statusPill, out _statusLabel, out _modeHintLabel);
        PanelControl bottomComposer = BuildBottomComposer(out _sendButton);

        _chatScrollHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = PageBg
        };

        _chatStreamPanel = new Panel
        {
            Location = new Point(0, 0),
            Width = 920,
            Height = 20,
            BackColor = PageBg
        };
        _chatScrollHost.Controls.Add(_chatStreamPanel);
        _chatScrollHost.SizeChanged += (_, _) => LayoutChatStream();

        Controls.Add(_chatScrollHost);
        Controls.Add(bottomComposer);
        Controls.Add(topBar);
    }

    public async Task InitializeAsync()
    {
        string provider = await _runner.RunAsync<IFilmRecommendationService, string>(
            service => service.DetectActiveProviderAsync());
        UpdateStatusPill(provider);

        if (!_initialized)
        {
            _initialized = true;
            const string welcome =
                "Selam! Ruh halini, sevdiğin bir filmi veya kiminle geleceğini yaz; vizyondaki CineSeat filmlerinden sana en uygun olanları seçeyim.";
            _conversationHistory.Add(new ChatTurnDto("model", welcome));
            AddChatRow(isUser: false, welcome, Array.Empty<FilmRecommendationItemDto>());
        }
    }

    // ------------------------------------------------------------------ Üst Başlık

    private PanelControl BuildHeaderBar(
        out PanelControl statusPill,
        out LabelControl statusLabel,
        out LabelControl hintLabel)
    {
        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(26, 14, 26, 14)
        };
        header.Appearance.BackColor = SurfaceBg;
        header.Appearance.Options.UseBackColor = true;
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(26, 36, 56), 1f);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = SurfaceBg,
            Margin = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var leftStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = SurfaceBg,
            Margin = Padding.Empty
        };
        leftStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var title = CineSeatTheme.CreateLabel("AI Film Asistanı", 15f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        hintLabel = CineSeatTheme.CreateLabel(
            "Doğal dilde sohbet ederek vizyondaki en uygun filmi keşfedin.",
            8.6f,
            CineSeatTheme.TextSecondary,
            wrap: true);
        hintLabel.Dock = DockStyle.Fill;
        hintLabel.Margin = new Padding(0, 2, 16, 0);

        AddAutoRow(leftStack, title);
        AddAutoRow(leftStack, hintLabel);

        statusPill = CreateStatusPill(out statusLabel);
        statusPill.Anchor = AnchorStyles.Right;
        statusPill.Margin = new Padding(12, 4, 0, 4);

        row.Controls.Add(leftStack, 0, 0);
        row.Controls.Add(statusPill, 1, 0);
        header.Controls.Add(row);
        return header;
    }

    private static PanelControl CreateStatusPill(out LabelControl label)
    {
        var pill = new PanelControl
        {
            Size = new Size(130, 30),
            BorderStyle = BorderStyles.NoBorder
        };
        pill.Appearance.BackColor = Color.FromArgb(40, 31, 16);
        pill.Appearance.Options.UseBackColor = true;

        LabelControl lbl = CineSeatTheme.CreateLabel(
            "● Yedek Mod",
            8.4f,
            CineSeatTheme.GoldPrimary,
            FontStyle.Bold,
            HorzAlignment.Center);
        lbl.AutoSizeMode = LabelAutoSizeMode.None;
        lbl.Dock = DockStyle.Fill;
        pill.Controls.Add(lbl);
        label = lbl;

        pill.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, pill.Width - 1, pill.Height - 1), pill.Height / 2);
            using var pen = new Pen(Color.FromArgb(145, lbl.Appearance.ForeColor), 1.15f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(pill, 15);
        return pill;
    }

    private void UpdateStatusPill(string activeProvider, string? hintText = null)
    {
        string text;
        Color fg;
        Color bg;
        string defaultHint;

        if (string.Equals(activeProvider, "Gemini", StringComparison.OrdinalIgnoreCase))
        {
            text = "● Gemini Bağlı";
            fg = Color.FromArgb(74, 222, 128);
            bg = Color.FromArgb(14, 40, 28);
            defaultHint = "Google Gemini API aktif — katalog tabanlı sohbet hazır.";
        }
        else if (string.Equals(activeProvider, "Ollama", StringComparison.OrdinalIgnoreCase))
        {
            text = "● Ollama Yerel";
            fg = CineSeatTheme.GoldPrimary;
            bg = Color.FromArgb(40, 31, 16);
            defaultHint = "Yerel Ollama AI modeli aktif — katalog tabanlı sohbet hazır.";
        }
        else
        {
            text = "● Bağlantı Yok";
            fg = Color.FromArgb(248, 113, 113);
            bg = Color.FromArgb(46, 20, 26);
            defaultHint = "Gemini veya Ollama sunucusuna erişilemiyor.";
        }

        _statusLabel.Text = text;
        _statusLabel.Appearance.ForeColor = fg;
        _statusPill.Appearance.BackColor = bg;

        using Font font = CineSeatTheme.CreateFont(8.4f, FontStyle.Bold);
        Size measured = TextRenderer.MeasureText(text, font);
        int width = Math.Max(130, measured.Width + 32);
        int height = Math.Max(30, measured.Height + 12);
        _statusPill.Size = new Size(width, height);
        _statusPill.Invalidate();

        _modeHintLabel.Text = !string.IsNullOrWhiteSpace(hintText) ? hintText : defaultHint;
    }

    // ------------------------------------------------------------------ Alt Mesaj Barı

    private PanelControl BuildBottomComposer(out SimpleButton sendButton)
    {
        var bar = new PanelControl
        {
            Dock = DockStyle.Bottom,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(26, 12, 32, 16)
        };
        bar.Appearance.BackColor = SurfaceBg;
        bar.Appearance.Options.UseBackColor = true;
        bar.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(26, 36, 56), 1f);
            e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0);
        };

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = SurfaceBg,
            Margin = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        // Hızlı soru çipleri
        var chipsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = SurfaceBg,
            Margin = new Padding(0, 0, 0, 10)
        };

        foreach (string prompt in QuickPrompts)
        {
            var chip = new SimpleButton
            {
                Text = prompt,
                Margin = new Padding(0, 0, 8, 6)
            };
            CineSeatTheme.StyleSecondaryOutlineButton(chip, 8.2f, 14, 13, 30);

            string captured = prompt;
            chip.Click += async (_, _) => await SendUserPromptAsync(captured);
            chipsFlow.Controls.Add(chip);
        }

        AddAutoRow(stack, chipsFlow);

        // Mesaj giriş kutusu + kesilmeyen Gönder butonu
        var inputRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = SurfaceBg,
            Margin = Padding.Empty
        };
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128f));
        inputRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 48f));

        var inputWrapper = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Height = 46,
            MinimumSize = new Size(0, 46),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(14, 3, 14, 3),
            Margin = new Padding(0, 0, 12, 0)
        };
        inputWrapper.Appearance.BackColor = InputBg;
        inputWrapper.Appearance.Options.UseBackColor = true;

        bool focused = false;
        inputWrapper.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, inputWrapper.Width - 1, inputWrapper.Height - 1), 12);
            using var pen = new Pen(focused ? CineSeatTheme.GoldPrimary : InputBorder, focused ? 1.3f : 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(inputWrapper, 12);

        _messageEdit.AutoSize = false;
        _messageEdit.Properties.AutoHeight = false;
        _messageEdit.Height = 38;
        _messageEdit.MinimumSize = new Size(0, 38);
        _messageEdit.Dock = DockStyle.Fill;
        _messageEdit.BorderStyle = BorderStyles.NoBorder;
        _messageEdit.Properties.NullValuePrompt = "Örn: Arkadaşlarla gülmek istiyoruz, 2 saati geçmesin...";
        _messageEdit.Properties.NullValuePromptShowForEmptyValue = true;
        _messageEdit.Properties.Appearance.BackColor = InputBg;
        _messageEdit.Properties.Appearance.ForeColor = CineSeatTheme.TextPrimary;
        _messageEdit.Properties.Appearance.Font = CineSeatTheme.CreateFont(9.8f);
        _messageEdit.Properties.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _messageEdit.Properties.Appearance.Options.UseBackColor = true;
        _messageEdit.Properties.Appearance.Options.UseForeColor = true;
        _messageEdit.Properties.Appearance.Options.UseFont = true;
        _messageEdit.Properties.Appearance.Options.UseTextOptions = true;
        _messageEdit.Enter += (_, _) => { focused = true; inputWrapper.Invalidate(); };
        _messageEdit.Leave += (_, _) => { focused = false; inputWrapper.Invalidate(); };
        _messageEdit.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !_isBusy)
            {
                e.SuppressKeyPress = true;
                await SendCurrentInputAsync();
            }
        };
        inputWrapper.Controls.Add(_messageEdit);

        sendButton = new SimpleButton
        {
            Text = "Gönder  ›",
            Dock = DockStyle.Fill,
            Margin = Padding.Empty
        };
        CineSeatTheme.StylePrimaryGoldButton(sendButton, 9.6f, 12, 18, 46);
        sendButton.Dock = DockStyle.Fill;
        sendButton.Click += async (_, _) => await SendCurrentInputAsync();

        inputRow.Controls.Add(inputWrapper, 0, 0);
        inputRow.Controls.Add(sendButton, 1, 0);
        AddAutoRow(stack, inputRow);

        bar.Controls.Add(stack);
        return bar;
    }

    // ------------------------------------------------------------------ Sohbet Akışı

    private async Task SendCurrentInputAsync()
    {
        string text = _messageEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _messageEdit.Text = string.Empty;
        await SendUserPromptAsync(text);
    }

    private async Task SendUserPromptAsync(string prompt)
    {
        if (_isBusy || string.IsNullOrWhiteSpace(prompt))
        {
            return;
        }

        string trimmed = prompt.Trim();
        _isBusy = true;
        _sendButton.Enabled = false;
        _messageEdit.Enabled = false;

        _conversationHistory.Add(new ChatTurnDto("user", trimmed));
        AddChatRow(isUser: true, trimmed, Array.Empty<FilmRecommendationItemDto>());
        ShowThinkingIndicator();

        try
        {
            List<ChatTurnDto> snapshot = _conversationHistory.ToList();
            FilmRecommendationResponseDto response =
                await _runner.RunAsync<IFilmRecommendationService, FilmRecommendationResponseDto>(
                    service => service.ChatAsync(snapshot));

            if (IsDisposed)
            {
                return;
            }

            RemoveThinkingIndicator();
            UpdateStatusPill(response.ActiveProvider, response.StatusMessage);

            string replyText = SanitizeForDisplay(response.AssistantReply);
            if (string.IsNullOrWhiteSpace(replyText))
            {
                replyText = response.Recommendations.Count > 0
                    ? "İsteğine göre vizyondaki katalogdan en uygun filmleri seçtim:"
                    : "Nasıl bir film izlemek istediğini yazarsan vizyondaki filmlerden önerebilirim.";
            }

            _conversationHistory.Add(new ChatTurnDto("model", replyText));
            AddChatRow(isUser: false, replyText, response.Recommendations);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
            {
                RemoveThinkingIndicator();
                AddChatRow(
                    isUser: false,
                    $"Şu an yanıt üretilirken bir hata oluştu ({ex.Message}). Tekrar deneyebilirsin.",
                    Array.Empty<FilmRecommendationItemDto>());
            }
        }
        finally
        {
            _isBusy = false;
            if (!IsDisposed)
            {
                _sendButton.Enabled = true;
                _messageEdit.Enabled = true;
                _messageEdit.Focus();
            }
        }
    }

    private void AddChatRow(bool isUser, string text, IReadOnlyList<FilmRecommendationItemDto> recommendations, bool isThinking = false)
    {
        var row = new ChatMessageRow(
            isUser,
            text,
            recommendations,
            bmp => _disposableBitmaps.Add(bmp),
            filmId => FilmSelected?.Invoke(this, filmId),
            isThinking);

        if (isThinking)
        {
            _thinkingRow = row;
        }

        _chatStreamPanel.Controls.Add(row);
        LayoutChatStream();
        ScrollToNewest();
    }

    private void ShowThinkingIndicator()
    {
        RemoveThinkingIndicator();
        AddChatRow(isUser: false, "Düşünüyor...", Array.Empty<FilmRecommendationItemDto>(), isThinking: true);
    }

    private void RemoveThinkingIndicator()
    {
        if (_thinkingRow is null)
        {
            return;
        }

        _chatStreamPanel.Controls.Remove(_thinkingRow);
        _thinkingRow.Dispose();
        _thinkingRow = null;
        LayoutChatStream();
    }

    private void LayoutChatStream()
    {
        if (_chatScrollHost is null || _chatStreamPanel is null || IsDisposed)
        {
            return;
        }

        int viewportW = Math.Max(_chatScrollHost.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 12, 540);
        int streamW = Math.Min(viewportW - 36, 980);
        int leftX = Math.Max(18, (viewportW - streamW) / 2);

        _chatStreamPanel.SuspendLayout();
        _chatStreamPanel.Width = streamW;

        int y = 20;
        foreach (Control ctrl in _chatStreamPanel.Controls)
        {
            if (ctrl is ChatMessageRow row)
            {
                row.ArrangeForWidth(streamW);
                row.Location = new Point(0, y);
                y += row.Height + 18;
            }
        }

        _chatStreamPanel.Height = Math.Max(y + 12, 80);
        _chatStreamPanel.Location = new Point(leftX, _chatScrollHost.AutoScrollPosition.Y);
        _chatStreamPanel.ResumeLayout(performLayout: true);
        _chatScrollHost.AutoScrollMinSize = new Size(0, _chatStreamPanel.Height + 20);
    }

    private void ScrollToNewest()
    {
        if (_chatStreamPanel.Controls.Count == 0)
        {
            return;
        }

        Control last = _chatStreamPanel.Controls[_chatStreamPanel.Controls.Count - 1];
        _chatScrollHost.ScrollControlIntoView(last);
    }

    private static string SanitizeForDisplay(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string cleaned = text;
        string[] promptArtifacts =
        {
            "Samimi Türkçe sohbet yanıtı.",
            "Samimi Türkçe sohbet yanıtı",
            "Tek satırlık kısa Türkçe gerekçe.",
            "Tek satırlık kısa Türkçe gerekçe",
            "Samimi 1-2 cümlelik Türkçe yanıt.",
            "<kısa doğal Türkçe yanıt>",
            "İşte önerim!",
            "İşte önerim:",
            "İşte önerilerim!",
            "İşte önerilerim:"
        };

        foreach (string artifact in promptArtifacts)
        {
            cleaned = cleaned.Replace(artifact, string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        cleaned = Regex.Replace(cleaned, @"(?im)^.*?\b(film\s*_?\s*id|match\s*_?\s*score|recommendations)\s*[:=].*$", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)\bfilm\s*_?\s*id\s*[:=]\s*""?\d+""?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)\bmatch\s*_?\s*score\s*[:=]\s*""?\d+""?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)özür dilerim[^.!?\n]*veritaban[^.!?\n]*[.!?]?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)veritabanımızda\s+film\s+önerileri\s+yapabilmem[^.!?\n]*[.!?]?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)bu filmler genellikle[^.!?\n]*[.!?]?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)bu film(?:ler)? genellikle[^.!?\n]*[.!?]?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"\*\*(.*?)\*\*", "$1", RegexOptions.Singleline);
        cleaned = Regex.Replace(cleaned, @"__(.*?)__", "$1", RegexOptions.Singleline);
        cleaned = cleaned.Replace("**", string.Empty, StringComparison.Ordinal);
        cleaned = cleaned.Replace("__", string.Empty, StringComparison.Ordinal);
        cleaned = cleaned.Replace("`", string.Empty, StringComparison.Ordinal);
        cleaned = Regex.Replace(cleaned, @"[\{\}\[\]]", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?m)^\s*[-•*,:;]+\s*$", string.Empty);
        cleaned = Regex.Replace(cleaned, @"\n{3,}", "\n\n");
        return cleaned.Trim().Trim('"', ',', ';').Trim();
    }

    private static void AddAutoRow(TableLayoutPanel table, Control control)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control, 0, row);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (Bitmap bmp in _disposableBitmaps)
            {
                bmp.Dispose();
            }

            _disposableBitmaps.Clear();
        }

        base.Dispose(disposing);
    }

    // ------------------------------------------------------------------ Tek Satırlık Akıcı Sohbet Balonu (+ Gömülü Film Önerileri)

    private sealed class ChatMessageRow : Panel
    {
        private readonly bool _isUser;
        private readonly bool _isThinking;
        private readonly string _text;
        private readonly AiAvatarDot? _avatar;
        private readonly PanelControl _bubble;
        private readonly LabelControl _textLabel;
        private readonly List<InlineFilmSuggestionRow> _filmRows = new();

        public ChatMessageRow(
            bool isUser,
            string text,
            IReadOnlyList<FilmRecommendationItemDto> recommendations,
            Action<Bitmap>? trackBitmap,
            Action<int>? onFilmSelected,
            bool isThinking = false)
        {
            _isUser = isUser;
            _isThinking = isThinking;
            _text = text;

            BackColor = PageBg;
            DoubleBuffered = true;

            if (!isUser)
            {
                _avatar = new AiAvatarDot { Size = new Size(34, 34) };
                Controls.Add(_avatar);
            }

            _bubble = new PanelControl
            {
                BorderStyle = BorderStyles.NoBorder,
                Padding = new Padding(16, 12, 16, 12)
            };
            _bubble.Appearance.BackColor = isUser ? UserBubbleBg : AiBubbleBg;
            _bubble.Appearance.Options.UseBackColor = true;
            _bubble.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                    new Rectangle(0, 0, _bubble.Width - 1, _bubble.Height - 1), 14);
                using var pen = new Pen(isUser ? UserBubbleBorder : AiBubbleBorder, 1.1f);
                e.Graphics.DrawPath(pen, path);
            };
            CineSeatTheme.AttachRoundedRegion(_bubble, 14);

            _textLabel = CineSeatTheme.CreateLabel(
                text,
                9.5f,
                isThinking ? CineSeatTheme.GoldPrimary : CineSeatTheme.TextPrimary,
                isThinking ? FontStyle.Italic : FontStyle.Regular,
                wrap: true);
            _textLabel.AutoSizeMode = LabelAutoSizeMode.None;
            _bubble.Controls.Add(_textLabel);

            if (!isUser && recommendations.Count > 0)
            {
                foreach (FilmRecommendationItemDto rec in recommendations.Take(3))
                {
                    var filmRow = new InlineFilmSuggestionRow(rec, trackBitmap, onFilmSelected);
                    _filmRows.Add(filmRow);
                    _bubble.Controls.Add(filmRow);
                }
            }

            Controls.Add(_bubble);
        }

        public void ArrangeForWidth(int rowWidth)
        {
            Width = rowWidth;
            int padX = 16;
            int padY = 12;

            using Font font = CineSeatTheme.CreateFont(9.5f, _isThinking ? FontStyle.Italic : FontStyle.Regular);

            if (_isUser)
            {
                int maxBubbleW = (int)(rowWidth * 0.66f);
                Size measured = TextRenderer.MeasureText(
                    _text,
                    font,
                    new Size(Math.Max(140, maxBubbleW - (padX * 2) - 4), 800),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

                int bubbleW = Math.Clamp(measured.Width + (padX * 2) + 8, 96, maxBubbleW);
                int textH = Math.Max(22, measured.Height + 4);
                int bubbleH = textH + (padY * 2);

                _textLabel.Bounds = new Rectangle(padX, padY, bubbleW - (padX * 2), textH);
                _bubble.Bounds = new Rectangle(Math.Max(0, rowWidth - bubbleW), 0, bubbleW, bubbleH);
                Height = bubbleH;
                return;
            }

            if (_avatar is not null)
            {
                _avatar.Location = new Point(0, 4);
            }

            int bubbleLeft = 46;
            int availableW = Math.Max(320, rowWidth - bubbleLeft);
            int maxAiBubbleW = _filmRows.Count > 0 ? availableW : (int)(availableW * 0.82f);

            Size aiMeasured = TextRenderer.MeasureText(
                _text,
                font,
                new Size(Math.Max(180, maxAiBubbleW - (padX * 2) - 4), 800),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

            int aiBubbleW = _filmRows.Count > 0
                ? maxAiBubbleW
                : Math.Clamp(aiMeasured.Width + (padX * 2) + 8, 120, maxAiBubbleW);

            int innerW = aiBubbleW - (padX * 2);
            int aiTextH = Math.Max(22, aiMeasured.Height + 4);
            _textLabel.Bounds = new Rectangle(padX, padY, innerW, aiTextH);

            int cursorY = padY + aiTextH;
            if (_filmRows.Count > 0)
            {
                cursorY += 12;
                foreach (InlineFilmSuggestionRow filmRow in _filmRows)
                {
                    filmRow.ArrangeForWidth(innerW);
                    filmRow.Location = new Point(padX, cursorY);
                    cursorY += filmRow.Height + 8;
                }

                cursorY -= 8;
            }

            int aiBubbleH = cursorY + padY;
            _bubble.Bounds = new Rectangle(bubbleLeft, 0, aiBubbleW, aiBubbleH);
            Height = Math.Max(aiBubbleH, 40);
        }
    }

    private sealed class InlineFilmSuggestionRow : PanelControl
    {
        private readonly MiniThumb _thumb;
        private readonly LabelControl _titleLabel;
        private readonly LabelControl _metaLabel;
        private readonly LabelControl _reasonLabel;
        private readonly SimpleButton _actionButton;

        public InlineFilmSuggestionRow(
            FilmRecommendationItemDto item,
            Action<Bitmap>? trackBitmap,
            Action<int>? onFilmSelected)
        {
            BorderStyle = BorderStyles.NoBorder;
            Appearance.BackColor = FilmRowBg;
            Appearance.Options.UseBackColor = true;

            Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                    new Rectangle(0, 0, Width - 1, Height - 1), 10);
                using var pen = new Pen(FilmRowBorder, 1f);
                e.Graphics.DrawPath(pen, path);
            };
            CineSeatTheme.AttachRoundedRegion(this, 10);

            var summary = new FilmSummaryDto(
                item.FilmId,
                item.FilmTitle,
                item.FilmSubtitle,
                item.Genres,
                2024,
                120,
                item.FormattedDuration,
                item.ImdbRating,
                item.PosterPath,
                false,
                item.PrimaryHallName);
            Bitmap bmp = CineSeatTheme.LoadFilmPoster(summary, isBackdrop: false);
            trackBitmap?.Invoke(bmp);

            _thumb = new MiniThumb(bmp) { Size = new Size(52, 74) };

            string fullTitle = string.IsNullOrWhiteSpace(item.FilmSubtitle)
                ? item.FilmTitle
                : $"{item.FilmTitle}: {item.FilmSubtitle}";

            _titleLabel = CineSeatTheme.CreateLabel(
                fullTitle,
                10.4f,
                Color.White,
                FontStyle.Bold);
            _titleLabel.AutoSizeMode = LabelAutoSizeMode.None;
            _titleLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            _titleLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
            _titleLabel.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;

            _metaLabel = CineSeatTheme.CreateLabel(
                $"<color=#F5B700>★ {item.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture)}</color>   <color=#CBD5E1>•  {item.FormattedDuration}</color>   <color=#94A3B8>•  %{item.MatchScore} Uyum</color>",
                9.6f,
                CineSeatTheme.TextPrimary,
                FontStyle.Bold,
                html: true);
            _metaLabel.AutoSizeMode = LabelAutoSizeMode.None;
            _metaLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            _metaLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
            _metaLabel.Appearance.TextOptions.WordWrap = WordWrap.NoWrap;

            string dbFacts = $"{item.Genres}  •  {item.PrimaryHallName}";

            _reasonLabel = CineSeatTheme.CreateLabel(
                dbFacts,
                9.0f,
                Color.FromArgb(203, 213, 225),
                wrap: true);
            _reasonLabel.AutoSizeMode = LabelAutoSizeMode.None;
            _reasonLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;

            _actionButton = new SimpleButton { Text = "Seansları Gör / Bilet Al  ›" };
            CineSeatTheme.StylePrimaryGoldButton(_actionButton, 8.8f, 9, 14, 38);
            int capturedId = item.FilmId;
            _actionButton.Click += (_, _) => onFilmSelected?.Invoke(capturedId);

            Controls.Add(_thumb);
            Controls.Add(_titleLabel);
            Controls.Add(_metaLabel);
            Controls.Add(_reasonLabel);
            Controls.Add(_actionButton);
        }

        public void ArrangeForWidth(int width)
        {
            Width = width;
            int pad = 12;
            int btnW = _actionButton.Width;
            int textLeft = pad + _thumb.Width + 14;
            int textW = Math.Max(140, width - textLeft - btnW - (pad * 2));

            int titleH = 26;
            int metaH = 26;

            using Font rf = CineSeatTheme.CreateFont(9.0f);
            Size reasonMeasured = TextRenderer.MeasureText(
                _reasonLabel.Text,
                rf,
                new Size(textW, 90),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

            int reasonH = Math.Clamp(reasonMeasured.Height + 6, 24, 52);
            int rowH = Math.Max(104, pad + titleH + 2 + metaH + 4 + reasonH + pad);
            Height = rowH;

            _thumb.Location = new Point(pad, (rowH - _thumb.Height) / 2);
            _titleLabel.Bounds = new Rectangle(textLeft, pad, textW, titleH);
            _metaLabel.Bounds = new Rectangle(textLeft, _titleLabel.Bottom + 2, textW, metaH);
            _reasonLabel.Bounds = new Rectangle(textLeft, _metaLabel.Bottom + 4, textW, reasonH);
            _actionButton.Location = new Point(width - btnW - pad, (rowH - _actionButton.Height) / 2);
        }
    }

    private sealed class AiAvatarDot : Panel
    {
        public AiAvatarDot()
        {
            DoubleBuffered = true;
            BackColor = PageBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PageBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var fill = new SolidBrush(Color.FromArgb(46, 36, 16)))
            {
                g.FillEllipse(fill, rect);
            }

            using (var ring = new Pen(CineSeatTheme.GoldPrimary, 1.5f))
            {
                g.DrawEllipse(ring, rect);
            }

            using Font f = CineSeatTheme.CreateFont(8.4f, FontStyle.Bold);
            using var brush = new SolidBrush(CineSeatTheme.GoldPrimary);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("AI", f, brush, rect, sf);
        }
    }

    private sealed class MiniThumb : Control
    {
        private readonly Bitmap _image;

        public MiniThumb(Bitmap image)
        {
            _image = image;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint,
                true);
            BackColor = FilmRowBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 6);
            g.SetClip(path);

            float targetRatio = (float)Width / Height;
            float imgRatio = (float)_image.Width / _image.Height;
            Rectangle src = imgRatio > targetRatio
                ? new Rectangle((_image.Width - (int)(_image.Height * targetRatio)) / 2, 0, (int)(_image.Height * targetRatio), _image.Height)
                : new Rectangle(0, 0, _image.Width, (int)(_image.Width / targetRatio));
            g.DrawImage(_image, rect, src, GraphicsUnit.Pixel);

            g.ResetClip();
            using var pen = new Pen(Color.FromArgb(45, 58, 84), 1f);
            g.DrawPath(pen, path);
        }
    }
}
