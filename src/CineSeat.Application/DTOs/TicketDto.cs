using CineSeat.Domain.Enums;

namespace CineSeat.Application.DTOs;

public sealed record TicketDto(
    int TicketId,
    string PnrCode,
    int ScreeningId,
    string FilmTitle,
    string HallName,
    DateTime StartTime,
    string SeatCode,
    SeatCategory SeatCategory,
    string CustomerName,
    string CustomerEmail,
    TicketType TicketType,
    TicketStatus Status,
    decimal UnitBasePrice,
    decimal DiscountAmount,
    decimal FinalPrice,
    DateTime PurchasedAt,
    DateTime? PaidAt,
    DateTime? CancelledAt);
