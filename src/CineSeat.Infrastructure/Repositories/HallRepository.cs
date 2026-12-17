using CineSeat.Application.Interfaces;
using CineSeat.Domain.Entities;
using CineSeat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineSeat.Infrastructure.Repositories;

public sealed class HallRepository : Repository<Hall>, IHallRepository
{
    public HallRepository(CineSeatDbContext context)
        : base(context)
    {
    }

    public async Task<Hall?> GetByIdWithSeatsAsync(int hallId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Include(h => h.Seats)
            .FirstOrDefaultAsync(h => h.Id == hallId, cancellationToken);
    }

    public async Task<IReadOnlyList<Hall>> GetAllWithSeatsAsync(CancellationToken cancellationToken = default)
    {
        return await DbSet
            .Include(h => h.Seats)
            .OrderBy(h => h.Name)
            .ToListAsync(cancellationToken);
    }
}
