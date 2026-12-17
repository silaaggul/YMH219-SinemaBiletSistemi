using System.Reflection;
using System.Text.RegularExpressions;
using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Application.Services;
using CineSeat.Domain.Common;
using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;
using Xunit;

namespace CineSeat.Tests;

public class ApplicationServiceTests
{
    [Fact]
    public async Task FilmService_ShouldListFilterAndReturnFilmDetailsWithScreenings()
    {
        var context = CreateSeededTestContext();
        var filmService = new FilmService(context.FilmRepository);

        IReadOnlyList<FilmSummaryDto> allFilms = await filmService.GetAllFilmsAsync();
        Assert.Equal(2, allFilms.Count);

        IReadOnlyList<FilmSummaryDto> sciFiFilms = await filmService.GetAllFilmsAsync(genre: "Bilim Kurgu");
        Assert.Single(sciFiFilms);
        Assert.Equal("Interstellar", sciFiFilms[0].Title);

        IReadOnlyList<FilmSummaryDto> searchByTitle = await filmService.GetAllFilmsAsync(searchTerm: "Ters Yüz");
        Assert.Single(searchByTitle);
        Assert.Equal("Ters Yüz 2", searchByTitle[0].Title);

        FilmDetailDto detail = await filmService.GetFilmDetailAsync(context.Interstellar.Id);
        Assert.Equal("Interstellar", detail.Title);
        Assert.Equal("Salon 1 - IMAX Laser", detail.PrimaryHallName);
        Assert.Equal(1.35m, detail.HallPriceMultiplier);
        Assert.Equal(216.00m, detail.StandardPrice);
        Assert.Equal(270.00m, detail.VipPrice);
        Assert.Single(detail.Screenings);
        Assert.Equal(60, detail.Screenings[0].AvailableSeats);
    }

    [Fact]
    public async Task ScreeningService_ShouldReturn60SeatMapWithCorrectCategoriesAvailabilityAndPrices()
    {
        var context = CreateSeededTestContext();
        var screeningService = new ScreeningService(context.ScreeningRepository);
        var bookingService = new BookingService(
            context.ScreeningRepository,
            context.CustomerRepository,
            context.TicketRepository,
            context.UnitOfWork);

        await bookingService.CreateBookingAsync(new CreateBookingRequest(
            ScreeningId: context.ClassicScreening.Id,
            SeatCodes: new[] { "A5", "E6" },
            CustomerFullName: "Sıla Akgül",
            CustomerEmail: "sila@example.com",
            CustomerPhoneNumber: "05551234567",
            TicketType: TicketType.Standard));

        ScreeningSeatMapDto seatMap = await screeningService.GetScreeningSeatMapAsync(context.ClassicScreening.Id);

        Assert.Equal(60, seatMap.TotalSeats);
        Assert.Equal(60, seatMap.Seats.Count);
        Assert.Equal(2, seatMap.BookedSeats);
        Assert.Equal(58, seatMap.AvailableSeats);
        Assert.Equal(PricingRules.StudentDiscountRate, seatMap.StudentDiscountRate);

        SeatMapItemDto seatA5 = seatMap.Seats.Single(s => s.SeatCode == "A5");
        SeatMapItemDto seatA6 = seatMap.Seats.Single(s => s.SeatCode == "A6");
        SeatMapItemDto seatE6 = seatMap.Seats.Single(s => s.SeatCode == "E6");

        Assert.Equal(SeatCategory.Standard, seatA5.Category);
        Assert.True(seatA5.IsBooked);
        Assert.Equal(130.00m, seatA5.StandardTicketPrice);
        Assert.Equal(97.50m, seatA5.StudentTicketPrice);

        Assert.False(seatA6.IsBooked);

        Assert.Equal(SeatCategory.Vip, seatE6.Category);
        Assert.True(seatE6.IsBooked);
        Assert.Equal(200.00m, seatE6.StandardTicketPrice);
        Assert.Equal(150.00m, seatE6.StudentTicketPrice);
    }

