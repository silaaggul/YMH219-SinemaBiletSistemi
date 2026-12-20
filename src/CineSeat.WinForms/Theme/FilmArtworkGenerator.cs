using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace CineSeat.WinForms.Theme;

/// <summary>
/// Yerel afiş dosyası bulunmadığında veya başlangıç afişlerini üretirken
/// her filme özel, yüksek çözünürlüklü sinematik sahne illüstrasyonu çizer.
/// </summary>
public static class FilmArtworkGenerator
{
    private static readonly (string FileName, string Title, string? Subtitle, string Genres)[] SeedCatalog =
    {
        ("dune-part-two.jpg", "Dune", "Part Two", "Bilim Kurgu / Epik"),
        ("the-dark-knight.jpg", "The Dark Knight", null, "Aksiyon / Suç / Dram"),
        ("inception.jpg", "Inception", null, "Bilim Kurgu / Gerilim"),
        ("interstellar.jpg", "Interstellar", null, "Bilim Kurgu / Dram"),
        ("oppenheimer.jpg", "Oppenheimer", null, "Biyografi / Tarih / Dram"),
        ("avatar-way-of-water.jpg", "Avatar", "The Way of Water", "Bilim Kurgu / Macera"),
        ("inside-out-2.jpg", "Ters Yüz 2", "Inside Out 2", "Animasyon / Aile / Komedi"),
        ("the-batman.jpg", "The Batman", null, "Suç / Gizem / Aksiyon"),
        ("ayla.jpg", "Ayla", null, "Türk Filmi / Dram / Tarih"),
        ("gora.jpg", "G.O.R.A.", null, "Türk Filmi / Komedi / Bilim Kurgu"),
        ("kis-uykusu.jpg", "Kış Uykusu", null, "Türk Filmi / Dram"),
        ("spider-man-across-spider-verse.jpg", "Örümcek-Adam", "Örümcek Evrenine Geçiş", "Animasyon / Aksiyon / Macera"),
        ("la-la-land.jpg", "La La Land", null, "Müzikal / Romantik / Dram"),
        ("how-to-lose-a-guy.jpg", "1 Erkeği 10 Günde Nasıl Kaybedersin", "How to Lose a Guy in 10 Days", "Romantik / Komedi")
    };

    public static void EnsurePosterFilesExist(string postersDirectory)
    {
        if (string.IsNullOrWhiteSpace(postersDirectory))
        {
            return;
        }

        Directory.CreateDirectory(postersDirectory);

        foreach ((string fileName, string title, string? subtitle, string genres) in SeedCatalog)
        {
            string fullPath = Path.Combine(postersDirectory, fileName);
            if (File.Exists(fullPath))
            {
                continue;
            }

            using Bitmap artwork = RenderMovieScene(title, subtitle, genres, new Size(960, 560));
            SaveJpeg(artwork, fullPath, quality: 90L);
        }
    }

    public static Bitmap RenderMovieScene(string title, string? subtitle, string genres, Size size)
    {
        int w = Math.Max(size.Width, 320);
        int h = Math.Max(size.Height, 200);

        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        bmp.SetResolution(96f, 96f);

        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        string key = $"{title} {subtitle} {genres}".ToLowerInvariant();

        if (key.Contains("ters yüz") || key.Contains("inside out"))
        {
            DrawInsideOutScene(g, w, h);
        }
        else if (key.Contains("interstellar"))
        {
            DrawInterstellarScene(g, w, h);
        }
        else if (key.Contains("dune"))
        {
            DrawDuneScene(g, w, h);
        }
        else if (key.Contains("oppenheimer"))
        {
            DrawOppenheimerScene(g, w, h);
        }
        else if (key.Contains("dark knight"))
        {
            DrawDarkKnightScene(g, w, h);
        }
        else if (key.Contains("inception"))
        {
            DrawInceptionScene(g, w, h);
        }
        else if (key.Contains("avatar"))
        {
            DrawAvatarScene(g, w, h);
        }
        else if (key.Contains("batman"))
        {
            DrawTheBatmanScene(g, w, h);
        }
        else if (key.Contains("örümcek") || key.Contains("spider"))
        {
            DrawSpiderVerseScene(g, w, h);
        }
        else if (key.Contains("la la land"))
        {
            DrawLaLaLandScene(g, w, h);
        }
        else if (key.Contains("ayla"))
        {
            DrawAylaScene(g, w, h);
        }
        else if (key.Contains("g.o.r.a") || key.Contains("gora"))
        {
            DrawGoraScene(g, w, h);
        }
        else if (key.Contains("kış uykusu") || key.Contains("kis uykusu"))
        {
            DrawKisUykusuScene(g, w, h);
        }
        else if (key.Contains("10 günde") || key.Contains("how to lose"))
        {
            DrawRomanticCityScene(g, w, h);
        }
        else
        {
            DrawGenericCinemaScene(g, w, h, key);
        }

        // Sinematik vinyet
        DrawSoftVignette(g, w, h);
        return bmp;
    }

