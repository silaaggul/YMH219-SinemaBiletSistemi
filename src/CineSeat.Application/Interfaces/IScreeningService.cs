using CineSeat.Application.DTOs;

namespace CineSeat.Application.Interfaces;

public interface IScreeningService
{
    Task<IReadOnlyList<ScreeningSummaryDto>> GetActiveScreeningsAsync(
        int? filmId = null,
        CancellationToken cancellationToken = default);

    Task<ScreeningSeatMapDto> GetScreeningSeatMapAsync(
        int screeningId,
        CancellationToken cancellationToken = default);
}
