using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CineSeat.Application.DTOs;
using CineSeat.Domain.Enums;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Forms;

/// <summary>
/// Referans görseldeki tasarıma uygun, karartılmış arka plan üzerinde açılan
/// altın onay rozetli ve PNR kopyalama destekli bilet onay modal penceresi.
/// </summary>
public sealed class BookingConfirmationForm : XtraForm
{
    private static readonly Color CardFill = Color.FromArgb(15, 21, 35);
    private static readonly Color CardBorder = Color.FromArgb(42, 54, 78);
    private static readonly Color DividerColor = Color.FromArgb(28, 38, 58);

    private readonly string _pnrDisplay;
    private readonly SimpleButton _copyButton;

    private BookingConfirmationForm(
        string filmDisplayTitle,
        string hallName,
        string timeText,
        string ticketTypeDisplay,
        IReadOnlyList<TicketDto> tickets)
    {
        _pnrDisplay = tickets.Count == 1
            ? tickets[0].PnrCode
            : string.Join(", ", tickets.Select(t => t.PnrCode));

        string seatsText = string.Join(", ", tickets.Select(t => t.SeatCode));
        decimal totalPaid = tickets.Sum(t => t.FinalPrice);
        string totalText = CineSeatTheme.FormatPrice(totalPaid);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        KeyPreview = true;
        DoubleBuffered = true;
        Size = new Size(492, 578);
        MinimumSize = Size;
        MaximumSize = Size;
        BackColor = CardFill;

        CineSeatTheme.AttachRoundedRegion(this, 16);

        // Sağ üst köşe kapatma (×) butonu
        var closeBtn = new ModalCloseButton
        {
            Size = new Size(28, 28),
            Location = new Point(Width - 42, 14),
            Cursor = Cursors.Hand
        };
        closeBtn.Click += (_, _) => Close();
        Controls.Add(closeBtn);

        // Üstte altın onay (✓) rozeti
        var checkBadge = new GoldCheckBadge
        {
            Size = new Size(56, 56),
            Location = new Point((Width - 56) / 2, 22)
        };
        Controls.Add(checkBadge);

        // Başlık ve alt başlık
        var titleLabel = CineSeatTheme.CreateLabel(
            "Biletiniz Oluşturuldu",
            15.5f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            HorzAlignment.Center);
        titleLabel.AutoSizeMode = LabelAutoSizeMode.None;
        titleLabel.Bounds = new Rectangle(24, 86, Width - 48, 30);
        Controls.Add(titleLabel);

        var subLabel = CineSeatTheme.CreateLabel(
            "Koltuklarınız başarıyla rezerve edildi.",
            9f,
            CineSeatTheme.TextSecondary,
            FontStyle.Regular,
            HorzAlignment.Center);
        subLabel.AutoSizeMode = LabelAutoSizeMode.None;
        subLabel.Bounds = new Rectangle(24, 116, Width - 48, 20);
        Controls.Add(subLabel);

        // Altın çerçeveli PNR kutusu
        var pnrBox = new PnrHighlightPanel
        {
            Bounds = new Rectangle(28, 148, Width - 56, 114)
        };

        var pnrCaption = CineSeatTheme.CreateLabel(
            "PNR KODUNUZ",
            8.2f,
            CineSeatTheme.TextSecondary,
            FontStyle.Bold,
            HorzAlignment.Center);
        pnrCaption.AutoSizeMode = LabelAutoSizeMode.None;
        pnrCaption.BackColor = Color.Transparent;
        pnrCaption.Appearance.BackColor = Color.Transparent;
        pnrCaption.Appearance.Options.UseBackColor = true;
        pnrCaption.Bounds = new Rectangle(12, 12, pnrBox.Width - 24, 18);

        var pnrValue = CineSeatTheme.CreateLabel(
            _pnrDisplay,
            tickets.Count == 1 ? 18.5f : 12.5f,
            CineSeatTheme.GoldPrimary,
            FontStyle.Bold,
            HorzAlignment.Center);
        pnrValue.AutoSizeMode = LabelAutoSizeMode.None;
        pnrValue.BackColor = Color.Transparent;
        pnrValue.Appearance.BackColor = Color.Transparent;
        pnrValue.Appearance.Options.UseBackColor = true;
        pnrValue.Bounds = new Rectangle(12, 34, pnrBox.Width - 24, 34);

        _copyButton = new SimpleButton { Text = "Kopyala" };
        CineSeatTheme.StyleSecondaryOutlineButton(_copyButton, 8.5f, 8, 16, 28);
        _copyButton.Appearance.BackColor = Color.FromArgb(46, 39, 24);
        _copyButton.Appearance.BorderColor = Color.FromArgb(148, 112, 32);
        _copyButton.Appearance.ForeColor = CineSeatTheme.GoldPrimary;
        _copyButton.Location = new Point((pnrBox.Width - _copyButton.Width) / 2, 74);
        _copyButton.Click += OnCopyClicked;

        pnrBox.Controls.Add(pnrCaption);
        pnrBox.Controls.Add(pnrValue);
        pnrBox.Controls.Add(_copyButton);
        Controls.Add(pnrBox);

        // Bilet detay satırları
        int y = 278;
        int leftX = 32;
        int rowWidth = Width - 64;

        AddDetailRow("Film", filmDisplayTitle, CineSeatTheme.TextPrimary, leftX, ref y, rowWidth);
        AddDetailRow("Salon & Seans", $"{hallName} • {timeText}", CineSeatTheme.TextPrimary, leftX, ref y, rowWidth);
        AddDetailRow("Bilet Türü", ticketTypeDisplay, CineSeatTheme.TextPrimary, leftX, ref y, rowWidth);
        AddDetailRow("Koltuklar", seatsText, CineSeatTheme.GoldPrimary, leftX, ref y, rowWidth);

        y += 4;
        var divider = new PanelControl
        {
            Bounds = new Rectangle(leftX, y, rowWidth, 1),
            BorderStyle = BorderStyles.NoBorder
        };
        divider.Appearance.BackColor = DividerColor;
        divider.Appearance.Options.UseBackColor = true;
        Controls.Add(divider);
        y += 12;

        AddDetailRow("Ödenen Toplam", totalText, CineSeatTheme.GoldPrimary, leftX, ref y, rowWidth, valueFontSize: 11f);

        // Tek satır özet kutusu
        y += 8;
        string summaryLine = $"[{_pnrDisplay}] {filmDisplayTitle} | {hallName} ({timeText}) | Koltuk: {seatsText} | {ticketTypeDisplay} | {totalText}";
        var summaryBox = new PanelControl
        {
            Bounds = new Rectangle(28, y, Width - 56, 46),
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(10, 6, 10, 6)
        };
        summaryBox.Appearance.BackColor = Color.FromArgb(10, 14, 24);
        summaryBox.Appearance.Options.UseBackColor = true;
        summaryBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, summaryBox.Width - 1, summaryBox.Height - 1), 8);
            using var pen = new Pen(Color.FromArgb(30, 41, 59), 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(summaryBox, 8);

        var monoLabel = new LabelControl
        {
            Text = summaryLine,
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        monoLabel.Appearance.Font = new Font("Consolas", 7.8f, FontStyle.Regular);
        monoLabel.Appearance.ForeColor = Color.FromArgb(148, 163, 184);
        monoLabel.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        monoLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        monoLabel.Appearance.Options.UseFont = true;
        monoLabel.Appearance.Options.UseForeColor = true;
        monoLabel.Appearance.Options.UseTextOptions = true;
        summaryBox.Controls.Add(monoLabel);
        Controls.Add(summaryBox);

        // Ortada altın gradyan "Tamam" butonu
        var okButton = new GoldGradientButton("Tamam")
        {
            Size = new Size(124, 40),
            Location = new Point((Width - 124) / 2, Height - 56)
        };
        okButton.Click += (_, _) => Close();
        Controls.Add(okButton);
    }

    public static void ShowModal(
        IWin32Window? owner,
        string filmDisplayTitle,
        string hallName,
        string timeText,
        TicketType ticketType,
        IReadOnlyList<TicketDto> tickets)
    {
        string typeDisplay = ticketType == TicketType.Student
            ? "Öğrenci Bileti (%25 İndirim)"
            : "Tam Bilet";

        Form? ownerForm = owner as Form;
        if (ownerForm is null)
        {
            using var standalone = new BookingConfirmationForm(filmDisplayTitle, hallName, timeText, typeDisplay, tickets);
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

        using var modal = new BookingConfirmationForm(filmDisplayTitle, hallName, timeText, typeDisplay, tickets);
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

    private void AddDetailRow(
        string caption,
        string value,
        Color valueColor,
        int leftX,
        ref int y,
        int width,
        float valueFontSize = 9.2f)
    {
        var cap = CineSeatTheme.CreateLabel(caption, 8.8f, CineSeatTheme.TextMuted);
        cap.AutoSizeMode = LabelAutoSizeMode.None;
        cap.Bounds = new Rectangle(leftX, y, 126, 22);

        var val = CineSeatTheme.CreateLabel(value, valueFontSize, valueColor, FontStyle.Bold, HorzAlignment.Far);
        val.AutoSizeMode = LabelAutoSizeMode.None;
        val.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        val.Bounds = new Rectangle(leftX + 130, y, width - 130, 22);

        Controls.Add(cap);
        Controls.Add(val);
        y += 26;
    }

    private void OnCopyClicked(object? sender, EventArgs e)
    {
        try
        {
            Clipboard.SetText(_pnrDisplay);
            _copyButton.Text = "✓ Kopyalandı";
            var timer = new System.Windows.Forms.Timer { Interval = 1800 };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                timer.Dispose();
                if (!IsDisposed && !_copyButton.IsDisposed)
                {
                    _copyButton.Text = "Kopyala";
                }
            };
            timer.Start();
        }
        catch
        {
            // Pano erişimi engellendiyse akış bozulmaz.
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape || keyData == Keys.Enter)
        {
            Close();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
            new Rectangle(0, 0, Width - 1, Height - 1), 16);
        using var pen = new Pen(CardBorder, 1.1f);
        e.Graphics.DrawPath(pen, path);
    }

    private sealed class GoldCheckBadge : Control
    {
        public GoldCheckBadge()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint,
                true);
            BackColor = CardFill;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(CardFill);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(3, 3, Width - 7, Height - 7);
            using (var fill = new SolidBrush(Color.FromArgb(44, 34, 16)))
            {
                g.FillEllipse(fill, rect);
            }

            using (var ring = new Pen(CineSeatTheme.GoldPrimary, 2f))
            {
                g.DrawEllipse(ring, rect);
            }

            using var checkPen = new Pen(CineSeatTheme.GoldPrimary, 2.8f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLines(checkPen, new[]
            {
                new PointF(Width * 0.33f, Height * 0.51f),
                new PointF(Width * 0.45f, Height * 0.63f),
                new PointF(Width * 0.68f, Height * 0.38f)
            });
        }
    }

    private sealed class PnrHighlightPanel : Panel
    {
        public PnrHighlightPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(CardFill);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, 12);
            using (var grad = new LinearGradientBrush(
                rect,
                Color.FromArgb(52, 42, 22),
                Color.FromArgb(21, 29, 46),
                LinearGradientMode.Horizontal))
            {
                g.FillPath(grad, path);
            }

            using var border = new Pen(Color.FromArgb(148, 108, 26), 1.2f);
            g.DrawPath(border, path);
        }
    }

    private sealed class ModalCloseButton : Control
    {
        private bool _hovered;

        public ModalCloseButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint,
                true);
            BackColor = CardFill;
            MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
            MouseLeave += (_, _) => { _hovered = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(CardFill);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            Color fill = _hovered ? Color.FromArgb(36, 46, 70) : Color.FromArgb(24, 32, 50);
            Color fg = _hovered ? CineSeatTheme.GoldPrimary : Color.FromArgb(203, 213, 225);

            using (var b = new SolidBrush(fill))
            {
                g.FillEllipse(b, rect);
            }

            using (var p = new Pen(Color.FromArgb(52, 66, 94), 1f))
            {
                g.DrawEllipse(p, rect);
            }

            using var xPen = new Pen(fg, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float cx = Width / 2f;
            float cy = Height / 2f;
            const float arm = 4.2f;
            g.DrawLine(xPen, cx - arm, cy - arm, cx + arm, cy + arm);
            g.DrawLine(xPen, cx + arm, cy - arm, cx - arm, cy + arm);
        }
    }

    internal sealed class GoldGradientButton : Control
    {
        private bool _hovered;
        private bool _pressed;

        public GoldGradientButton(string text)
        {
            Text = text;
            Cursor = Cursors.Hand;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);

            MouseEnter += (_, _) => { _hovered = true; Invalidate(); };
            MouseLeave += (_, _) => { _hovered = false; _pressed = false; Invalidate(); };
            MouseDown += (_, _) => { _pressed = true; Invalidate(); };
            MouseUp += (_, _) => { _pressed = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent?.BackColor ?? CardFill);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            int radius = Math.Min(Height / 2, 22);
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(rect, radius);

            Color left = _pressed
                ? Color.FromArgb(217, 152, 10)
                : (_hovered ? Color.FromArgb(253, 216, 53) : Color.FromArgb(250, 204, 21));
            Color right = _pressed
                ? Color.FromArgb(194, 110, 6)
                : (_hovered ? Color.FromArgb(245, 158, 11) : Color.FromArgb(234, 140, 12));

            using (var grad = new LinearGradientBrush(rect, left, right, LinearGradientMode.Horizontal))
            {
                g.FillPath(grad, path);
            }

            using Font font = CineSeatTheme.CreateFont(9.8f, FontStyle.Bold);
            using var brush = new SolidBrush(Color.FromArgb(11, 15, 26));
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString(Text, font, brush, rect, sf);
        }
    }
}
