using CineSeat.Application.Interfaces;
using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using CineSeat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineSeat.Infrastructure.Repositories;

public sealed class TicketRepository : Repository<Ticket>, ITicketRepository
{
    public TicketRepository(CineSeatDbContext context)
        : base(context)
    {
    }

    public async Task<Ticket?> GetByPnrAsync(string pnrCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(pnrCode))
        {
            return null;
        }

        string normalizedPnr = pnrCode.Trim().ToUpperInvariant();
        return await DbSet
            .AsSplitQuery()
            .Include(t => t.Seat)
            .Include(t => t.Customer)
            .Include(t => t.Screening)
                .ThenInclude(s => s!.Film)
            .Include(t => t.Screening)
                .ThenInclude(s => s!.Hall)
            .FirstOrDefaultAsync(t => t.PnrCode == normalizedPnr, cancellationToken);
    }

    public async Task<IReadOnlyList<Ticket>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsSplitQuery()
            .Where(t => t.CustomerId == customerId)
            .Include(t => t.Seat)
            .Include(t => t.Customer)
            .Include(t => t.Screening)
                .ThenInclude(s => s!.Film)
            .Include(t => t.Screening)
                .ThenInclude(s => s!.Hall)
            .OrderByDescending(t => t.PurchasedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Ticket>> GetByCustomerEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return Array.Empty<Ticket>();
        }

        string normalizedEmail = email.Trim().ToLowerInvariant();
        return await DbSet
            .AsSplitQuery()
            .Include(t => t.Seat)
            .Include(t => t.Customer)
            .Include(t => t.Screening)
                .ThenInclude(s => s!.Film)
            .Include(t => t.Screening)
                .ThenInclude(s => s!.Hall)
            .Where(t => t.Customer != null && t.Customer.Email == normalizedEmail)
            .OrderByDescending(t => t.PurchasedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Ticket>> GetByScreeningIdAsync(int screeningId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Where(t => t.ScreeningId == screeningId)
            .Include(t => t.Seat)
            .Include(t => t.Customer)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsSeatBookedAsync(int screeningId, int seatId, CancellationToken cancellationToken = default)
    {
        return await DbSet.AnyAsync(
            t => t.ScreeningId == screeningId
                && t.SeatId == seatId
                && t.Status != TicketStatus.Cancelled,
            cancellationToken);
    }
}