    [Fact]
    public async Task BookingService_StudentBooking_ShouldApply25PercentDiscountCreateCustomerAndMarkAsPaid()
    {
        var context = CreateSeededTestContext();
        var bookingService = new BookingService(
            context.ScreeningRepository,
            context.CustomerRepository,
            context.TicketRepository,
            context.UnitOfWork);

        IReadOnlyList<TicketDto> tickets = await bookingService.CreateBookingAsync(new CreateBookingRequest(
            ScreeningId: context.ImaxScreening.Id,
            SeatCodes: new[] { "B4", "F7" },
            CustomerFullName: "Sıla Akgül",
            CustomerEmail: "SILA@EXAMPLE.COM",
            CustomerPhoneNumber: "05551234567",
            TicketType: TicketType.Student));

        Assert.Equal(2, tickets.Count);
        Assert.Equal(1, context.UnitOfWork.CommitCount);
        Assert.Equal(0, context.UnitOfWork.RollbackCount);

        // IMAX (x1.35): Standart 160*1.35=216 -> %25 öğrenci indirimi = 162.00
        TicketDto standardSeatTicket = tickets.Single(t => t.SeatCode == "B4");
        Assert.Matches(new Regex("^CS-[A-Z0-9]{6}$"), standardSeatTicket.PnrCode);
        Assert.Equal(TicketType.Student, standardSeatTicket.TicketType);
        Assert.Equal(TicketStatus.Reserved, standardSeatTicket.Status);
        Assert.Equal(216.00m, standardSeatTicket.UnitBasePrice);
        Assert.Equal(54.00m, standardSeatTicket.DiscountAmount);
        Assert.Equal(162.00m, standardSeatTicket.FinalPrice);

        // IMAX (x1.35): VIP 200*1.35=270 -> %25 öğrenci indirimi = 202.50
        TicketDto vipSeatTicket = tickets.Single(t => t.SeatCode == "F7");
        Assert.Equal(270.00m, vipSeatTicket.UnitBasePrice);
        Assert.Equal(67.50m, vipSeatTicket.DiscountAmount);
        Assert.Equal(202.50m, vipSeatTicket.FinalPrice);

        decimal totalAmount = tickets.Sum(t => t.FinalPrice);
        Assert.Equal(364.50m, totalAmount);

        // Ödeme geçişi
        TicketDto paidTicket = await bookingService.MarkTicketAsPaidAsync(standardSeatTicket.PnrCode);
        Assert.Equal(TicketStatus.Paid, paidTicket.Status);
        Assert.NotNull(paidTicket.PaidAt);

        // PNR ve müşteri e-postası ile sorgulama
        TicketDto fetchedByPnr = await bookingService.GetTicketByPnrAsync(standardSeatTicket.PnrCode);
        Assert.Equal(TicketStatus.Paid, fetchedByPnr.Status);

        IReadOnlyList<TicketDto> customerTickets = await bookingService.GetTicketsByCustomerEmailAsync("sila@example.com");
        Assert.Equal(2, customerTickets.Count);
    }

    [Fact]
    public async Task BookingService_WhenSeatAlreadyBooked_ShouldThrowAndRollbackTransaction()
    {
        var context = CreateSeededTestContext();
        var bookingService = new BookingService(
            context.ScreeningRepository,
            context.CustomerRepository,
            context.TicketRepository,
            context.UnitOfWork);

        await bookingService.CreateBookingAsync(new CreateBookingRequest(
            ScreeningId: context.ClassicScreening.Id,
            SeatCodes: new[] { "C3" },
            CustomerFullName: "İlk Müşteri",
            CustomerEmail: "ilk@example.com",
            CustomerPhoneNumber: "05551112233",
            TicketType: TicketType.Standard));

        await Assert.ThrowsAsync<SeatAlreadyBookedException>(() =>
            bookingService.CreateBookingAsync(new CreateBookingRequest(
                ScreeningId: context.ClassicScreening.Id,
                SeatCodes: new[] { "C3" },
                CustomerFullName: "İkinci Müşteri",
                CustomerEmail: "ikinci@example.com",
                CustomerPhoneNumber: "05554445566",
                TicketType: TicketType.Student)));

        Assert.Equal(1, context.UnitOfWork.CommitCount);
        Assert.Equal(1, context.UnitOfWork.RollbackCount);
    }

