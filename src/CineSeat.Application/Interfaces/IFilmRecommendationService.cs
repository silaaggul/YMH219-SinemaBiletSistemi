using CineSeat.Application.DTOs;

namespace CineSeat.Application.Interfaces;

/// <summary>
/// Kullanıcının sohbet geçmişi ve film tercihlerine göre katalogdaki filmlerden
/// Gemini API veya yerel Ollama üzerinden öneri üreten servis sözleşmesi.
/// </summary>
public interface IFilmRecommendationService
{
    bool IsApiKeyConfigured { get; }

    Task<string> DetectActiveProviderAsync(CancellationToken cancellationToken = default);

    Task<FilmRecommendationResponseDto> GetRecommendationsAsync(
        string userPreference,
        CancellationToken cancellationToken = default);

    Task<FilmRecommendationResponseDto> ChatAsync(
        IReadOnlyList<ChatTurnDto> conversationHistory,
        CancellationToken cancellationToken = default);
}
