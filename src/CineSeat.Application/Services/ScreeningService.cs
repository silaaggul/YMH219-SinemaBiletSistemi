using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Domain.Common;
using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Application.Services;

public sealed class ScreeningService : IScreeningService
{
    private readonly IScreeningRepository _screeningRepository;

    public ScreeningService(IScreeningRepository screeningRepository)
    {
        _screeningRepository = screeningRepository ?? throw new ArgumentNullException(nameof(screeningRepository));
    }

    public async Task<IReadOnlyList<ScreeningSummaryDto>> GetActiveScreeningsAsync(
        int? filmId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Screening> screenings = filmId.HasValue
            ? await _screeningRepository.GetByFilmIdAsync(filmId.Value, cancellationToken)
            : await _screeningRepository.GetUpcomingActiveAsync(cancellationToken);

        return screenings
            .Where(s => s.IsActive)
            .OrderBy(s => s.StartTime)
            .Select(MapToSummaryDto)
            .ToList();
    }

    public async Task<ScreeningSeatMapDto> GetScreeningSeatMapAsync(
        int screeningId,
        CancellationToken cancellationToken = default)
    {
        Screening? screening = await _screeningRepository.GetByIdWithDetailsAsync(screeningId, cancellationToken);
        if (screening is null)
        {
            throw new EntityNotFoundException(nameof(Screening), screeningId);
        }

        if (screening.Hall is null)
        {
            throw new InvalidBookingException("Seansın salon bilgisi yüklenemedi.");
        }

        var orderedSeats = screening.Hall.Seats
            .OrderBy(s => s.RowLabel, StringComparer.Ordinal)
            .ThenBy(s => s.SeatNumber)
            .Select(seat => new SeatMapItemDto(
                SeatId: seat.Id,
                RowLabel: seat.RowLabel,
                SeatNumber: seat.SeatNumber,
                SeatCode: seat.SeatCode,
                Category: seat.Category,
                IsBooked: screening.IsSeatBooked(seat),
                StandardTicketPrice: screening.CalculateSeatPrice(seat, TicketType.Standard),
                StudentTicketPrice: screening.CalculateSeatPrice(seat, TicketType.Student)))
            .ToList();

        int totalSeats = orderedSeats.Count;
        int bookedSeats = orderedSeats.Count(s => s.IsBooked);
        int availableSeats = Math.Max(0, totalSeats - bookedSeats);

        return new ScreeningSeatMapDto(
            ScreeningId: screening.Id,
            FilmId: screening.FilmId,
            FilmTitle: screening.Film?.Title ?? string.Empty,
            FilmSubtitle: screening.Film?.Subtitle,
            HallId: screening.HallId,
            HallName: screening.Hall.Name,
            HallFormat: screening.Hall.Format,
            StartTime: screening.StartTime,
            HallPriceMultiplier: screening.HallPriceMultiplier,
            StandardSeatPrice: screening.CalculatePrice(SeatCategory.Standard, TicketType.Standard),
            VipSeatPrice: screening.CalculatePrice(SeatCategory.Vip, TicketType.Standard),
            StudentDiscountRate: PricingRules.StudentDiscountRate,
            RowCount: screening.Hall.RowCount,
            SeatsPerRow: screening.Hall.SeatsPerRow,
            TotalSeats: totalSeats,
            BookedSeats: bookedSeats,
            AvailableSeats: availableSeats,
            Seats: orderedSeats);
    }

    private static ScreeningSummaryDto MapToSummaryDto(Screening screening)
    {
        int totalSeats = screening.Hall?.TotalCapacity ?? PricingRules.TotalSeatsPerHall;
        int bookedSeats = screening.Tickets.Count(t => t.Status != TicketStatus.Cancelled);
        int availableSeats = Math.Max(0, totalSeats - bookedSeats);

        return new ScreeningSummaryDto(
            ScreeningId: screening.Id,
            FilmId: screening.FilmId,
            FilmTitle: screening.Film?.Title ?? string.Empty,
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
