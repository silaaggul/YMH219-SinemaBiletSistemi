namespace CineSeat.Application.DTOs;

public sealed record FilmSummaryDto(
    int Id,
    string Title,
    string? Subtitle,
    string Genres,
    int ReleaseYear,
    int DurationMinutes,
    string FormattedDuration,
    decimal ImdbRating,
    string? PosterPath,
    bool IsFeatured,
    string? PrimaryHallName);
