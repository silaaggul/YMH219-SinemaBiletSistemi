using CineSeat.Domain.Entities;

namespace CineSeat.Application.Interfaces;

public interface IFilmRepository : IRepository<Film>
{
    Task<IReadOnlyList<Film>> GetAllWithScreeningsAsync(CancellationToken cancellationToken = default);

    Task<Film?> GetByIdWithScreeningsAsync(int filmId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Film>> GetFeaturedAsync(CancellationToken cancellationToken = default);
}
