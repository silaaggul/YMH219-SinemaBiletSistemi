using CineSeat.Domain.Entities;

namespace CineSeat.Application.Interfaces;

public interface ITicketRepository : IRepository<Ticket>
{
    Task<Ticket?> GetByPnrAsync(string pnrCode, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Ticket>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Ticket>> GetByCustomerEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Ticket>> GetByScreeningIdAsync(int screeningId, CancellationToken cancellationToken = default);

    Task<bool> IsSeatBookedAsync(int screeningId, int seatId, CancellationToken cancellationToken = default);
}
