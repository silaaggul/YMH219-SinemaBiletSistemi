using CineSeat.Application.DTOs;

namespace CineSeat.Application.Interfaces;

public interface IFilmService
{
    Task<IReadOnlyList<FilmSummaryDto>> GetAllFilmsAsync(
        string? searchTerm = null,
        string? genre = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<FilmSummaryDto>> GetFeaturedFilmsAsync(CancellationToken cancellationToken = default);

    Task<FilmDetailDto> GetFilmDetailAsync(int filmId, CancellationToken cancellationToken = default);
}
