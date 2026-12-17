using CineSeat.Domain.Entities;

namespace CineSeat.Application.Interfaces;

public interface IScreeningRepository : IRepository<Screening>
{
    Task<Screening?> GetByIdWithDetailsAsync(int screeningId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Screening>> GetByFilmIdAsync(int filmId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Screening>> GetUpcomingActiveAsync(CancellationToken cancellationToken = default);
}
