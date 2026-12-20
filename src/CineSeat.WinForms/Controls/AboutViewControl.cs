using System.Drawing.Drawing2D;
using CineSeat.WinForms.Theme;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace CineSeat.WinForms.Controls;

public sealed class AboutViewControl : XtraUserControl
{
    private readonly ScrollablePage _page = new();

    public AboutViewControl()
    {
        Dock = DockStyle.Fill;
        BackColor = CineSeatTheme.BackgroundPrimary;

        var container = new PanelControl
        {
            BorderStyle = BorderStyles.NoBorder,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = Padding.Empty,
            Padding = new Padding(28, 20, 28, 12)
        };
        container.Appearance.BackColor = CineSeatTheme.BackgroundPrimary;
        container.Appearance.Options.UseBackColor = true;

        var stack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.BackgroundPrimary
        };
        stack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));

        stack.AddAutoRow(BuildHeroCard(), new Padding(0, 0, 0, 18));
        stack.AddAutoRow(BuildTechStackCard(), new Padding(0, 0, 0, 18));
        stack.AddAutoRow(BuildArchitectureCard(), new Padding(0, 0, 0, 18));
        stack.AddAutoRow(BuildFeaturesCard());

        container.Controls.Add(stack);
        _page.AddRow(container);
        _page.ClampScrollHeight(16);
        Controls.Add(_page);
    }

    private static PanelControl CreateSectionCard(out TablePanel stack)
    {
        var card = new PanelControl
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(24, 20, 24, 20)
        };
        card.Appearance.BackColor = CineSeatTheme.SurfaceCard;
        card.Appearance.Options.UseBackColor = true;
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = CineSeatTheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, card.Width - 1, card.Height - 1), 14);
            using var pen = new Pen(CineSeatTheme.BorderSubtle, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        CineSeatTheme.AttachRoundedRegion(card, 14);

        stack = new TablePanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = CineSeatTheme.SurfaceCard
        };
        stack.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 1f));
        card.Controls.Add(stack);
        return card;
    }

    private static PanelControl BuildHeroCard()
    {
        PanelControl card = CreateSectionCard(out TablePanel stack);

        PanelControl courseChip = CineSeatTheme.CreateChip(
            "Fırat Üniversitesi  •  YMH219 Nesne Tabanlı Programlama",
            "Fırat Üniversitesi  •  YMH219 Nesne Tabanlı Programlama",
            CineSeatTheme.GoldPrimary,
            CineSeatTheme.GoldBorder,
            CineSeatTheme.GoldSoftFill,
            9f,
            FontStyle.Bold);
        courseChip.Anchor = AnchorStyles.Left;

        LabelControl title = CineSeatTheme.CreateLabel(
            "<b><color=#FFFFFF>Cine</color><color=#F5B700>Seat</color> <color=#FFFFFF>– Sinema Bilet Satış ve Koltuk Takip Sistemi</color></b>",
            18f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            wrap: true,
            html: true);
        title.Dock = DockStyle.Fill;

        LabelControl summary = CineSeatTheme.CreateLabel(
            "CineSeat, sinema izleyicilerinin vizyondaki filmleri keşfetmesi, salon ve seans saatlerini incelemesi, "
            + "60 koltuklu etkileşimli salon haritası üzerinden Standart veya VIP koltuk seçmesi, Tam / Öğrenci (%25 indirimli) "
            + "tarifeleriyle güvenli biçimde bilet satın alması ve PNR koduyla biletlerini takip etmesi için geliştirilmiş modern bir masaüstü uygulamasıdır.",
            9.5f,
            CineSeatTheme.TextSecondary,
            wrap: true);
        summary.Dock = DockStyle.Fill;

        stack.AddAutoRow(courseChip, new Padding(0, 0, 0, 12));
        stack.AddAutoRow(title, new Padding(0, 0, 0, 10));
        stack.AddAutoRow(summary);
        return card;
    }

    private static PanelControl BuildTechStackCard()
    {
        PanelControl card = CreateSectionCard(out TablePanel stack);

        LabelControl heading = CineSeatTheme.CreateLabel(
            "<color=#F5B700>★</color>  <b><color=#FFFFFF>Teknoloji Yığını</color></b>",
            13f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            html: true);
        stack.AddAutoRow(heading, new Padding(0, 0, 0, 14));

        var chips = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            BackColor = CineSeatTheme.SurfaceCard,
            Anchor = AnchorStyles.Left
        };

        string[] technologies =
        {
            ".NET 10",
            "C# / OOP & SOLID",
            "DevExpress WinForms 26.1.7",
            "Entity Framework Core 10",
            "SQLite",
            "xUnit Test Altyapısı"
        };

        foreach (string tech in technologies)
        {
            PanelControl chip = CineSeatTheme.CreateChip(
                tech,
                tech,
                CineSeatTheme.TextPrimary,
                CineSeatTheme.BorderSubtle,
                CineSeatTheme.SurfaceElevated,
                9f,
                FontStyle.Bold);
            chip.Margin = new Padding(0, 0, 10, 10);
            chips.Controls.Add(chip);
        }

        stack.AddAutoRow(chips);
        return card;
    }

    private static PanelControl BuildArchitectureCard()
    {
        PanelControl card = CreateSectionCard(out TablePanel stack);

        LabelControl heading = CineSeatTheme.CreateLabel(
            "<color=#F5B700>★</color>  <b><color=#FFFFFF>Katmanlı Mimari (4 + 1)</color></b>",
            13f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            html: true);
        stack.AddAutoRow(heading, new Padding(0, 0, 0, 12));

        (string Layer, string Description)[] layers =
        {
            ("CineSeat.Domain", "Saf C# çekirdek katmanı: BaseEntity, 6 varlık (Film, Hall, Seat, Customer, Screening, Ticket), merkezi %25 öğrenci indirimi kuralları ve özel istisnalar."),
            ("CineSeat.Application", "İş mantığı katmanı: Repository/UnitOfWork arayüzleri, DTO'lar ve FilmService, ScreeningService, BookingService servisleri."),
            ("CineSeat.Infrastructure", "Veri erişim katmanı: SQLite + EF Core 10 bağlamı, transaction yönetimi, filtrelenmiş unique booking kısıtı ve örnek veri yükleyici (DatabaseSeeder)."),
            ("CineSeat.WinForms", "Sunum katmanı: Koyu lacivert ve altın sarısı temalı, yüksek DPI uyumlu gerçek DevExpress WinForms masaüstü arayüzü."),
            ("CineSeat.Tests", "Doğrulama katmanı: Domain kuralları, bellek içi uygulama servisleri ve gerçek SQLite kısıtları için 20 xUnit testi.")
        };

        for (int i = 0; i < layers.Length; i++)
        {
            (string layer, string description) = layers[i];
            LabelControl row = CineSeatTheme.CreateLabel(
                $"<b><color=#F5B700>{layer}</color></b>  <color=#CBD5E1>— {description}</color>",
                9.5f,
                CineSeatTheme.TextPrimary,
                wrap: true,
                html: true);
            row.Dock = DockStyle.Fill;
            stack.AddAutoRow(row, new Padding(0, 0, 0, i < layers.Length - 1 ? 8 : 0));
        }

        return card;
    }

    private static PanelControl BuildFeaturesCard()
    {
        PanelControl card = CreateSectionCard(out TablePanel stack);

        LabelControl heading = CineSeatTheme.CreateLabel(
            "<color=#F5B700>★</color>  <b><color=#FFFFFF>Temel Özellikler</color></b>",
            13f,
            CineSeatTheme.TextPrimary,
            FontStyle.Bold,
            html: true);
        stack.AddAutoRow(heading, new Padding(0, 0, 0, 12));

        string[] features =
        {
            "60 Koltuklu Salon Haritası: A–D Standart (40 koltuk) ve E–F VIP (20 koltuk), 5–6 koridor ayrımı ve anlık boş/dolu takibi.",
            "Tam & Öğrenci Fiyatlandırması: Tüm para hesaplarında decimal hassasiyeti, salon çarpanı (x1.00 – x1.40) ve merkezi %25 öğrenci indirimi.",
            "Güvenli PNR Üretimi: Her bilet için benzersiz CS-XXXXXX PNR kodu, e-posta veya PNR ile sorgulama ve bilet iptali.",
            "Çift Satış Engeli: Hem Domain kuralı hem de SQLite filtrelenmiş unique index + UnitOfWork transaction korumasıyla aynı seans/koltuğun iki kez satılması engellenir."
        };

        for (int i = 0; i < features.Length; i++)
        {
            string feature = features[i];
            LabelControl item = CineSeatTheme.CreateLabel(
                $"<color=#F5B700>• </color><color=#CBD5E1>{feature}</color>",
                9.5f,
                CineSeatTheme.TextPrimary,
                wrap: true,
                html: true);
            item.Dock = DockStyle.Fill;
            stack.AddAutoRow(item, new Padding(0, 0, 0, i < features.Length - 1 ? 8 : 0));
        }

        return card;
    }
}
