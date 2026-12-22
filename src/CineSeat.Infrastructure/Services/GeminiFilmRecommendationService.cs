using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Domain.Entities;

namespace CineSeat.Infrastructure.Services;

/// <summary>
/// C# + SQLite ön-filtrelemeli hibrit film öneri servisi.
/// Öncelik sırası:
/// 1) GEMINI_API_KEY (veya %LocalAppData%\CineSeat\gemini.key) varsa Google Gemini REST API
/// 2) Anahtar yoksa veya Gemini hata/kota (429) verirse yerel Ollama sunucusu (/api/chat)
/// 3) İkisi de erişilemiyorsa sahte öneri üretmeden dürüst hata mesajı döndürür.
/// </summary>
public sealed class GeminiFilmRecommendationService : IFilmRecommendationService
{
    private const string DefaultGeminiModel = "gemini-2.5-flash";
    private const string GeminiEndpointTemplate =
        "https://generativelanguage.googleapis.com/v1beta/models/{0}:generateContent?key={1}";

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IFilmRepository _filmRepository;
    private readonly HttpClient _httpClient;
    private readonly OllamaFilmRecommendationService _ollamaService;

    public GeminiFilmRecommendationService(
        IFilmRepository filmRepository,
        HttpClient httpClient,
        OllamaFilmRecommendationService ollamaService)
    {
        _filmRepository = filmRepository ?? throw new ArgumentNullException(nameof(filmRepository));
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _ollamaService = ollamaService ?? throw new ArgumentNullException(nameof(ollamaService));
    }

    public bool IsApiKeyConfigured => !string.IsNullOrWhiteSpace(ResolveGeminiApiKey());

    public async Task<string> DetectActiveProviderAsync(CancellationToken cancellationToken = default)
    {
        if (IsApiKeyConfigured)
        {
            return "Gemini";
        }

        if (await _ollamaService.IsReachableAsync(cancellationToken))
        {
            return "Ollama";
        }

        return "None";
    }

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
        IReadOnlyList<Film> fullCatalog = await _filmRepository.GetAllWithScreeningsAsync(cancellationToken);
        if (fullCatalog.Count == 0)
        {
            return new FilmRecommendationResponseDto(
                UsedGeminiApi: false,
                ActiveProvider: "None",
                StatusMessage: "Bağlantı Yok",
                AssistantReply: "Veritabanında şu anda aktif film kaydı bulunamadı.",
                Recommendations: Array.Empty<FilmRecommendationItemDto>());
        }

        string latestUserText = conversationHistory
            .LastOrDefault(m => string.Equals(m.Role, "user", StringComparison.OrdinalIgnoreCase))?.Text?.Trim()
            ?? string.Empty;

        // C# + SQLite ön-filtreleme: Yalnızca veritabanındaki en alakalı gerçek aday filmleri seç
        IReadOnlyList<Film> candidates = SelectCandidateFilms(fullCatalog, latestUserText, maxCount: 7);

        string? geminiError = null;
        string? apiKey = ResolveGeminiApiKey();

