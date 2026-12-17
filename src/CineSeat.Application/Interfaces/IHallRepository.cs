using CineSeat.Domain.Entities;

namespace CineSeat.Application.Interfaces;

public interface IHallRepository : IRepository<Hall>
{
    Task<Hall?> GetByIdWithSeatsAsync(int hallId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Hall>> GetAllWithSeatsAsync(CancellationToken cancellationToken = default);
}
