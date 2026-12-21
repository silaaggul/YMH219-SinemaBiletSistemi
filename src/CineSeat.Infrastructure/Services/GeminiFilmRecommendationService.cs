using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Domain.Entities;

namespace CineSeat.Infrastructure.Services;

/// <summary>
/// Google Gemini REST API üzerinden çok turlu sohbet geçmişiyle katalog tabanlı
/// film önerisi üreten servis.
/// API anahtarı arama sırası:
/// 1) GEMINI_API_KEY ortam değişkeni
/// 2) %LocalAppData%\CineSeat\gemini.key dosyası
/// 3) Yoksa null (dinamik, ruh haline duyarlı yerel yedek moda düşer)
/// </summary>
public sealed class GeminiFilmRecommendationService : IFilmRecommendationService
{
    private const string DefaultModel = "gemini-2.5-flash";
    private const string GeminiEndpointTemplate =
        "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent?key={1}";

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IFilmRepository _filmRepository;
    private readonly HttpClient _httpClient;

    public GeminiFilmRecommendationService(IFilmRepository filmRepository, HttpClient httpClient)
    {
        _filmRepository = filmRepository ?? throw new ArgumentNullException(nameof(filmRepository));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public bool IsApiKeyConfigured => !string.IsNullOrWhiteSpace(ResolveApiKey());

    public Task<FilmRecommendationResponseDto> GetRecommendationsAsync(
        string userPreference,
        CancellationToken cancellationToken = default)
    {
        string text = string.IsNullOrWhiteSpace(userPreference)
            ? "Vizyondaki en iyi filmlerden önerir misin?"
            : userPreference.Trim();

        return ChatAsync(new[] { new ChatTurnDto("user", text) }, cancellationToken);
    }

    public async Task<FilmRecommendationResponseDto> ChatAsync(
        IReadOnlyList<ChatTurnDto> conversationHistory,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Film> catalog = await _filmRepository.GetAllWithScreeningsAsync(cancellationToken);
        if (catalog.Count == 0)
        {
            return new FilmRecommendationResponseDto(
                UsedGeminiApi: false,
                StatusMessage: "Katalogda aktif film bulunamadı.",
                AssistantReply: "Şu anda vizyonda aktif bir film bulamadım.",
                Recommendations: Array.Empty<FilmRecommendationItemDto>());
        }

        string latestUserMessage = conversationHistory
            .LastOrDefault(m => string.Equals(m.Role, "user", StringComparison.OrdinalIgnoreCase))?.Text?.Trim()
            ?? "Bana güzel bir film önerir misin?";

        string? apiKey = ResolveApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return BuildDynamicFallback(
                catalog,
                latestUserMessage,
                "Yedek Mod: GEMINI_API_KEY ortam değişkeni veya %LocalAppData%\\CineSeat\\gemini.key bulunamadı.");
        }

        try
        {
            (FilmRecommendationResponseDto? result, string? failureReason) =
                await QueryGeminiAsync(apiKey, catalog, conversationHistory, cancellationToken);

            if (result is not null)
            {
                return result;
            }

            return BuildDynamicFallback(
                catalog,
                latestUserMessage,
                failureReason ?? "Yedek Mod: Gemini yanıtı çözümlenemedi.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            return BuildDynamicFallback(
                catalog,
                latestUserMessage,
                $"Yedek Mod: Gemini ağına erişilemedi ({ex.Message}).");
        }
        catch (Exception)
        {
            return BuildDynamicFallback(
                catalog,
                latestUserMessage,
                "Yedek Mod: Gemini isteği zaman aşımına uğradı veya başarısız oldu.");
        }
    }