    [Fact]
    public async Task BookingService_CancelTicket_ShouldCancelAndReleaseSeatForNewBooking()
    {
        var context = CreateSeededTestContext();
        var screeningService = new ScreeningService(context.ScreeningRepository);
        var bookingService = new BookingService(
            context.ScreeningRepository,
            context.CustomerRepository,
            context.TicketRepository,
            context.UnitOfWork);

        IReadOnlyList<TicketDto> initialBooking = await bookingService.CreateBookingAsync(new CreateBookingRequest(
            ScreeningId: context.ClassicScreening.Id,
            SeatCodes: new[] { "D5" },
            CustomerFullName: "Ali Yılmaz",
            CustomerEmail: "ali@example.com",
            CustomerPhoneNumber: "05550001122",
            TicketType: TicketType.Standard,
            MarkAsPaidImmediately: true));

        string pnr = initialBooking[0].PnrCode;
        Assert.Equal(TicketStatus.Paid, initialBooking[0].Status);

        TicketDto cancelled = await bookingService.CancelTicketAsync(pnr);
        Assert.Equal(TicketStatus.Cancelled, cancelled.Status);
        Assert.NotNull(cancelled.CancelledAt);

        ScreeningSeatMapDto mapAfterCancel = await screeningService.GetScreeningSeatMapAsync(context.ClassicScreening.Id);
        Assert.False(mapAfterCancel.Seats.Single(s => s.SeatCode == "D5").IsBooked);
        Assert.Equal(60, mapAfterCancel.AvailableSeats);

        // İptal sonrası aynı koltuk başka bir müşteri tarafından satın alınabilir
        IReadOnlyList<TicketDto> rebooked = await bookingService.CreateBookingAsync(new CreateBookingRequest(
            ScreeningId: context.ClassicScreening.Id,
            SeatCodes: new[] { "D5" },
            CustomerFullName: "Ayşe Kaya",
            CustomerEmail: "ayse@example.com",
            CustomerPhoneNumber: "05559998877",
            TicketType: TicketType.Student));

        Assert.Single(rebooked);
        Assert.Equal(97.50m, rebooked[0].FinalPrice);
    }

    private static TestContext CreateSeededTestContext()
    {
        var filmRepo = new InMemoryFilmRepository();
        var screeningRepo = new InMemoryScreeningRepository();
        var customerRepo = new InMemoryCustomerRepository();
        var ticketRepo = new InMemoryTicketRepository();
        var unitOfWork = new InMemoryUnitOfWork();

        Hall imaxHall = Hall.Create("Salon 1 - IMAX Laser", "IMAX Laser", 1.35m);
        AssignId(imaxHall, 1);
        AssignSeatIds(imaxHall, startId: 1);

        Hall classicHall = Hall.Create("Salon 5 - Klasik & Aile", "Klasik & Aile", 1.00m);
        AssignId(classicHall, 2);
        AssignSeatIds(classicHall, startId: 101);

        Film interstellar = Film.Create(
            title: "Interstellar",
            description: "İnsanlığın geleceği için yıldızlararası yolculuk.",
            genres: "Bilim Kurgu, Dram",
            director: "Christopher Nolan",
            cast: "Matthew McConaughey, Anne Hathaway",
            releaseYear: 2014,
            durationMinutes: 169,
            imdbRating: 8.7m,
            isFeatured: true);
        AssignId(interstellar, 1);

        Film insideOut2 = Film.Create(
            title: "Ters Yüz 2",
            subtitle: "Inside Out 2",
            description: "Riley'nin zihnindeki kontrol merkezine yeni duygular katılır.",
            genres: "Animasyon, Aile, Komedi",
            director: "Kelsey Mann",
            cast: "Amy Poehler, Maya Hawke",
            releaseYear: 2024,
            durationMinutes: 96,
            imdbRating: 7.6m,
            isFeatured: false);
        AssignId(insideOut2, 2);

        Screening imaxScreening = Screening.Create(
            interstellar,
            imaxHall,
            new DateTime(2026, 12, 22, 18, 0, 0),
            baseStandardPrice: 160m,
            baseVipPrice: 200m);
        AssignId(imaxScreening, 1);

        Screening classicScreening = Screening.Create(
            insideOut2,
            classicHall,
            new DateTime(2026, 12, 22, 12, 30, 0),
            baseStandardPrice: 130m,
            baseVipPrice: 200m);
        AssignId(classicScreening, 2);

        filmRepo.Seed(interstellar);
        filmRepo.Seed(insideOut2);
        screeningRepo.Seed(imaxScreening);
        screeningRepo.Seed(classicScreening);

        return new TestContext(
            filmRepo,
            screeningRepo,
            customerRepo,
            ticketRepo,
            unitOfWork,
            interstellar,
            insideOut2,
            imaxScreening,
            classicScreening);
    }

    private static void AssignSeatIds(Hall hall, int startId)
    {
        int currentId = startId;
        foreach (Seat seat in hall.Seats)
        {
            AssignId(seat, currentId++);
        }
    }

    private static void AssignId(BaseEntity entity, int id)
    {
        PropertyInfo idProperty = typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!;
        idProperty.SetValue(entity, id);
    }

