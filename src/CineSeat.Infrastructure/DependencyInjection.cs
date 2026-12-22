using CineSeat.Application.Interfaces;
using CineSeat.Application.Services;
using CineSeat.Infrastructure.Persistence;
using CineSeat.Infrastructure.Repositories;
using CineSeat.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CineSeat.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCineSeatInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Veritabanı bağlantı dizesi boş olamaz.", nameof(connectionString));
        }

        services.AddDbContext<CineSeatDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddScoped<IFilmRepository, FilmRepository>();
        services.AddScoped<IHallRepository, HallRepository>();
        services.AddScoped<IScreeningRepository, ScreeningRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IFilmService, FilmService>();
        services.AddScoped<IScreeningService, ScreeningService>();
        services.AddScoped<IBookingService, BookingService>();

        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(45) });
        services.AddSingleton<OllamaFilmRecommendationService>();
        services.AddScoped<IFilmRecommendationService, GeminiFilmRecommendationService>();

        return services;
    }
}
