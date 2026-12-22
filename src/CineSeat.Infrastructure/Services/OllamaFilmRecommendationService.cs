using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CineSeat.Application.DTOs;
using CineSeat.Domain.Entities;

namespace CineSeat.Infrastructure.Services;

/// <summary>
/// Yerel ağdaki veya macOS ana makinedeki Ollama sunucusunun /api/chat endpoint'i
/// üzerinden katalog tabanlı (halüsinasyon korumalı) film önerileri üretir.
/// Hem yapılandırılmış JSON yanıtlarını hem de düz Türkçe sohbet yanıtlarını güvenle işler.
/// </summary>
public sealed class OllamaFilmRecommendationService
{
    private const string DefaultBaseUrl = "http://10.196.140.113:11434";
    private const string DefaultModel = "qwen2.5:3b";
    private static readonly Uri DefaultBaseUri = new(DefaultBaseUrl, UriKind.Absolute);
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    public OllamaFilmRecommendationService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public Uri BaseUri => ResolveBaseUri();

    public string BaseUrl => BaseUri.ToString().TrimEnd('/');

    public string ModelName => ResolveEnv("OLLAMA_MODEL", DefaultModel);

    public async Task<bool> IsReachableAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(2.5));

            Uri tagsUri = new(BaseUri, "/api/tags");
            using HttpResponseMessage response = await _httpClient.GetAsync(tagsUri, cts.Token);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<(FilmRecommendationResponseDto? Result, string? Error)> ChatAsync(
        IReadOnlyList<Film> candidateFilms,
        IReadOnlyList<Film> fullCatalog,
        IReadOnlyList<ChatTurnDto> conversationHistory,
        CancellationToken cancellationToken = default)
    {
        Uri baseUri = BaseUri;
        Uri chatUri = new(baseUri, "/api/chat");
        string model = ModelName;

        string latestUserText = conversationHistory
            .LastOrDefault(t => string.Equals(t.Role, "user", StringComparison.OrdinalIgnoreCase))?.Text?.Trim()
            ?? string.Empty;

        // Selamlama veya çok kısa/belirsiz girdilerde film kartı basma; nazikçe tercih sor
        if (TryBuildGreetingOrClarificationReply(latestUserText, out string politeReply))
        {
            if (await IsReachableAsync(cancellationToken))
            {
                return (new FilmRecommendationResponseDto(
                    UsedGeminiApi: false,
                    ActiveProvider: "Ollama",
                    StatusMessage: $"Ollama Yerel ({model})",
                    AssistantReply: politeReply,
                    Recommendations: Array.Empty<FilmRecommendationItemDto>()), null);
            }
        }

        var messages = new List<object>
        {
            new
            {
                role = "system",
                content = BuildSystemPrompt(candidateFilms)
            }
        };

        foreach (ChatTurnDto turn in conversationHistory.Where(t => !string.IsNullOrWhiteSpace(t.Text)).TakeLast(10))
        {
            string role = string.Equals(turn.Role, "model", StringComparison.OrdinalIgnoreCase)
                || string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                    ? "assistant"
                    : "user";

            messages.Add(new { role, content = turn.Text.Trim() });
        }

        if (messages.Count == 1)
        {
            messages.Add(new { role = "user", content = "Bana vizyondaki filmlerden önerir misin?" });
        }

        var payload = new
        {
            model,
            stream = false,
            messages,
            options = new
            {
                temperature = 0.5
            }
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, chatUri)
            {
                Content = JsonContent.Create(payload)
            };

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return (null, $"Ollama sunucusu hata döndürdü (HTTP {(int)response.StatusCode} - {chatUri}).");
            }

            string rawJson = await response.Content.ReadAsStringAsync(cancellationToken);
            string? content = ExtractAssistantContent(rawJson);
            if (string.IsNullOrWhiteSpace(content))
            {
                return (new FilmRecommendationResponseDto(
                    UsedGeminiApi: false,
                    ActiveProvider: "Ollama",
                    StatusMessage: $"Ollama Yerel ({model})",
                    AssistantReply: "Merhaba! Nasıl bir film izlemek istediğini yazarsan vizyondaki filmlerden önerebilirim.",
                    Recommendations: Array.Empty<FilmRecommendationItemDto>()), null);
            }

            FilmRecommendationResponseDto result = ParseResponseSafely(content, fullCatalog, candidateFilms, model);
            return (result, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, $"Ollama sunucusu zaman aşımına uğradı ({BaseUrl}).");
        }
        catch (HttpRequestException ex)
        {
            return (null, $"Ollama sunucusuna bağlanılamadı ({BaseUrl}): {ex.Message}");
        }
        catch (Exception ex)
        {
            return (null, $"Ollama isteğinde beklenmeyen hata: {ex.Message}");
        }
    }

    private static string BuildSystemPrompt(IReadOnlyList<Film> candidates)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Sen CineSeat sinema asistanısın. Aşağıda veritabanındaki gerçek vizyon filmleri zaten verilmiştir.");
        sb.AppendLine("KURALLAR:");
        sb.AppendLine("1. Asla 'Özür dilerim, veritabanımızda...' gibi reddedici cümleler kurma; elindeki listeden 2-3 film seç.");
        sb.AppendLine("2. Sadece aşağıdaki filmId değerlerini öner; liste dışı film, özet veya genel dolgu cümlesi ('Bu filmler genellikle...' gibi) yazma.");
        sb.AppendLine("3. reply alanında YALNIZCA tek kısa, doğal Türkçe giriş cümlesi yaz (ör: 'Mutlu hissettiğin için şu filmleri seçtim:'). Markdown kullanma.");
        sb.AppendLine("4. Yalnızca şu JSON biçiminde dön: {\"reply\":\"...\",\"recommendations\":[{\"filmId\":1,\"matchScore\":92}]}");
        sb.AppendLine();
        sb.AppendLine("Vizyondaki Filmler:");

        foreach (Film film in candidates)
        {
            string fullTitle = string.IsNullOrWhiteSpace(film.Subtitle)
                ? film.Title
                : $"{film.Title}: {film.Subtitle}";
            string hall = film.Screenings
                .FirstOrDefault(s => s.IsActive && s.Hall is not null)?
                .Hall?.Name ?? "Salon Gösterimi";

            sb.AppendLine(
                $"- filmId:{film.Id} | Ad:{fullTitle} | Tür:{film.Genres} | Süre:{film.FormattedDuration} | IMDb:{film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture)} | Salon:{hall}");
        }

        return sb.ToString();
    }

    private static bool TryBuildGreetingOrClarificationReply(string userText, out string reply)
    {
        reply = string.Empty;
        string normalized = Regex.Replace((userText ?? string.Empty).ToLower(Tr), @"[^\p{L}\p{N}\s]", " ").Trim();
        normalized = Regex.Replace(normalized, @"\s+", " ");

        if (string.IsNullOrWhiteSpace(normalized))
        {
            reply = "Sana en uygun filmi önerebilmem için ruh halini, sevdiğin bir türü veya süre tercihini yazar mısın?";
            return true;
        }

        string[] greetings =
        {
            "merhaba", "selam", "selamlar", "slm", "hey", "hi", "hello",
            "gunaydin", "günaydın", "iyi aksamlar", "iyi akşamlar", "iyi gunler", "iyi günler",
            "nasilsin", "nasılsın", "naber", "merhaba nasilsin", "merhaba nasılsın", "selam nasılsın"
        };

        if (greetings.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            reply = "Merhaba! Bugün nasıl bir ruh halindesin? İstediğin film türünü (ör. komedi, bilim kurgu, dram) veya süre tercihini yazarsan vizyondaki filmlerden sana uygun olanları seçeyim.";
            return true;
        }

        string[] validShortKeywords = { "aşk", "ask", "suç", "suc", "vip", "imax", "dram", "aile", "türk", "turk", "kısa", "kisa" };
        if (normalized.Length <= 4 && !validShortKeywords.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            reply = "Sana doğru filmleri önerebilmem için biraz daha ipucu verir misin? Ruh halini, sevdiğin bir türü veya süre tercihini yazabilirsin.";
            return true;
        }

        return false;
    }

    private static string? ExtractAssistantContent(string rawJson)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.TryGetProperty("message", out JsonElement msgEl)
                && msgEl.ValueKind == JsonValueKind.Object
                && msgEl.TryGetProperty("content", out JsonElement contentEl))
            {
                return contentEl.GetString();
            }

            if (doc.RootElement.TryGetProperty("response", out JsonElement responseEl))
            {
                return responseEl.GetString();
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static FilmRecommendationResponseDto ParseResponseSafely(
        string content,
        IReadOnlyList<Film> fullCatalog,
        IReadOnlyList<Film> candidates,
        string modelName)
    {
        string cleaned = StripCodeFences(content);
        Dictionary<int, Film> byId = fullCatalog.ToDictionary(f => f.Id);
        var results = new List<FilmRecommendationItemDto>();
        var seenIds = new HashSet<int>();
        string reply = string.Empty;

        // 1. İlk '{' ile son '}' arasını yakalayıp JSON olarak çözmeyi dene
        string? jsonSlice = ExtractJsonObjectSlice(cleaned);
        if (!string.IsNullOrWhiteSpace(jsonSlice))
        {
            try
            {
                OllamaChatPayload? parsed = JsonSerializer.Deserialize<OllamaChatPayload>(jsonSlice, JsonOptions);
                if (parsed is not null)
                {
                    reply = FirstNonEmpty(parsed.Reply, parsed.Message, parsed.Response, parsed.Text, parsed.Answer) ?? string.Empty;

                    if (parsed.Recommendations is not null)
                    {
                        foreach (OllamaRecommendationItem rec in parsed.Recommendations)
                        {
                            Film? film = ResolveCatalogFilm(rec, byId, fullCatalog);
                            if (film is null || !seenIds.Add(film.Id))
                            {
                                continue;
                            }

                            int score = Math.Clamp(rec.MatchScore <= 0 ? 90 : rec.MatchScore, 72, 99);
                            results.Add(MapToDto(film, BuildDatabaseFilmDescription(film), score));
                            if (results.Count >= 3)
                            {
                                break;
                            }
                        }
                    }
                }
            }
            catch
            {
                // JSON parse başarısızsa aşağıda düz metin olarak işlenir; hata fırlatılmaz.
            }
        }

        // 2. Ham metin içinde geçen FilmId:XX / matchScore:YY kalıplarını yakalayıp DB ile eşleştir
        //    (Model JSON yerine düz metinde "FilmId:12, matchScore:86" döndürdüğünde kartlar boş kalmasın)
        if (results.Count < 3)
        {
            ExtractFilmIdsFromRawText(cleaned, byId, seenIds, results);
        }

        // 3. Düz metin içinde gerçek katalog filmlerinden bahsedilmişse yalnızca DB kayıtlarıyla eşleştir
        if (results.Count == 0)
        {
            foreach (Film film in candidates.Concat(fullCatalog))
            {
                if (cleaned.Contains(film.Title, StringComparison.OrdinalIgnoreCase) && seenIds.Add(film.Id))
                {
                    results.Add(MapToDto(film, BuildDatabaseFilmDescription(film), 90));
                    if (results.Count >= 3)
                    {
                        break;
                    }
                }
            }
        }

        // 4. Yanıt metnini teknik/ham satırlardan, prompt kalıntılarından ve markdown işaretlerinden temizle
        reply = CleanModelText(reply);

        if (string.IsNullOrWhiteSpace(reply))
        {
            string cleanedFallback = CleanModelText(cleaned);
            reply = results.Count > 0
                ? (!string.IsNullOrWhiteSpace(cleanedFallback)
                    ? cleanedFallback
                    : "İsteğine göre vizyondaki CineSeat filmlerinden en uygun seçenekleri seçtim:")
                : (!string.IsNullOrWhiteSpace(cleanedFallback)
                    ? cleanedFallback
                    : "Merhaba! Nasıl bir film izlemek istediğini yazarsan vizyondaki filmlerden önerebilirim.");
        }

        return new FilmRecommendationResponseDto(
            UsedGeminiApi: false,
            ActiveProvider: "Ollama",
            StatusMessage: $"Ollama Yerel ({modelName})",
            AssistantReply: reply,
            Recommendations: results);
    }

    private static void ExtractFilmIdsFromRawText(
        string text,
        Dictionary<int, Film> byId,
        HashSet<int> seenIds,
        List<FilmRecommendationItemDto> results)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        MatchCollection matches = Regex.Matches(
            text,
            @"(?i)\bfilm\s*_?\s*id\s*[:=]\s*""?(\d+)""?(?:[^\r\n]{0,60}?\bmatch\s*_?\s*score\s*[:=]\s*""?(\d+)""?)?");

        foreach (Match match in matches)
        {
            if (results.Count >= 3)
            {
                break;
            }

            if (!int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int filmId))
            {
                continue;
            }

            if (!byId.TryGetValue(filmId, out Film? film) || !seenIds.Add(film.Id))
            {
                continue;
            }

            int score = 90;
            if (match.Groups[2].Success
                && int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedScore))
            {
                score = Math.Clamp(parsedScore, 72, 99);
            }

            results.Add(MapToDto(film, BuildDatabaseFilmDescription(film), score));
        }
    }

    private static string BuildDatabaseFilmDescription(Film film)
    {
        string hall = film.Screenings
            .FirstOrDefault(s => s.IsActive && s.Hall is not null)?
            .Hall?.Name ?? "Salon Gösterimi";

        return $"{film.Genres}  •  {film.FormattedDuration}  •  IMDb {film.ImdbRating.ToString("0.0", CultureInfo.InvariantCulture)}  •  {hall}";
    }

    private static string CleanModelText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string cleaned = text;

        // Prompt şablonu ve ham kalıpları temizle
        string[] promptArtifacts =
        {
            "Samimi Türkçe sohbet yanıtı.",
            "Samimi Türkçe sohbet yanıtı",
            "Tek satırlık kısa Türkçe gerekçe.",
            "Tek satırlık kısa Türkçe gerekçe",
            "Samimi 1-2 cümlelik Türkçe yanıt.",
            "Samimi 1-2 cümlelik Türkçe yanıt",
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

        // Teknik FilmId / matchScore / recommendations satır ve parçalarını temizle
        cleaned = Regex.Replace(cleaned, @"(?im)^.*?\b(film\s*_?\s*id|match\s*_?\s*score|recommendations)\s*[:=].*$", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)\bfilm\s*_?\s*id\s*[:=]\s*""?\d+""?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)\bmatch\s*_?\s*score\s*[:=]\s*""?\d+""?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)""?(reply|recommendations)""?\s*:\s*", string.Empty);

        // Reddedici kalıpları ve genel dolgu cümlelerini temizle
        cleaned = Regex.Replace(cleaned, @"(?i)özür dilerim[^.!?\n]*veritaban[^.!?\n]*[.!?]?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)veritabanımızda\s+film\s+önerileri\s+yapabilmem[^.!?\n]*[.!?]?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)bu filmler genellikle[^.!?\n]*[.!?]?", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?i)bu film(?:ler)? genellikle[^.!?\n]*[.!?]?", string.Empty);

        // Markdown vurgularını (**kalın**, __altı çizili__, `kod`, # başlık) temizle
        cleaned = Regex.Replace(cleaned, @"\*\*(.*?)\*\*", "$1", RegexOptions.Singleline);
        cleaned = Regex.Replace(cleaned, @"__(.*?)__", "$1", RegexOptions.Singleline);
        cleaned = cleaned.Replace("**", string.Empty, StringComparison.Ordinal);
        cleaned = cleaned.Replace("__", string.Empty, StringComparison.Ordinal);
        cleaned = cleaned.Replace("`", string.Empty, StringComparison.Ordinal);
        cleaned = Regex.Replace(cleaned, @"^\s*#{1,6}\s+", string.Empty, RegexOptions.Multiline);
        cleaned = Regex.Replace(cleaned, @"[\{\}\[\]]", string.Empty);
        cleaned = Regex.Replace(cleaned, @"(?m)^\s*[-•*,:;]+\s*$", string.Empty);
        cleaned = Regex.Replace(cleaned, @"[ \t]{2,}", " ");
        cleaned = Regex.Replace(cleaned, @"\n{3,}", "\n\n");

        cleaned = cleaned.Trim().Trim('"', ',', ';');
        return cleaned.Trim();
    }

    private static Film? ResolveCatalogFilm(
        OllamaRecommendationItem rec,
        Dictionary<int, Film> byId,
        IReadOnlyList<Film> fullCatalog)
    {
        int id = rec.FilmId > 0 ? rec.FilmId : rec.Id;
        if (id > 0 && byId.TryGetValue(id, out Film? byIdMatch))
        {
            return byIdMatch;
        }

        string? title = FirstNonEmpty(rec.Title, rec.FilmTitle, rec.Name);
        if (!string.IsNullOrWhiteSpace(title))
        {
            return fullCatalog.FirstOrDefault(f =>
                string.Equals(f.Title, title, StringComparison.OrdinalIgnoreCase)
                || title.Contains(f.Title, StringComparison.OrdinalIgnoreCase));
        }

        return null;
    }

    private static string? ExtractJsonObjectSlice(string text)
    {
        int firstBrace = text.IndexOf('{');
        int lastBrace = text.LastIndexOf('}');
        if (firstBrace >= 0 && lastBrace > firstBrace)
        {
            return text[firstBrace..(lastBrace + 1)];
        }

        return null;
    }

    private static string StripCodeFences(string text)
    {
        string cleaned = text.Trim();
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
        }

        return cleaned.Trim();
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static FilmRecommendationItemDto MapToDto(Film film, string reason, int matchScore)
    {
        string hall = film.Screenings
            .FirstOrDefault(s => s.IsActive && s.Hall is not null)?
            .Hall?.Name ?? "Salon Gösterimi";

        return new FilmRecommendationItemDto(
            FilmId: film.Id,
            FilmTitle: film.Title,
            FilmSubtitle: film.Subtitle,
            Genres: film.Genres,
            PrimaryHallName: hall,
            ImdbRating: film.ImdbRating,
            FormattedDuration: film.FormattedDuration,
            PosterPath: film.PosterPath,
            Reason: reason,
            MatchScore: matchScore);
    }

    private static Uri ResolveBaseUri()
    {
        string raw = ResolveEnv("OLLAMA_BASE_URL", DefaultBaseUrl);
        string cleaned = raw.Trim().Trim('"', '\'').Trim().TrimEnd('/');

        if (Uri.TryCreate(cleaned, UriKind.Absolute, out Uri? baseUri)
            && (string.Equals(baseUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return baseUri;
        }

        return DefaultBaseUri;
    }

    private static string ResolveEnv(string name, string fallback)
    {
        string? proc = Environment.GetEnvironmentVariable(name);
        if (!string.IsNullOrWhiteSpace(proc))
        {
            string cleaned = proc.Trim().Trim('"', '\'').Trim();
            if (!string.IsNullOrWhiteSpace(cleaned))
            {
                return cleaned;
            }
        }

        string? user = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User);
        if (!string.IsNullOrWhiteSpace(user))
        {
            string cleaned = user.Trim().Trim('"', '\'').Trim();
            if (!string.IsNullOrWhiteSpace(cleaned))
            {
                return cleaned;
            }
        }

        return fallback;
    }

    private sealed class OllamaChatPayload
    {
        public string? Reply { get; set; }

        public string? Message { get; set; }

        public string? Response { get; set; }

        public string? Text { get; set; }

        public string? Answer { get; set; }

        public List<OllamaRecommendationItem>? Recommendations { get; set; }
    }

    private sealed class OllamaRecommendationItem
    {
        public int FilmId { get; set; }

        public int Id { get; set; }

        public string? Title { get; set; }

        public string? FilmTitle { get; set; }

        public string? Name { get; set; }

        public int MatchScore { get; set; }

        public string? Reason { get; set; }
    }
}
