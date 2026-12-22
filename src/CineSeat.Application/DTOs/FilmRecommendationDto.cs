namespace CineSeat.Application.DTOs;

public sealed record ChatTurnDto(string Role, string Text);

public sealed record FilmRecommendationItemDto(
    int FilmId,
    string FilmTitle,
    string? FilmSubtitle,
    string Genres,
    string PrimaryHallName,
    decimal ImdbRating,
    string FormattedDuration,
    string? PosterPath,
    string Reason,
    int MatchScore);

public sealed record FilmRecommendationResponseDto(
    bool UsedGeminiApi,
    string ActiveProvider,
    string StatusMessage,
    string AssistantReply,
    IReadOnlyList<FilmRecommendationItemDto> Recommendations);
