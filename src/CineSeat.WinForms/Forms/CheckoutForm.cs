using CineSeat.WinForms.Controls;
using CineSeat.WinForms.Theme;
using DevExpress.Utils;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;

namespace CineSeat.WinForms.Forms;

/// <summary>Müşteri bilgilerini toplayan ve satın alma onayı isteyen küçük pencere.</summary>
public sealed class CheckoutForm : XtraForm
{
    private readonly TextEdit _nameEdit = new();
    private readonly TextEdit _emailEdit = new();
    private readonly TextEdit _phoneEdit = new();

    public string CustomerName => _nameEdit.Text.Trim();

    public string CustomerEmail => _emailEdit.Text.Trim();

    public string CustomerPhone => _phoneEdit.Text.Trim();

    public CheckoutForm(string summaryText, string totalText)
    {
        Text = "CineSeat – Ödeme ve Müşteri Bilgileri";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(480, 560);
        Padding = new Padding(28, 22, 28, 22);

        var layout = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        layout.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        LabelControl title = CineSeatTheme.CreateLabel("Müşteri Bilgileri", 15f, CineSeatTheme.TextPrimary, FontStyle.Bold);
        layout.AddAutoRow(title);

        LabelControl summary = CineSeatTheme.CreateLabel(summaryText, 9.5f, CineSeatTheme.TextSecondary, wrap: true);
        summary.Dock = DockStyle.Fill;
        layout.AddAutoRow(summary, new Padding(0, 10, 0, 0));

        LabelControl total = CineSeatTheme.CreateLabel(
            $"<color=#94A3B8>Toplam Tutar:</color>  <b><color=#F5B700>{totalText}</color></b>",
            12f,
            CineSeatTheme.TextPrimary,
            html: true);
        layout.AddAutoRow(total, new Padding(0, 10, 0, 6));

        AddField(layout, "Ad Soyad", _nameEdit, "Örn: Sıla Akgül");
        AddField(layout, "E-posta", _emailEdit, "ornek@firat.edu.tr");
        AddField(layout, "Telefon", _phoneEdit, "05XX XXX XX XX");

        LabelControl note = CineSeatTheme.CreateLabel(
            "Bu aşamada gerçek bir ödeme alınmaz; bilet kaydı oluşturulur ve PNR kodunuz gösterilir.",
            8.5f,
            CineSeatTheme.TextMuted,
            FontStyle.Italic,
            wrap: true);
        note.Dock = DockStyle.Fill;
        layout.AddAutoRow(note, new Padding(0, 16, 0, 0));

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Fill,
            WrapContents = false
        };

        var confirmButton = new SimpleButton { Text = "Satın Al", Margin = new Padding(10, 0, 0, 0) };
        CineSeatTheme.StylePrimaryGoldButton(confirmButton, 10f, 18, 28, 40);
        confirmButton.Click += OnConfirmClicked;

        var cancelButton = new SimpleButton { Text = "Vazgeç", Margin = new Padding(0) };
        CineSeatTheme.StyleSecondaryOutlineButton(cancelButton, 10f, 18, 24, 40);
        cancelButton.Click += (_, _) => DialogResult = DialogResult.Cancel;

        buttons.Controls.Add(confirmButton);
        buttons.Controls.Add(cancelButton);
        layout.AddAutoRow(buttons, new Padding(0, 20, 0, 0));

        Controls.Add(layout);
        AcceptButton = confirmButton;
        CancelButton = cancelButton;
    }

    private static void AddField(TablePanel layout, string caption, TextEdit edit, string prompt)
    {
        LabelControl label = CineSeatTheme.CreateLabel(caption, 9f, CineSeatTheme.TextSecondary, FontStyle.Bold);
        layout.AddAutoRow(label, new Padding(0, 12, 0, 4));

        edit.Dock = DockStyle.Fill;
        edit.Properties.NullValuePrompt = prompt;
        edit.Properties.NullValuePromptShowForEmptyValue = true;
        edit.Properties.Appearance.Font = CineSeatTheme.CreateFont(10.5f);
        edit.Properties.Appearance.Options.UseFont = true;
        layout.AddAutoRow(edit);
    }

    private void OnConfirmClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CustomerName)
            || string.IsNullOrWhiteSpace(CustomerEmail)
            || string.IsNullOrWhiteSpace(CustomerPhone))
        {
            XtraMessageBox.Show(
                this,
                "Lütfen ad soyad, e-posta ve telefon alanlarını doldurun.",
                "CineSeat – Eksik Bilgi",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        DialogResult = DialogResult.OK;
    }
}
