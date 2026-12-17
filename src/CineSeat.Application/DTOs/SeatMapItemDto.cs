using CineSeat.Domain.Enums;

namespace CineSeat.Application.DTOs;

public sealed record SeatMapItemDto(
    int SeatId,
    string RowLabel,
    int SeatNumber,
    string SeatCode,
    SeatCategory Category,
    bool IsBooked,
    decimal StandardTicketPrice,
    decimal StudentTicketPrice);
