using CineSeat.Application.DTOs;

namespace CineSeat.Application.Interfaces;

public interface IBookingService
{
    Task<IReadOnlyList<TicketDto>> CreateBookingAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<TicketDto> MarkTicketAsPaidAsync(
        string pnrCode,
        CancellationToken cancellationToken = default);

    Task<TicketDto> CancelTicketAsync(
        string pnrCode,
        CancellationToken cancellationToken = default);

    Task<TicketDto> GetTicketByPnrAsync(
        string pnrCode,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TicketDto>> GetTicketsByCustomerEmailAsync(
        string email,
        CancellationToken cancellationToken = default);
}
