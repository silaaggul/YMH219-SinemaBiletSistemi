using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Domain.Common;
using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Application.Services;

public sealed class FilmService : IFilmService
{
    private readonly IFilmRepository _filmRepository;

    public FilmService(IFilmRepository filmRepository)
    {
        _filmRepository = filmRepository ?? throw new ArgumentNullException(nameof(filmRepository));
    }

    public async Task<IReadOnlyList<FilmSummaryDto>> GetAllFilmsAsync(
        string? searchTerm = null,
        string? genre = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Film> films = await _filmRepository.GetAllWithScreeningsAsync(cancellationToken);

        IEnumerable<Film> query = films;

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string trimmedSearch = searchTerm.Trim();
            query = query.Where(f =>
                f.Title.Contains(trimmedSearch, StringComparison.OrdinalIgnoreCase)
                || (f.Subtitle is not null && f.Subtitle.Contains(trimmedSearch, StringComparison.OrdinalIgnoreCase))
                || f.Director.Contains(trimmedSearch, StringComparison.OrdinalIgnoreCase)
                || f.Cast.Contains(trimmedSearch, StringComparison.OrdinalIgnoreCase)
                || f.Genres.Contains(trimmedSearch, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(genre))
        {
            string trimmedGenre = genre.Trim();
            query = query.Where(f =>
                f.Genres.Contains(trimmedGenre, StringComparison.OrdinalIgnoreCase));
        }

        return query
            .OrderByDescending(f => f.IsFeatured)
            .ThenBy(f => f.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(MapToSummaryDto)
            .ToList();
    }

    public async Task<IReadOnlyList<FilmSummaryDto>> GetFeaturedFilmsAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Film> films = await _filmRepository.GetFeaturedAsync(cancellationToken);

        return films
            .OrderBy(f => f.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(MapToSummaryDto)
            .ToList();
    }

    public async Task<FilmDetailDto> GetFilmDetailAsync(
        int filmId,
        CancellationToken cancellationToken = default)
    {
        Film? film = await _filmRepository.GetByIdWithScreeningsAsync(filmId, cancellationToken);
        if (film is null)
        {
            throw new EntityNotFoundException(nameof(Film), filmId);
        }

        var activeScreenings = film.Screenings
            .Where(s => s.IsActive)
            .OrderBy(s => s.StartTime)
            .ToList();

        Screening? primaryScreening = activeScreenings.FirstOrDefault();

        decimal hallMultiplier = primaryScreening?.HallPriceMultiplier ?? 1.00m;
        decimal standardPrice = primaryScreening is not null
            ? primaryScreening.CalculatePrice(SeatCategory.Standard, TicketType.Standard)
            : 0m;
        decimal vipPrice = primaryScreening is not null
            ? primaryScreening.CalculatePrice(SeatCategory.Vip, TicketType.Standard)
            : 0m;

        var screeningDtos = activeScreenings
            .Select(s => MapToScreeningSummaryDto(s, film.Title))
            .ToList();

        return new FilmDetailDto(
            Id: film.Id,
            Title: film.Title,
            Subtitle: film.Subtitle,
            Description: film.Description,
            Genres: film.Genres,
            Director: film.Director,
            Cast: film.Cast,
            ReleaseYear: film.ReleaseYear,
            DurationMinutes: film.DurationMinutes,
            FormattedDuration: film.FormattedDuration,
            ImdbRating: film.ImdbRating,
            PosterPath: film.PosterPath,
            TrailerUrl: film.TrailerUrl,
            IsFeatured: film.IsFeatured,
            PrimaryHallName: primaryScreening?.Hall?.Name,
            HallPriceMultiplier: hallMultiplier,
            StandardPrice: standardPrice,
            VipPrice: vipPrice,
            Screenings: screeningDtos);
    }

    private static FilmSummaryDto MapToSummaryDto(Film film)
    {
        string? primaryHallName = film.Screenings
            .Where(s => s.IsActive && s.Hall is not null)
            .OrderBy(s => s.StartTime)
            .Select(s => s.Hall!.Name)
            .FirstOrDefault();

        return new FilmSummaryDto(
            Id: film.Id,
            Title: film.Title,
            Subtitle: film.Subtitle,
            Genres: film.Genres,
            ReleaseYear: film.ReleaseYear,
            DurationMinutes: film.DurationMinutes,
            FormattedDuration: film.FormattedDuration,
            ImdbRating: film.ImdbRating,
            PosterPath: film.PosterPath,
            IsFeatured: film.IsFeatured,
            PrimaryHallName: primaryHallName);
    }

    private static ScreeningSummaryDto MapToScreeningSummaryDto(Screening screening, string filmTitle)
    {
        int totalSeats = screening.Hall?.TotalCapacity ?? PricingRules.TotalSeatsPerHall;
        int bookedSeats = screening.Tickets.Count(t => t.Status != TicketStatus.Cancelled);
        int availableSeats = Math.Max(0, totalSeats - bookedSeats);

        return new ScreeningSummaryDto(
            ScreeningId: screening.Id,
            FilmId: screening.FilmId,
            FilmTitle: filmTitle,
            HallId: screening.HallId,
            HallName: screening.Hall?.Name ?? string.Empty,
            HallFormat: screening.Hall?.Format ?? string.Empty,
            StartTime: screening.StartTime,
            HallPriceMultiplier: screening.HallPriceMultiplier,
            StandardPrice: screening.CalculatePrice(SeatCategory.Standard, TicketType.Standard),
            VipPrice: screening.CalculatePrice(SeatCategory.Vip, TicketType.Standard),
            TotalSeats: totalSeats,
            BookedSeats: bookedSeats,
            AvailableSeats: availableSeats,
            IsActive: screening.IsActive);
    }
}