    private sealed record TestContext(
        InMemoryFilmRepository FilmRepository,
        InMemoryScreeningRepository ScreeningRepository,
        InMemoryCustomerRepository CustomerRepository,
        InMemoryTicketRepository TicketRepository,
        InMemoryUnitOfWork UnitOfWork,
        Film Interstellar,
        Film InsideOut2,
        Screening ImaxScreening,
        Screening ClassicScreening);

    private sealed class InMemoryUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public int CommitCount { get; private set; }
        public int RollbackCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            CommitCount++;
            return Task.CompletedTask;
        }

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            RollbackCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryFilmRepository : IFilmRepository
    {
        private readonly List<Film> _items = new();
        private int _nextId = 100;

        public void Seed(Film film) => _items.Add(film);

        public Task<Film?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(f => f.Id == id));

        public Task<IReadOnlyList<Film>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Film>>(_items.ToList());

        public Task AddAsync(Film entity, CancellationToken cancellationToken = default)
        {
            if (entity.Id == 0) AssignId(entity, _nextId++);
            _items.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Film entity) { }

        public void Remove(Film entity) => _items.Remove(entity);

        public Task<IReadOnlyList<Film>> GetAllWithScreeningsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Film>>(_items.ToList());

        public Task<Film?> GetByIdWithScreeningsAsync(int filmId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(f => f.Id == filmId));

        public Task<IReadOnlyList<Film>> GetFeaturedAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Film>>(_items.Where(f => f.IsFeatured).ToList());
    }

    private sealed class InMemoryScreeningRepository : IScreeningRepository
    {
        private readonly List<Screening> _items = new();
        private int _nextId = 100;

        public void Seed(Screening screening) => _items.Add(screening);

        public Task<Screening?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(s => s.Id == id));

        public Task<IReadOnlyList<Screening>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Screening>>(_items.ToList());

        public Task AddAsync(Screening entity, CancellationToken cancellationToken = default)
        {
            if (entity.Id == 0) AssignId(entity, _nextId++);
            _items.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Screening entity) { }

        public void Remove(Screening entity) => _items.Remove(entity);

        public Task<Screening?> GetByIdWithDetailsAsync(int screeningId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(s => s.Id == screeningId));

        public Task<IReadOnlyList<Screening>> GetByFilmIdAsync(int filmId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Screening>>(_items.Where(s => s.FilmId == filmId).ToList());

        public Task<IReadOnlyList<Screening>> GetUpcomingActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Screening>>(_items.Where(s => s.IsActive).ToList());
    }

    private sealed class InMemoryCustomerRepository : ICustomerRepository
    {
        private readonly List<Customer> _items = new();
        private int _nextId = 1;

        public Task<Customer?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(c => c.Id == id));

        public Task<IReadOnlyList<Customer>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Customer>>(_items.ToList());

        public Task AddAsync(Customer entity, CancellationToken cancellationToken = default)
        {
            if (entity.Id == 0) AssignId(entity, _nextId++);
            _items.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Customer entity) { }

        public void Remove(Customer entity) => _items.Remove(entity);

        public Task<Customer?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(c =>
                c.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<Customer?> GetByEmailWithTicketsAsync(string email, CancellationToken cancellationToken = default) =>
            GetByEmailAsync(email, cancellationToken);
    }

    private sealed class InMemoryTicketRepository : ITicketRepository
    {
        private readonly List<Ticket> _items = new();
        private int _nextId = 1;

        public Task<Ticket?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(t => t.Id == id));

        public Task<IReadOnlyList<Ticket>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Ticket>>(_items.ToList());

        public Task AddAsync(Ticket entity, CancellationToken cancellationToken = default)
        {
            if (entity.Id == 0) AssignId(entity, _nextId++);
            _items.Add(entity);
            return Task.CompletedTask;
        }

        public void Update(Ticket entity) { }

        public void Remove(Ticket entity) => _items.Remove(entity);

        public Task<Ticket?> GetByPnrAsync(string pnrCode, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(t =>
                t.PnrCode.Equals(pnrCode.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<IReadOnlyList<Ticket>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Ticket>>(_items.Where(t => t.CustomerId == customerId).ToList());

        public Task<IReadOnlyList<Ticket>> GetByCustomerEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Ticket>>(_items
                .Where(t => t.Customer is not null
                    && t.Customer.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList());

        public Task<IReadOnlyList<Ticket>> GetByScreeningIdAsync(int screeningId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Ticket>>(_items.Where(t => t.ScreeningId == screeningId).ToList());

        public Task<bool> IsSeatBookedAsync(int screeningId, int seatId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Any(t =>
                t.ScreeningId == screeningId
                && t.SeatId == seatId
                && t.Status != TicketStatus.Cancelled));
    }
}
