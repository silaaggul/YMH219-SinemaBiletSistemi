using CineSeat.Domain.Entities;

namespace CineSeat.Application.Interfaces;

public interface ICustomerRepository : IRepository<Customer>
{
    Task<Customer?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<Customer?> GetByEmailWithTicketsAsync(string email, CancellationToken cancellationToken = default);
}