    private static void DrawInsideOutScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(24, 16, 56), Color.FromArgb(58, 22, 78), 35f);

        // Parlayan anı küreleri (pembe, turuncu, mavi, mor, yeşil)
        DrawRadialGlow(g, w * 0.84f, h * 0.24f, w * 0.34f, Color.FromArgb(190, 244, 114, 182));
        DrawRadialGlow(g, w * 0.62f, h * 0.36f, w * 0.36f, Color.FromArgb(230, 249, 115, 22));
        DrawRadialGlow(g, w * 0.66f, h * 0.78f, w * 0.32f, Color.FromArgb(230, 56, 189, 248));
        DrawRadialGlow(g, w * 0.88f, h * 0.68f, w * 0.28f, Color.FromArgb(215, 168, 85, 247));
        DrawRadialGlow(g, w * 0.45f, h * 0.66f, w * 0.24f, Color.FromArgb(175, 52, 211, 153));

        // Karakterleri çağrıştıran stilize parlak duygu küreleri ve göz parıltıları
        DrawMemoryOrb(g, w * 0.63f, h * 0.37f, h * 0.26f, Color.FromArgb(251, 146, 60), Color.FromArgb(194, 65, 12));
        DrawExpressiveEyes(g, w * 0.63f, h * 0.33f, h * 0.068f, Color.FromArgb(22, 163, 74));

        DrawMemoryOrb(g, w * 0.68f, h * 0.77f, h * 0.22f, Color.FromArgb(56, 189, 248), Color.FromArgb(29, 78, 216));
        DrawExpressiveEyes(g, w * 0.68f, h * 0.76f, h * 0.062f, Color.FromArgb(37, 99, 235));

        DrawMemoryOrb(g, w * 0.87f, h * 0.62f, h * 0.20f, Color.FromArgb(192, 132, 252), Color.FromArgb(107, 33, 168));
        DrawExpressiveEyes(g, w * 0.86f, h * 0.59f, h * 0.052f, Color.FromArgb(126, 34, 206));

        DrawMemoryOrb(g, w * 0.48f, h * 0.57f, h * 0.17f, Color.FromArgb(45, 212, 191), Color.FromArgb(15, 118, 110));
        DrawExpressiveEyes(g, w * 0.48f, h * 0.56f, h * 0.045f, Color.FromArgb(13, 148, 136));

        // Arka plan küçük anı kürecikleri
        var rng = new Random(2024);
        Color[] orbPalette =
        {
            Color.FromArgb(250, 204, 21),
            Color.FromArgb(56, 189, 248),
            Color.FromArgb(249, 115, 22),
            Color.FromArgb(192, 132, 252),
            Color.FromArgb(244, 114, 182)
        };
        for (int i = 0; i < 24; i++)
        {
            float ox = (float)(rng.NextDouble() * w);
            float oy = (float)(rng.NextDouble() * h);
            float r = rng.Next(8, 26);
            Color c = orbPalette[i % orbPalette.Length];
            DrawRadialGlow(g, ox, oy, r * 1.8f, Color.FromArgb(110, c));
        }
    }

    private static void DrawMemoryOrb(Graphics g, float cx, float cy, float radius, Color light, Color dark)
    {
        var rect = new RectangleF(cx - radius, cy - radius, radius * 2, radius * 2);
        using var path = new GraphicsPath();
        path.AddEllipse(rect);
        using var pgb = new PathGradientBrush(path)
        {
            CenterPoint = new PointF(cx - radius * 0.25f, cy - radius * 0.28f),
            CenterColor = light,
            SurroundColors = new[] { dark }
        };
        g.FillEllipse(pgb, rect);
    }

    private static void DrawExpressiveEyes(Graphics g, float cx, float cy, float eyeRadius, Color irisColor)
    {
        float offset = eyeRadius * 1.18f;
        foreach (float dx in new[] { -offset, offset })
        {
            float ex = cx + dx;
            using var white = new SolidBrush(Color.FromArgb(248, 250, 252));
            using var iris = new SolidBrush(irisColor);
            using var pupil = new SolidBrush(Color.FromArgb(15, 23, 42));
            using var glint = new SolidBrush(Color.White);

            g.FillEllipse(white, ex - eyeRadius, cy - eyeRadius, eyeRadius * 2, eyeRadius * 2);
            float ir = eyeRadius * 0.62f;
            g.FillEllipse(iris, ex - ir, cy - ir, ir * 2, ir * 2);
            float pr = eyeRadius * 0.34f;
            g.FillEllipse(pupil, ex - pr, cy - pr, pr * 2, pr * 2);
            float gr = eyeRadius * 0.18f;
            g.FillEllipse(glint, ex - pr * 0.6f, cy - pr * 0.7f, gr * 2, gr * 2);
        }
    }

    private static void DrawInterstellarScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(7, 11, 24), Color.FromArgb(22, 36, 62), 25f);
        DrawStarfield(g, w, h, seed: 2014, count: 140);

        float cx = w * 0.66f;
        float cy = h * 0.46f;
        float r = Math.Min(w, h) * 0.27f;

        // Gargantua kara delik ışık halesi ve yığılma diski
        DrawRadialGlow(g, cx, cy, r * 2.5f, Color.FromArgb(200, 251, 191, 36));
        DrawRadialGlow(g, cx, cy, r * 1.6f, Color.FromArgb(240, 255, 247, 214));

        using (var haloPen = new Pen(Color.FromArgb(225, 253, 224, 71), r * 0.16f))
        {
            g.DrawEllipse(haloPen, cx - r, cy - r, r * 2, r * 2);
        }

        using (var blackHole = new SolidBrush(Color.FromArgb(5, 7, 15)))
        {
            g.FillEllipse(blackHole, cx - r * 0.86f, cy - r * 0.86f, r * 1.72f, r * 1.72f);
        }

        // Yatay parlayan yığılma diski
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-14f);
        using (var diskPen = new Pen(Color.FromArgb(240, 254, 240, 138), r * 0.13f))
        {
            g.DrawArc(diskPen, -r * 1.95f, -r * 0.28f, r * 3.9f, r * 0.56f, -15f, 210f);
        }
        using (var corePen = new Pen(Color.White, r * 0.05f))
        {
            g.DrawArc(corePen, -r * 1.85f, -r * 0.22f, r * 3.7f, r * 0.44f, -10f, 200f);
        }
        g.Restore(state);

        // Buzul gezegen ufku
        DrawMountainRidge(g, w, h, h * 0.80f, Color.FromArgb(30, 46, 72), seed: 77);
        DrawMountainRidge(g, w, h, h * 0.88f, Color.FromArgb(14, 22, 38), seed: 91);
    }

    private static void DrawDuneScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(62, 24, 8), Color.FromArgb(194, 88, 18), 90f);
        DrawRadialGlow(g, w * 0.68f, h * 0.34f, w * 0.45f, Color.FromArgb(230, 251, 191, 36));

        // İkiz Arrakis ayları / güneşi
        using (var sunBrush = new SolidBrush(Color.FromArgb(245, 254, 243, 199)))
        {
            float sr = h * 0.13f;
            g.FillEllipse(sunBrush, w * 0.68f - sr, h * 0.30f - sr, sr * 2, sr * 2);
            float mr = h * 0.045f;
            g.FillEllipse(sunBrush, w * 0.54f - mr, h * 0.20f - mr, mr * 2, mr * 2);
        }

        // Kumul tepeleri
        DrawDuneWave(g, w, h, h * 0.58f, Color.FromArgb(138, 56, 14), 0.06f);
        DrawDuneWave(g, w, h, h * 0.70f, Color.FromArgb(88, 33, 10), -0.08f);
        DrawDuneWave(g, w, h, h * 0.82f, Color.FromArgb(34, 16, 10), 0.05f);
    }

    private static void DrawOppenheimerScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(14, 12, 18), Color.FromArgb(52, 20, 10), 75f);

        float cx = w * 0.66f;
        float cy = h * 0.58f;
        DrawRadialGlow(g, cx, cy, w * 0.52f, Color.FromArgb(245, 234, 88, 12));
        DrawRadialGlow(g, cx, cy, w * 0.30f, Color.FromArgb(255, 253, 224, 71));

        // Kıvılcımlar
        var rng = new Random(1945);
        using (var sparkBrush = new SolidBrush(Color.FromArgb(210, 254, 215, 170)))
        {
            for (int i = 0; i < 90; i++)
            {
                float sx = (float)(rng.NextDouble() * w);
                float sy = (float)(rng.NextDouble() * h);
                float sr = (float)(rng.NextDouble() * 3.5 + 1.0);
                g.FillEllipse(sparkBrush, sx, sy, sr, sr);
            }
        }

        // Ön planda ikonik şapkalı silüet
        using var silhouette = new SolidBrush(Color.FromArgb(15, 14, 20));
        float sxCenter = w * 0.66f;
        g.FillEllipse(silhouette, sxCenter - h * 0.13f, h * 0.42f, h * 0.26f, h * 0.26f);
        g.FillEllipse(silhouette, sxCenter - h * 0.24f, h * 0.48f, h * 0.48f, h * 0.07f);
        g.FillPolygon(silhouette, new[]
        {
            new PointF(sxCenter - h * 0.28f, h),
            new PointF(sxCenter - h * 0.16f, h * 0.67f),
            new PointF(sxCenter + h * 0.16f, h * 0.67f),
            new PointF(sxCenter + h * 0.28f, h)
        });
    }

    private static void DrawDarkKnightScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(9, 16, 32), Color.FromArgb(20, 38, 66), 90f);
        DrawRadialGlow(g, w * 0.65f, h * 0.34f, w * 0.38f, Color.FromArgb(225, 249, 115, 22));
        DrawCitySkyline(g, w, h, h * 0.50f, Color.FromArgb(13, 21, 38), Color.FromArgb(234, 179, 8), seed: 2008);
    }

    private static void DrawTheBatmanScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(22, 8, 14), Color.FromArgb(78, 14, 24), 60f);
        DrawRadialGlow(g, w * 0.68f, h * 0.32f, w * 0.42f, Color.FromArgb(225, 220, 38, 38));
        DrawCitySkyline(g, w, h, h * 0.54f, Color.FromArgb(12, 10, 16), Color.FromArgb(239, 68, 68), seed: 2022);
    }

    private static void DrawInceptionScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(18, 32, 48), Color.FromArgb(44, 72, 98), 90f);
        DrawRadialGlow(g, w * 0.64f, h * 0.50f, w * 0.36f, Color.FromArgb(190, 251, 191, 36));
        DrawCitySkyline(g, w, h, h * 0.62f, Color.FromArgb(16, 26, 40), Color.FromArgb(148, 163, 184), seed: 2010);

        // Ters katlanmış rüya şehri (üstte baş aşağı ufuk)
        var state = g.Save();
        g.TranslateTransform(0, h);
        g.ScaleTransform(1f, -1f);
        DrawCitySkyline(g, w, h, h * 0.72f, Color.FromArgb(175, 20, 32, 48), Color.FromArgb(125, 211, 252), seed: 2011);
        g.Restore(state);
    }

    private static void DrawAvatarScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(8, 34, 62), Color.FromArgb(10, 96, 118), 75f);
        DrawStarfield(g, w, h, seed: 2022, count: 80);
        DrawRadialGlow(g, w * 0.68f, h * 0.38f, w * 0.42f, Color.FromArgb(210, 34, 211, 238));
        DrawRadialGlow(g, w * 0.50f, h * 0.75f, w * 0.38f, Color.FromArgb(185, 45, 212, 191));

        // Pandora yüzen kayalıkları ve biyolüminesan okyanus dalgaları
        DrawMountainRidge(g, w, h, h * 0.66f, Color.FromArgb(12, 54, 78), seed: 303);
        using var wavePen = new Pen(Color.FromArgb(180, 103, 232, 249), 2.2f);
        for (int i = 0; i < 6; i++)
        {
            float y = h * (0.72f + i * 0.045f);
            g.DrawBezier(wavePen, 0, y, w * 0.33f, y - 10, w * 0.66f, y + 10, w, y);
        }
    }

    private static void DrawSpiderVerseScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(26, 12, 46), Color.FromArgb(88, 18, 68), 45f);
        DrawRadialGlow(g, w * 0.68f, h * 0.48f, w * 0.44f, Color.FromArgb(220, 236, 72, 153));
        DrawRadialGlow(g, w * 0.54f, h * 0.42f, w * 0.30f, Color.FromArgb(190, 34, 211, 238));

        // Çoklu evren portal halkaları ve ağ çizgileri
        float cx = w * 0.66f;
        float cy = h * 0.48f;
        Color[] ringColors =
        {
            Color.FromArgb(220, 244, 63, 94),
            Color.FromArgb(210, 56, 189, 248),
            Color.FromArgb(210, 250, 204, 21)
        };
        for (int i = 0; i < 6; i++)
        {
            float rr = (i + 1) * (Math.Min(w, h) * 0.075f);
            using var pen = new Pen(ringColors[i % ringColors.Length], 3f);
            g.DrawEllipse(pen, cx - rr, cy - rr, rr * 2, rr * 2);
        }

        using var webPen = new Pen(Color.FromArgb(80, 255, 255, 255), 1.4f);
        for (int deg = 0; deg < 360; deg += 30)
        {
            double rad = deg * Math.PI / 180.0;
            g.DrawLine(webPen, cx, cy, cx + (float)Math.Cos(rad) * w, cy + (float)Math.Sin(rad) * w);
        }
    }

    private static void DrawLaLaLandScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(28, 18, 68), Color.FromArgb(98, 42, 124), 90f);
        DrawStarfield(g, w, h, seed: 2016, count: 95);
        DrawRadialGlow(g, w * 0.68f, h * 0.52f, w * 0.34f, Color.FromArgb(210, 250, 204, 21));

        // Şehir ışıkları ve klasik sokak lambası
        var rng = new Random(16);
        using (var cityLight = new SolidBrush(Color.FromArgb(190, 253, 224, 71)))
        {
            for (int i = 0; i < 70; i++)
            {
                g.FillEllipse(cityLight, (float)(rng.NextDouble() * w), h * 0.72f + (float)(rng.NextDouble() * h * 0.12f), 3.5f, 3.5f);
            }
        }

        DrawDuneWave(g, w, h, h * 0.84f, Color.FromArgb(16, 14, 34), -0.04f);

        float lampX = w * 0.68f;
        using var polePen = new Pen(Color.FromArgb(20, 18, 38), 5f);
        g.DrawLine(polePen, lampX, h * 0.84f, lampX, h * 0.42f);
        DrawRadialGlow(g, lampX, h * 0.40f, h * 0.14f, Color.FromArgb(245, 254, 240, 138));
    }

    private static void DrawAylaScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(12, 20, 44), Color.FromArgb(36, 48, 82), 80f);
        DrawStarfield(g, w, h, seed: 2017, count: 120);

        // Hilal ay
        float mx = w * 0.70f;
        float my = h * 0.30f;
        float mr = h * 0.13f;
        DrawRadialGlow(g, mx, my, mr * 2.4f, Color.FromArgb(180, 253, 224, 71));
        using (var moon = new SolidBrush(Color.FromArgb(254, 249, 195)))
        using (var cut = new SolidBrush(Color.FromArgb(20, 30, 58)))
        {
            g.FillEllipse(moon, mx - mr, my - mr, mr * 2, mr * 2);
            g.FillEllipse(cut, mx - mr * 0.55f, my - mr * 1.05f, mr * 1.9f, mr * 1.9f);
        }

        DrawMountainRidge(g, w, h, h * 0.76f, Color.FromArgb(14, 20, 36), seed: 2017);
    }

    private static void DrawGoraScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(16, 14, 42), Color.FromArgb(42, 22, 74), 50f);
        DrawStarfield(g, w, h, seed: 2004, count: 110);

        float ux = w * 0.67f;
        float uy = h * 0.34f;
        // UFO çekim ışını
        using (var beamBrush = new LinearGradientBrush(
            new PointF(ux, uy),
            new PointF(ux, h),
            Color.FromArgb(170, 56, 189, 248),
            Color.FromArgb(10, 56, 189, 248)))
        {
            g.FillPolygon(beamBrush, new[]
            {
                new PointF(ux - w * 0.04f, uy),
                new PointF(ux + w * 0.04f, uy),
                new PointF(ux + w * 0.20f, h),
                new PointF(ux - w * 0.20f, h)
            });
        }

        using var saucer = new SolidBrush(Color.FromArgb(226, 232, 240));
        using var dome = new SolidBrush(Color.FromArgb(56, 189, 248));
        g.FillEllipse(dome, ux - w * 0.05f, uy - h * 0.06f, w * 0.10f, h * 0.09f);
        g.FillEllipse(saucer, ux - w * 0.11f, uy - h * 0.02f, w * 0.22f, h * 0.06f);
        DrawMountainRidge(g, w, h, h * 0.82f, Color.FromArgb(28, 18, 38), seed: 2004);
    }

    private static void DrawKisUykusuScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(30, 38, 54), Color.FromArgb(68, 78, 96), 90f);
        DrawMountainRidge(g, w, h, h * 0.56f, Color.FromArgb(46, 54, 70), seed: 196);
        DrawMountainRidge(g, w, h, h * 0.72f, Color.FromArgb(24, 30, 42), seed: 296);

        // Sıcak taş otel pencere ışığı
        float wx = w * 0.68f;
        float wy = h * 0.70f;
        DrawRadialGlow(g, wx, wy, h * 0.22f, Color.FromArgb(215, 251, 191, 36));
        using var windowBrush = new SolidBrush(Color.FromArgb(254, 240, 138));
        g.FillRectangle(windowBrush, wx - 14, wy - 18, 12, 20);
        g.FillRectangle(windowBrush, wx + 4, wy - 18, 12, 20);
    }

    private static void DrawRomanticCityScene(Graphics g, int w, int h)
    {
        FillGradient(g, w, h, Color.FromArgb(58, 32, 64), Color.FromArgb(148, 86, 46), 75f);
        DrawRadialGlow(g, w * 0.66f, h * 0.42f, w * 0.44f, Color.FromArgb(210, 253, 224, 71));

        // Yumuşak altın bokeh ışıkları
        var rng = new Random(2003);
        Color[] bokeh =
        {
            Color.FromArgb(95, 254, 240, 138),
            Color.FromArgb(85, 251, 191, 36),
            Color.FromArgb(75, 244, 114, 182)
        };
        for (int i = 0; i < 32; i++)
        {
            float bx = (float)(rng.NextDouble() * w);
            float by = (float)(rng.NextDouble() * h);
            float br = rng.Next(18, 64);
            using var b = new SolidBrush(bokeh[i % bokeh.Length]);
            g.FillEllipse(b, bx - br / 2, by - br / 2, br, br);
        }

        DrawCitySkyline(g, w, h, h * 0.68f, Color.FromArgb(26, 20, 36), Color.FromArgb(253, 224, 71), seed: 2003);
    }

    private static void DrawGenericCinemaScene(Graphics g, int w, int h, string key)
    {
        Color c1 = key.Contains("aksiyon") ? Color.FromArgb(48, 18, 28) : Color.FromArgb(18, 32, 64);
        Color c2 = Color.FromArgb(11, 15, 26);
        FillGradient(g, w, h, c1, c2, 45f);
        DrawStarfield(g, w, h, seed: key.GetHashCode(), count: 70);
        DrawRadialGlow(g, w * 0.65f, h * 0.45f, w * 0.40f, Color.FromArgb(170, 245, 183, 0));
    }

    private static void FillGradient(Graphics g, int w, int h, Color from, Color to, float angle)
    {
        using var brush = new LinearGradientBrush(new Rectangle(0, 0, w, h), from, to, angle);
        g.FillRectangle(brush, 0, 0, w, h);
    }

    private static void DrawRadialGlow(Graphics g, float cx, float cy, float radius, Color centerColor)
    {
        if (radius <= 2f)
        {
            return;
        }

        using var path = new GraphicsPath();
        path.AddEllipse(cx - radius, cy - radius, radius * 2, radius * 2);
        using var brush = new PathGradientBrush(path)
        {
            CenterColor = centerColor,
            SurroundColors = new[] { Color.FromArgb(0, centerColor) }
        };
        g.FillPath(brush, path);
    }

    private static void DrawStarfield(Graphics g, int w, int h, int seed, int count)
    {
        var rng = new Random(seed);
        using var brush = new SolidBrush(Color.FromArgb(200, 248, 250, 252));
        for (int i = 0; i < count; i++)
        {
            float x = (float)(rng.NextDouble() * w);
            float y = (float)(rng.NextDouble() * h * 0.85);
            float s = (float)(rng.NextDouble() * 2.4 + 0.8);
            g.FillEllipse(brush, x, y, s, s);
        }
    }

    private static void DrawMountainRidge(Graphics g, int w, int h, float baseY, Color color, int seed)
    {
        var rng = new Random(seed);
        int steps = 14;
        var pts = new PointF[steps + 3];
        pts[0] = new PointF(0, h);
        for (int i = 0; i <= steps; i++)
        {
            float x = (w / (float)steps) * i;
            float offset = (float)(rng.NextDouble() * (h * 0.16) - (h * 0.08));
            pts[i + 1] = new PointF(x, baseY + offset);
        }
        pts[steps + 2] = new PointF(w, h);

        using var brush = new SolidBrush(color);
        g.FillPolygon(brush, pts);
    }

    private static void DrawDuneWave(Graphics g, int w, int h, float baseY, Color color, float curveFactor)
    {
        using var path = new GraphicsPath();
        path.AddBezier(
            0, baseY + h * curveFactor,
            w * 0.35f, baseY - h * 0.10f,
            w * 0.68f, baseY + h * 0.08f,
            w, baseY - h * curveFactor);
        path.AddLine(w, baseY - h * curveFactor, w, h);
        path.AddLine(w, h, 0, h);
        path.CloseFigure();

        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    private static void DrawCitySkyline(Graphics g, int w, int h, float topBaseY, Color buildingColor, Color windowColor, int seed)
    {
        var rng = new Random(seed);
        using var bBrush = new SolidBrush(buildingColor);
        using var wBrush = new SolidBrush(Color.FromArgb(140, windowColor));

        int x = 0;
        while (x < w)
        {
            int bw = rng.Next(26, 64);
            int bh = rng.Next((int)(h * 0.14), (int)(h - topBaseY));
            int by = h - bh;
            g.FillRectangle(bBrush, x, by, bw - 2, bh);

            for (int wy = by + 8; wy < h - 10; wy += 11)
            {
                for (int wx = x + 5; wx < x + bw - 8; wx += 9)
                {
                    if (rng.NextDouble() > 0.45)
                    {
                        g.FillRectangle(wBrush, wx, wy, 4, 5);
                    }
                }
            }

            x += bw;
        }
    }

    private static void DrawSoftVignette(Graphics g, int w, int h)
    {
        using var topFade = new LinearGradientBrush(
            new Rectangle(0, 0, w, Math.Max(24, h / 5)),
            Color.FromArgb(110, 8, 11, 20),
            Color.FromArgb(0, 8, 11, 20),
            LinearGradientMode.Vertical);
        g.FillRectangle(topFade, 0, 0, w, Math.Max(24, h / 5));
    }

    private static void SaveJpeg(Bitmap bitmap, string path, long quality)
    {
        ImageCodecInfo? jpegEncoder = ImageCodecInfo
            .GetImageEncoders()
            .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);

        if (jpegEncoder is null)
        {
            bitmap.Save(path, ImageFormat.Jpeg);
            return;
        }

        using var encoderParams = new EncoderParameters(1);
        encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, quality);
        bitmap.Save(path, jpegEncoder, encoderParams);
    }
}
