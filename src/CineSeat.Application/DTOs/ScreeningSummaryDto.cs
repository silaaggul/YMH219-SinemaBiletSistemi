namespace CineSeat.Application.DTOs;

public sealed record ScreeningSummaryDto(
    int ScreeningId,
    int FilmId,
    string FilmTitle,
    int HallId,
    string HallName,
    string HallFormat,
    DateTime StartTime,
    decimal HallPriceMultiplier,
    decimal StandardPrice,
    decimal VipPrice,
    int TotalSeats,
    int BookedSeats,
    int AvailableSeats,
    bool IsActive);
