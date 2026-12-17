using System;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.LookAndFeel;
using DevExpress.UserSkins;
using DevExpress.XtraEditors;

namespace CineSeat.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        BonusSkins.Register();
        WindowsFormsSettings.ForceDirectXPaint();
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXICompact);

        // Geçici başlangıç formu — ana sayfa tasarımı sonraki adımda kurulacaktır.
        using var startupForm = new XtraForm
        {
            Text = "CineSeat – Sinema Bilet Satış ve Koltuk Takip Sistemi",
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(1280, 760)
        };

        System.Windows.Forms.Application.Run(startupForm);
    }
}
