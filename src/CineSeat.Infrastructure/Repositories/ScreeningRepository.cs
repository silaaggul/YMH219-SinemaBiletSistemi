using CineSeat.Application.Interfaces;
using CineSeat.Domain.Entities;
using CineSeat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineSeat.Infrastructure.Repositories;

public sealed class ScreeningRepository : Repository<Screening>, IScreeningRepository
{
    public ScreeningRepository(CineSeatDbContext context)
        : base(context)
    {
    }

    public async Task<Screening?> GetByIdWithDetailsAsync(int screeningId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsSplitQuery()
            .Include(s => s.Film)
            .Include(s => s.Hall)
                .ThenInclude(h => h!.Seats)
            .Include(s => s.Tickets)
                .ThenInclude(t => t.Seat)
            .Include(s => s.Tickets)
                .ThenInclude(t => t.Customer)
            .FirstOrDefaultAsync(s => s.Id == screeningId, cancellationToken);
    }

    public async Task<IReadOnlyList<Screening>> GetByFilmIdAsync(int filmId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsSplitQuery()
            .Where(s => s.FilmId == filmId)
            .Include(s => s.Film)
            .Include(s => s.Hall)
            .Include(s => s.Tickets)
            .OrderBy(s => s.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Screening>> GetUpcomingActiveAsync(CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsSplitQuery()
            .Where(s => s.IsActive)
            .Include(s => s.Film)
            .Include(s => s.Hall)
            .Include(s => s.Tickets)
            .OrderBy(s => s.StartTime)
            .ToListAsync(cancellationToken);
    }
}
