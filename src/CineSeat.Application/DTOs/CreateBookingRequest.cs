using CineSeat.Domain.Enums;

namespace CineSeat.Application.DTOs;

public sealed record CreateBookingRequest(
    int ScreeningId,
    IReadOnlyList<string> SeatCodes,
    string CustomerFullName,
    string CustomerEmail,
    string CustomerPhoneNumber,
    TicketType TicketType,
    bool MarkAsPaidImmediately = false);