        // 1. Öncelik: Gemini API
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            try
            {
                (FilmRecommendationResponseDto? geminiResult, string? failure) =
                    await QueryGeminiAsync(apiKey, candidates, fullCatalog, conversationHistory, cancellationToken);

                if (geminiResult is not null)
                {
                    return geminiResult;
                }

                geminiError = failure;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                geminiError = $"Gemini API hatası: {ex.Message}";
            }
        }

        // 2. Öncelik: Yerel Ollama (/api/chat)
        (FilmRecommendationResponseDto? ollamaResult, string? ollamaError) =
            await _ollamaService.ChatAsync(candidates, fullCatalog, conversationHistory, cancellationToken);

        if (ollamaResult is not null)
        {
            return ollamaResult;
        }

        // 3. Her iki sağlayıcı da erişilemiyorsa sahte öneri üretme; hatanın nedenini net yaz
        var errorDetails = new StringBuilder();
        errorDetails.Append("Şu anda yapay zekâ öneri servisine bağlanılamadı.");

        if (!string.IsNullOrWhiteSpace(geminiError))
        {
            errorDetails.Append($" ({geminiError})");
        }
        else
        {
            errorDetails.Append(" (GEMINI_API_KEY tanımlı değil.)");
        }

        if (!string.IsNullOrWhiteSpace(ollamaError))
        {
            errorDetails.Append($" {ollamaError}");
        }

        errorDetails.Append($" Ollama sunucusunun ({_ollamaService.BaseUrl}) açık olduğunu ve '{_ollamaService.ModelName}' modelinin yüklü olduğunu kontrol edin.");

        return new FilmRecommendationResponseDto(
            UsedGeminiApi: false,
            ActiveProvider: "None",
            StatusMessage: "Bağlantı Yok",
            AssistantReply: errorDetails.ToString(),
            Recommendations: Array.Empty<FilmRecommendationItemDto>());
    }

    // ------------------------------------------------------------------ C# + SQLite Hibrit Ön-Filtreleme

    private static IReadOnlyList<Film> SelectCandidateFilms(IReadOnlyList<Film> catalog, string userText, int maxCount)
    {
        if (catalog.Count <= maxCount)
        {
            return catalog;
        }

        string lower = (userText ?? string.Empty).ToLower(Tr);
        bool wantsShort = lower.Contains("2 saat") || lower.Contains("kısa") || lower.Contains("uzun olmasın");

        string[] tokens = lower
            .Split(new[] { ' ', ',', '.', '!', '?', '&', '/', '-', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= 3)
            .Distinct()
            .ToArray();

        return catalog
            .Select(film =>
            {
                string hay = $"{film.Title} {film.Subtitle} {film.Genres} {film.Description} {film.Director}".ToLower(Tr);
                double score = (double)film.ImdbRating * 2.5;

                foreach (string token in tokens)
                {
                    if (hay.Contains(token, StringComparison.Ordinal))
                    {
                        score += 14.0;
                    }
                }

                // Ruh hali ve tür ön-filtreleme puanlaması
                if (ContainsAny(lower, "üzgün", "moral", "mutsuz", "canım sıkkın", "ağla", "stres", "yorgun")
                    && (hay.Contains("komedi") || hay.Contains("aile") || hay.Contains("animasyon") || hay.Contains("müzikal") || hay.Contains("romantik")))
                {
                    score += 24.0;
                }

                if (ContainsAny(lower, "gül", "komedi", "eğlen", "arkadaş")
                    && (hay.Contains("komedi") || hay.Contains("aile") || hay.Contains("animasyon")))
                {
                    score += 24.0;
                }

                if (ContainsAny(lower, "romantik", "aşk", "sevgili", "müzik", "duygusal")
                    && (hay.Contains("romantik") || hay.Contains("müzikal") || hay.Contains("dram")))
                {
                    score += 22.0;
                }

                if (ContainsAny(lower, "bilim kurgu", "uzay", "derin", "zihin", "düşün")
                    && hay.Contains("bilim kurgu"))
                {
                    score += 24.0;
                }

                if (ContainsAny(lower, "aksiyon", "gerilim", "suç", "heyecan", "batman")
                    && (hay.Contains("aksiyon") || hay.Contains("gerilim") || hay.Contains("suç")))
                {
                    score += 24.0;
                }

                if (ContainsAny(lower, "türk", "yerli") && hay.Contains("türk filmi"))
                {
                    score += 28.0;
                }

                if (wantsShort)
                {
                    score += film.DurationMinutes <= 130 ? 20.0 : -12.0;
                }

                return (Film: film, Score: score);
            })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Film.ImdbRating)
            .Take(maxCount)
            .Select(x => x.Film)
            .ToList();
    }

    // ------------------------------------------------------------------ Google Gemini REST API

    private async Task<(FilmRecommendationResponseDto? Result, string? FailureReason)> QueryGeminiAsync(
        string apiKey,
        IReadOnlyList<Film> candidates,
        IReadOnlyList<Film> fullCatalog,
        IReadOnlyList<ChatTurnDto> history,
        CancellationToken cancellationToken)
    {
        string model = Environment.GetEnvironmentVariable("GEMINI_MODEL")?.Trim() is { Length: > 0 } customModel
            ? customModel
            : DefaultGeminiModel;

        string url = string.Format(
            CultureInfo.InvariantCulture,
            GeminiEndpointTemplate,
            Uri.EscapeDataString(model),
            Uri.EscapeDataString(apiKey));

        var contents = history
            .Where(t => !string.IsNullOrWhiteSpace(t.Text))
            .TakeLast(10)
            .Select(t => new
            {
                role = string.Equals(t.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user",
                parts = new[] { new { text = t.Text.Trim() } }
            })
            .ToArray();

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = BuildGeminiSystemPrompt(candidates) } }
            },
            contents,
            generationConfig = new
            {
                temperature = 0.5,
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
            return (null, code == 429 ? "Gemini kota aşıldı (HTTP 429)" : $"Gemini HTTP {code}");
        }

        string rawJson = await response.Content.ReadAsStringAsync(cancellationToken);
        string? modelText = ExtractGeminiCandidateText(rawJson);
        if (string.IsNullOrWhiteSpace(modelText))
        {
            return (null, "Gemini boş yanıt döndürdü");
        }

        FilmRecommendationResponseDto? parsed = ParseGeminiResponse(modelText, fullCatalog);
        return parsed is not null
            ? (parsed, null)
            : (null, "Gemini yanıtı ayrıştırılamadı");
    }

    private static string BuildGeminiSystemPrompt(IReadOnlyList<Film> candidates)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Sen CineSeat sinema uygulamasının sıcak, doğal ve empatik Türkçe konuşan film asistanısın.");
        sb.AppendLine("YALNIZCA aşağıda verilen gerçek veritabanı aday filmleri arasından 2 veya 3 film öner.");
        sb.AppendLine("Katalog dışından film, fiyat veya seans saati uydurma.");
        sb.AppendLine("Yanıtını SADECE geçerli JSON olarak döndür:");
        sb.AppendLine("""{"reply":"Samimi 1-2 cümlelik Türkçe yanıt.","recommendations":[{"filmId":1,"matchScore":95,"reason":"Tek satırlık kısa gerekçe."}]}""");
        sb.AppendLine();
        sb.AppendLine("Aday Katalog Filmleri:");

        foreach (Film film in candidates)
        {
            string fullTitle = string.IsNullOrWhiteSpace(film.Subtitle)
                ? film.Title
                : $"{film.Title}: {film.Subtitle}";
            string hall = GetPrimaryHallName(film);
            sb.AppendLine(
                $"- filmId:{film.Id} | Ad:{fullTitle} | Tür:{film.Genres} | Süre:{film.FormattedDuration} ({film.DurationMinutes} dk) | IMDb:{film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture)} | Salon:{hall} | Özet:{film.Description}");
        }

        return sb.ToString();
    }

    private static string? ExtractGeminiCandidateText(string rawJson)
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
                    ? $"{film.Genres} türünde, {film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture)} IMDb puanlı vizyon filmi."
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
            ActiveProvider: "Gemini",
            StatusMessage: "Gemini Bağlı",
            AssistantReply: reply,
            Recommendations: items);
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

    private static string? ResolveGeminiApiKey()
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
            // Dosya okunamazsa null döner ve Ollama denenir.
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
