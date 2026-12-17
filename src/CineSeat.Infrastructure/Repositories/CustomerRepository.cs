using CineSeat.Application.Interfaces;
using CineSeat.Domain.Entities;
using CineSeat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineSeat.Infrastructure.Repositories;

public sealed class CustomerRepository : Repository<Customer>, ICustomerRepository
{
    public CustomerRepository(CineSeatDbContext context)
        : base(context)
    {
    }

    public async Task<Customer?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        string normalizedEmail = email.Trim().ToLowerInvariant();
        return await DbSet.FirstOrDefaultAsync(c => c.Email == normalizedEmail, cancellationToken);
    }

    public async Task<Customer?> GetByEmailWithTicketsAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        string normalizedEmail = email.Trim().ToLowerInvariant();
        return await DbSet
            .AsSplitQuery()
            .Include(c => c.Tickets)
                .ThenInclude(t => t.Seat)
            .Include(c => c.Tickets)
                .ThenInclude(t => t.Screening)
                    .ThenInclude(s => s!.Film)
            .Include(c => c.Tickets)
                .ThenInclude(t => t.Screening)
                    .ThenInclude(s => s!.Hall)
            .FirstOrDefaultAsync(c => c.Email == normalizedEmail, cancellationToken);
    }
}
