namespace CineSeat.Application.DTOs;

public sealed record ScreeningSeatMapDto(
    int ScreeningId,
    int FilmId,
    string FilmTitle,
    string? FilmSubtitle,
    int HallId,
    string HallName,
    string HallFormat,
    DateTime StartTime,
    decimal HallPriceMultiplier,
    decimal StandardSeatPrice,
    decimal VipSeatPrice,
    decimal StudentDiscountRate,
    int RowCount,
    int SeatsPerRow,
    int TotalSeats,
    int BookedSeats,
    int AvailableSeats,
    IReadOnlyList<SeatMapItemDto> Seats);