    private async Task<(FilmRecommendationResponseDto? Result, string? FailureReason)> QueryGeminiAsync(
        string apiKey,
        IReadOnlyList<Film> catalog,
        IReadOnlyList<ChatTurnDto> history,
        CancellationToken cancellationToken)
    {
        string model = Environment.GetEnvironmentVariable("GEMINI_MODEL")?.Trim() is { Length: > 0 } customModel
            ? customModel
            : DefaultModel;

        string url = string.Format(
            CultureInfo.InvariantCulture,
            GeminiEndpointTemplate,
            Uri.EscapeDataString(model),
            Uri.EscapeDataString(apiKey));

        var contents = history
            .Where(t => !string.IsNullOrWhiteSpace(t.Text))
            .Select(t => new
            {
                role = string.Equals(t.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user",
                parts = new[] { new { text = t.Text.Trim() } }
            })
            .ToArray();

        if (contents.Length == 0)
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = "Bana vizyondaki filmlerden önerir misin?" } }
                }
            };
        }

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = BuildSystemInstruction(catalog) } }
            },
            contents,
            generationConfig = new
            {
                temperature = 0.55,
                responseMimeType = "application/json"
            }
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload)
        };

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            int code = (int)response.StatusCode;
            string reason = code == 429
                ? "Yedek Mod: Gemini API kota limiti aşıldı (HTTP 429)."
                : code == 401 || code == 403
                    ? $"Yedek Mod: Gemini API anahtarı geçersiz veya yetkisiz (HTTP {code})."
                    : $"Yedek Mod: Gemini API yanıt vermedi (HTTP {code}).";
            return (null, reason);
        }

        string rawJson = await response.Content.ReadAsStringAsync(cancellationToken);
        string? modelText = ExtractCandidateText(rawJson);
        if (string.IsNullOrWhiteSpace(modelText))
        {
            return (null, "Yedek Mod: Gemini boş yanıt döndürdü.");
        }

        FilmRecommendationResponseDto? parsed = ParseGeminiResponse(modelText, catalog);
        return parsed is not null
            ? (parsed, null)
            : (null, "Yedek Mod: Gemini yanıt formatı ayrıştırılamadı.");
    }

    private static string BuildSystemInstruction(IReadOnlyList<Film> catalog)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Sen CineSeat sinema uygulamasının sıcak, doğal ve empatik Türkçe konuşan film asistanısın.");
        sb.AppendLine("Kullanıcının ruh haline, isteğine ve sohbet geçmişine göre YALNIZCA aşağıdaki vizyon kataloğundan en uygun 2 veya 3 filmi öner.");
        sb.AppendLine("Yanıtını SADECE geçerli JSON olarak döndür (markdown veya ekstra metin ekleme):");
        sb.AppendLine("""{"reply":"Doğal, samimi, 1-2 cümlelik Türkçe sohbet yanıtı.","recommendations":[{"filmId":1,"matchScore":95,"reason":"Tek satırlık, filme özel kısa gerekçe."}]}""");
        sb.AppendLine();
        sb.AppendLine("Vizyondaki CineSeat Kataloğu:");

        foreach (Film film in catalog)
        {
            string fullTitle = string.IsNullOrWhiteSpace(film.Subtitle)
                ? film.Title
                : $"{film.Title}: {film.Subtitle}";
            string hall = GetPrimaryHallName(film);
            sb.AppendLine(
                $"- ID:{film.Id} | Ad:{fullTitle} | Tür:{film.Genres} | Süre:{film.FormattedDuration} ({film.DurationMinutes} dk) | IMDb:{film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture)} | Salon:{hall} | Özet:{film.Description}");
        }

        return sb.ToString();
    }

    private static string? ExtractCandidateText(string rawJson)
    {
        using JsonDocument doc = JsonDocument.Parse(rawJson);
        if (!doc.RootElement.TryGetProperty("candidates", out JsonElement candidates)
            || candidates.ValueKind != JsonValueKind.Array
            || candidates.GetArrayLength() == 0)
        {
            return null;
        }

        JsonElement first = candidates[0];
        if (!first.TryGetProperty("content", out JsonElement content)
            || !content.TryGetProperty("parts", out JsonElement parts)
            || parts.ValueKind != JsonValueKind.Array
            || parts.GetArrayLength() == 0)
        {
            return null;
        }

        return parts[0].TryGetProperty("text", out JsonElement textEl)
            ? textEl.GetString()
            : null;
    }

    private static FilmRecommendationResponseDto? ParseGeminiResponse(
        string modelText,
        IReadOnlyList<Film> catalog)
    {
        string cleaned = modelText.Trim();
        if (cleaned.StartsWith("```", StringComparison.Ordinal))
        {
            int firstNewLine = cleaned.IndexOf('\n');
            if (firstNewLine >= 0)
            {
                cleaned = cleaned[(firstNewLine + 1)..];
            }

            int lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0)
            {
                cleaned = cleaned[..lastFence];
            }

            cleaned = cleaned.Trim();
        }

        GeminiChatPayload? parsed = JsonSerializer.Deserialize<GeminiChatPayload>(cleaned, JsonOptions);
        if (parsed is null)
        {
            return null;
        }

        Dictionary<int, Film> byId = catalog.ToDictionary(f => f.Id);
        var items = new List<FilmRecommendationItemDto>();
        var seen = new HashSet<int>();

        if (parsed.Recommendations is not null)
        {
            foreach (GeminiRecommendationItem rec in parsed.Recommendations)
            {
                if (!byId.TryGetValue(rec.FilmId, out Film? film) || !seen.Add(film.Id))
                {
                    continue;
                }

                int score = Math.Clamp(rec.MatchScore <= 0 ? 90 : rec.MatchScore, 72, 99);
                string reason = string.IsNullOrWhiteSpace(rec.Reason)
                    ? BuildFilmSpecificReason(film, "genel")
                    : rec.Reason.Trim();

                items.Add(MapToDto(film, reason, score));
                if (items.Count >= 3)
                {
                    break;
                }
            }
        }

        string reply = !string.IsNullOrWhiteSpace(parsed.Reply)
            ? parsed.Reply.Trim()
            : "İsteğine göre vizyondaki katalogdan en uygun filmleri seçtim:";

        if (items.Count == 0 && string.IsNullOrWhiteSpace(parsed.Reply))
        {
            return null;
        }

        return new FilmRecommendationResponseDto(
            UsedGeminiApi: true,
            StatusMessage: "Gemini Bağlı",
            AssistantReply: reply,
            Recommendations: items);
    }

    // ------------------------------------------------------------------ Dinamik, Ruh Haline Duyarlı Yedek Öneri Motoru

    private static FilmRecommendationResponseDto BuildDynamicFallback(
        IReadOnlyList<Film> catalog,
        string userMessage,
        string statusMessage)
    {
        string lower = userMessage.ToLower(Tr);
        bool wantsShort = lower.Contains("2 saat") || lower.Contains("kısa") || lower.Contains("uzun olmasın");

        string detectedMood = DetectMood(lower);
        string reply = BuildEmpatheticReply(detectedMood, wantsShort);

        string[] tokens = lower
            .Split(new[] { ' ', ',', '.', '!', '?', '&', '/', '-', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= 3)
            .Distinct()
            .ToArray();

        var scored = catalog
            .Select(film =>
            {
                string hay = $"{film.Title} {film.Subtitle} {film.Genres} {film.Description} {film.Director}".ToLower(Tr);
                double score = (double)film.ImdbRating * 3.0;

                foreach (string token in tokens)
                {
                    if (hay.Contains(token, StringComparison.Ordinal))
                    {
                        score += 14.0;
                    }
                }

                score += ScoreForMood(film, hay, detectedMood);

                if (wantsShort)
                {
                    score += film.DurationMinutes <= 130 ? 22.0 : -14.0;
                }

                return (Film: film, Score: score);
            })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Film.ImdbRating)
            .Take(3)
            .ToList();

        var recommendations = new List<FilmRecommendationItemDto>(scored.Count);
        for (int i = 0; i < scored.Count; i++)
        {
            Film film = scored[i].Film;
            int matchPercent = Math.Clamp(96 - (i * 4), 82, 97);
            string reason = BuildFilmSpecificReason(film, detectedMood);
            recommendations.Add(MapToDto(film, reason, matchPercent));
        }

        return new FilmRecommendationResponseDto(
            UsedGeminiApi: false,
            StatusMessage: statusMessage,
            AssistantReply: reply,
            Recommendations: recommendations);
    }

    private static string DetectMood(string lower)
    {
        if (ContainsAny(lower, "üzgün", "moral", "kötü hissed", "mutsuz", "ağla", "canım sıkkın", "yalnız", "depres", "stres", "yorgun"))
        {
            return "sad";
        }

        if (ContainsAny(lower, "gül", "komedi", "eğlen", "kahkaha", "arkadaş", "keyifli", "neşeli"))
        {
            return "comedy";
        }

        if (ContainsAny(lower, "romantik", "aşk", "sevgili", "duygusal", "müzik", "kalp"))
        {
            return "romantic";
        }

        if (ContainsAny(lower, "bilim kurgu", "uzay", "derin", "düşün", "zihin", "evren", "felsef"))
        {
            return "scifi";
        }

        if (ContainsAny(lower, "aksiyon", "gerilim", "heyecan", "suç", "macera", "batman", "süper"))
        {
            return "action";
        }

        if (ContainsAny(lower, "türk", "yerli", "anadolu"))
        {
            return "turkish";
        }

        if (ContainsAny(lower, "aile", "çocuk", "animasyon"))
        {
            return "family";
        }

        return "general";
    }

    private static double ScoreForMood(Film film, string hay, string mood)
    {
        return mood switch
        {
            "sad" =>
                (hay.Contains("ters yüz") || hay.Contains("inside out") ? 42 : 0)
                + (hay.Contains("g.o.r.a") ? 36 : 0)
                + (hay.Contains("la la land") ? 32 : 0)
                + (hay.Contains("1 erkeği") ? 30 : 0)
                + (hay.Contains("ayla") ? 28 : 0)
                + (hay.Contains("komedi") || hay.Contains("aile") || hay.Contains("müzikal") ? 14 : 0),
            "comedy" =>
                (hay.Contains("g.o.r.a") ? 40 : 0)
                + (hay.Contains("ters yüz") ? 34 : 0)
                + (hay.Contains("1 erkeği") ? 34 : 0)
                + (hay.Contains("komedi") ? 20 : 0),
            "romantic" =>
                (hay.Contains("la la land") ? 42 : 0)
                + (hay.Contains("1 erkeği") ? 38 : 0)
                + (hay.Contains("ayla") ? 24 : 0)
                + (hay.Contains("romantik") || hay.Contains("müzikal") ? 18 : 0),
            "scifi" =>
                (hay.Contains("interstellar") ? 40 : 0)
                + (hay.Contains("inception") ? 38 : 0)
                + (hay.Contains("dune") ? 34 : 0)
                + (hay.Contains("bilim kurgu") ? 20 : 0),
            "action" =>
                (hay.Contains("dark knight") ? 40 : 0)
                + (hay.Contains("the batman") ? 34 : 0)
                + (hay.Contains("inception") ? 30 : 0)
                + (hay.Contains("örümcek") ? 28 : 0)
                + (hay.Contains("aksiyon") || hay.Contains("gerilim") ? 18 : 0),
            "turkish" =>
                (hay.Contains("türk filmi") ? 42 : 0),
            "family" =>
                (hay.Contains("ters yüz") ? 42 : 0)
                + (hay.Contains("örümcek") ? 34 : 0)
                + (hay.Contains("ayla") ? 26 : 0)
                + (hay.Contains("aile") || hay.Contains("animasyon") ? 20 : 0),
            _ => (double)film.ImdbRating * 2.0
        };
    }

    private static string BuildEmpatheticReply(string mood, bool wantsShort)
    {
        string durationNote = wantsShort ? " Süresi 2 saati fazla geçmeyen seçenekleri öne aldım." : string.Empty;

        return mood switch
        {
            "sad" => $"Anlıyorum, böyle günlerde insanın içini ısıtacak ya da yüzünü güldürecek bir film çok iyi gelir. Senin için moralini yükseltecek şu filmleri seçtim:{durationNote}",
            "comedy" => $"Harika bir fikir! Kahkaha dolu ve enerjisi yüksek bir sinema keyfi için bu filmler tam senlik:{durationNote}",
            "romantic" => $"Duygusal ve sıcak bir atmosfer arıyorsan vizyondaki bu seçimler seni hemen içine çekecek:{durationNote}",
            "scifi" => $"Zihin açıcı ve görsel olarak büyüleyici bir yolculuk için katalogdaki en güçlü bilim kurgu filmlerini seçtim:{durationNote}",
            "action" => $"Temposu hiç düşmeyen, sürükleyici ve yüksek gerilimli bir akşam için şu filmleri öneririm:{durationNote}",
            "turkish" => $"Türk sinemasının en sevilen ve iz bırakan yapımlarından senin için şunları seçtim:{durationNote}",
            "family" => $"Keyifli, renkli ve herkesin severek izleyeceği şu filmler harika bir tercih olur:{durationNote}",
            _ => $"Vizyondaki en beğenilen ve yüksek puanlı filmlerden senin için öne çıkan seçimleri hazırladım:{durationNote}"
        };
    }

    private static string BuildFilmSpecificReason(Film film, string mood)
    {
        string title = film.Title.ToLower(Tr);
        if (title.Contains("ters yüz"))
        {
            return mood == "sad"
                ? "Duygularla barışmayı anlatan sıcacık, hem güldüren hem içini rahatlatan bir animasyon."
                : "Renkli dünyası, zekice mizahı ve 1 sa 36 dk'lık akıcı temposuyla harika bir seçim.";
        }

        if (title.Contains("g.o.r.a"))
        {
            return "Efsane replikleri ve bitmeyen temposuyla moralini anında yükseltecek yerli komedi klasiği.";
        }

        if (title.Contains("la la land"))
        {
            return "Büyüleyici müzikleri, renkli sinematografisi ve duygusal hikâyesiyle ruhuna iyi gelecek.";
        }

        if (title.Contains("1 erkeği"))
        {
            return "Hafif, eğlenceli ve romantik temposuyla kafanı dağıtmak için birebir.";
        }

        if (title.Contains("ayla"))
        {
            return "Gerçek bir sevgi ve umut hikâyesi; duygusal derinliğiyle kalbine dokunacak.";
        }

        if (title.Contains("interstellar"))
        {
            return "Uzay, zaman ve aile bağını birleştiren unutulmaz bir IMAX bilim kurgu başyapıtı.";
        }

        if (title.Contains("inception"))
        {
            return "Rüya içinde rüya kurgusuyla son dakikaya kadar düşündüren sürükleyici bir klasik.";
        }

        if (title.Contains("dune"))
        {
            return "Dev IMAX perdesi ve epik müzikleriyle sinemada yaşanması gereken görsel bir şölen.";
        }

        if (title.Contains("dark knight"))
        {
            return "9.0 IMDb puanı ve nefes kesen temposuyla sinema tarihinin en güçlü aksiyon-gerilimlerinden.";
        }

        if (title.Contains("the batman"))
        {
            return "Karanlık dedektif atmosferi ve yüksek gerilimli gizemiyle seni ekrana kilitleyecek.";
        }

        if (title.Contains("örümcek"))
        {
            return "Görsel tarzı, yüksek enerjisi ve çoklu evren macerasıyla temposu hiç düşmüyor.";
        }

        if (title.Contains("oppenheimer"))
        {
            return "Tarihe damga vuran çarpıcı bir hikâye, güçlü oyunculuklar ve etkileyici ses tasarımı.";
        }

        if (title.Contains("kış uykusu"))
        {
            return "Altın Palmiye ödüllü, sakin ama derin insan ilişkilerini işleyen güçlü bir başyapıt.";
        }

        return $"{film.Genres} türünde, {film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture)} IMDb puanıyla vizyonun öne çıkan yapımlarından.";
    }

    private static bool ContainsAny(string text, params string[] words)
    {
        foreach (string word in words)
        {
            if (text.Contains(word, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static FilmRecommendationItemDto MapToDto(Film film, string reason, int matchScore)
    {
        return new FilmRecommendationItemDto(
            FilmId: film.Id,
            FilmTitle: film.Title,
            FilmSubtitle: film.Subtitle,
            Genres: film.Genres,
            PrimaryHallName: GetPrimaryHallName(film),
            ImdbRating: film.ImdbRating,
            FormattedDuration: film.FormattedDuration,
            PosterPath: film.PosterPath,
            Reason: reason,
            MatchScore: matchScore);
    }

    private static string GetPrimaryHallName(Film film)
    {
        return film.Screenings
            .FirstOrDefault(s => s.IsActive && s.Hall is not null)?
            .Hall?.Name ?? "Salon Gösterimi";
    }

    private static string? ResolveApiKey()
    {
        string? envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (!string.IsNullOrWhiteSpace(envKey))
        {
            return envKey.Trim();
        }

        string? userEnvKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY", EnvironmentVariableTarget.User);
        if (!string.IsNullOrWhiteSpace(userEnvKey))
        {
            return userEnvKey.Trim();
        }

        try
        {
            string keyFilePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CineSeat",
                "gemini.key");

            if (File.Exists(keyFilePath))
            {
                string fileKey = File.ReadAllText(keyFilePath).Trim();
                if (!string.IsNullOrWhiteSpace(fileKey))
                {
                    return fileKey;
                }
            }
        }
        catch
        {
            // Dosya okunamazsa yedek moda düşülür.
        }

        return null;
    }

    private sealed class GeminiChatPayload
    {
        public string? Reply { get; set; }

        public List<GeminiRecommendationItem>? Recommendations { get; set; }
    }

    private sealed class GeminiRecommendationItem
    {
        public int FilmId { get; set; }

        public int MatchScore { get; set; }

        public string Reason { get; set; } = string.Empty;
    }
}
