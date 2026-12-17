using CineSeat.Application.Interfaces;
using CineSeat.Domain.Entities;
using CineSeat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CineSeat.Infrastructure.Repositories;

public sealed class FilmRepository : Repository<Film>, IFilmRepository
{
    public FilmRepository(CineSeatDbContext context)
        : base(context)
    {
    }

    public async Task<IReadOnlyList<Film>> GetAllWithScreeningsAsync(CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsSplitQuery()
            .Include(f => f.Screenings)
                .ThenInclude(s => s.Hall)
            .ToListAsync(cancellationToken);
    }

    public async Task<Film?> GetByIdWithScreeningsAsync(int filmId, CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsSplitQuery()
            .Include(f => f.Screenings)
                .ThenInclude(s => s.Hall)
            .Include(f => f.Screenings)
                .ThenInclude(s => s.Tickets)
            .FirstOrDefaultAsync(f => f.Id == filmId, cancellationToken);
    }

    public async Task<IReadOnlyList<Film>> GetFeaturedAsync(CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsSplitQuery()
            .Where(f => f.IsFeatured)
            .Include(f => f.Screenings)
                .ThenInclude(s => s.Hall)
            .ToListAsync(cancellationToken);
    }
}
