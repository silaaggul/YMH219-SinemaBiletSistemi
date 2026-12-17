namespace CineSeat.Application.DTOs;

public sealed record FilmDetailDto(
    int Id,
    string Title,
    string? Subtitle,
    string Description,
    string Genres,
    string Director,
    string Cast,
    int ReleaseYear,
    int DurationMinutes,
    string FormattedDuration,
    decimal ImdbRating,
    string? PosterPath,
    string? TrailerUrl,
    bool IsFeatured,
    string? PrimaryHallName,
    decimal HallPriceMultiplier,
    decimal StandardPrice,
    decimal VipPrice,
    IReadOnlyList<ScreeningSummaryDto> Screenings);
