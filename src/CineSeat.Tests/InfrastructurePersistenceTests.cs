using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Application.Services;
using CineSeat.Domain.Common;
using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;
using CineSeat.Infrastructure;
using CineSeat.Infrastructure.Persistence;
using CineSeat.Infrastructure.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CineSeat.Tests;

public class InfrastructurePersistenceTests
{
    [Fact]
    public async Task EnsureCreatedAndSeeder_ShouldCreateHallsWith60SeatsFilmsAndScreenings_Idempotently()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        DbContextOptions<CineSeatDbContext> options = CreateOptions(connection);

        await using (var setupContext = new CineSeatDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            await DatabaseSeeder.SeedAsync(setupContext);
            // İkinci kez çağrıldığında veri çoğaltmamalı (idempotent)
            await DatabaseSeeder.SeedAsync(setupContext);
        }

        await using var verifyContext = new CineSeatDbContext(options);

        List<Hall> halls = await verifyContext.Halls.Include(h => h.Seats).ToListAsync();
        Assert.Equal(5, halls.Count);
        Assert.All(halls, hall =>
        {
            Assert.Equal(PricingRules.TotalSeatsPerHall, hall.Seats.Count);
            Assert.Equal(40, hall.Seats.Count(s => s.Category == SeatCategory.Standard));
            Assert.Equal(20, hall.Seats.Count(s => s.Category == SeatCategory.Vip));
        });

        int filmCount = await verifyContext.Films.CountAsync();
        int screeningCount = await verifyContext.Screenings.CountAsync();

        Assert.Equal(14, filmCount);
        Assert.True(screeningCount >= 40);

        var filmService = new FilmService(new FilmRepository(verifyContext));
        IReadOnlyList<FilmSummaryDto> allFilms = await filmService.GetAllFilmsAsync();
        Assert.Equal(14, allFilms.Count);
        Assert.Contains(allFilms, f => f.Title == "Interstellar");
        Assert.Contains(allFilms, f => f.Title == "Ters Yüz 2");
    }

    [Fact]
    public async Task BookingService_WithRealSqlite_ShouldPersistStudentBookingWith25PercentDiscountAndQueryByPnr()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        DbContextOptions<CineSeatDbContext> options = CreateOptions(connection);
        int insideOutScreeningId;

        await using (var setupContext = new CineSeatDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            await DatabaseSeeder.SeedAsync(setupContext);

            insideOutScreeningId = await setupContext.Screenings
                .Include(s => s.Film)
                .Where(s => s.Film!.Title == "Ters Yüz 2")
                .OrderBy(s => s.StartTime)
                .Select(s => s.Id)
                .FirstAsync();
        }

        string firstPnr;

        // 1. Yeni DbContext ile gerçek SQLite transaction üzerinden öğrenci indirimli bilet oluştur
        await using (var bookingContext = new CineSeatDbContext(options))
        {
            BookingService bookingService = CreateBookingService(bookingContext);

            IReadOnlyList<TicketDto> tickets = await bookingService.CreateBookingAsync(new CreateBookingRequest(
                ScreeningId: insideOutScreeningId,
                SeatCodes: new[] { "A5", "E6" },
                CustomerFullName: "Sıla Akgül",
                CustomerEmail: "sila.ogrenci@firat.edu.tr",
                CustomerPhoneNumber: "05551234567",
                TicketType: TicketType.Student));

            Assert.Equal(2, tickets.Count);

            // Salon 5 (x1.00): Standart 130 -> %25 öğrenci indirimi = 97.50
            TicketDto standardTicket = tickets.Single(t => t.SeatCode == "A5");
            Assert.Equal(130.00m, standardTicket.UnitBasePrice);
            Assert.Equal(32.50m, standardTicket.DiscountAmount);
            Assert.Equal(97.50m, standardTicket.FinalPrice);
            Assert.Equal(TicketStatus.Reserved, standardTicket.Status);

            // Salon 5 (x1.00): VIP 200 -> %25 öğrenci indirimi = 150.00
            TicketDto vipTicket = tickets.Single(t => t.SeatCode == "E6");
            Assert.Equal(200.00m, vipTicket.UnitBasePrice);
            Assert.Equal(50.00m, vipTicket.DiscountAmount);
            Assert.Equal(150.00m, vipTicket.FinalPrice);

            firstPnr = standardTicket.PnrCode;
            await bookingService.MarkTicketAsPaidAsync(firstPnr);
        }

        // 2. Tamamen yeni bir DbContext ile veritabanından okuyup kalıcılığı doğrula
        await using (var readContext = new CineSeatDbContext(options))
        {
            BookingService readBookingService = CreateBookingService(readContext);
            var screeningService = new ScreeningService(new ScreeningRepository(readContext));

            TicketDto byPnr = await readBookingService.GetTicketByPnrAsync(firstPnr);
            Assert.Equal(firstPnr, byPnr.PnrCode);
            Assert.Equal(TicketStatus.Paid, byPnr.Status);
            Assert.Equal(97.50m, byPnr.FinalPrice);
            Assert.Equal("Ters Yüz 2", byPnr.FilmTitle);
            Assert.Equal("A5", byPnr.SeatCode);

            IReadOnlyList<TicketDto> byEmail = await readBookingService
                .GetTicketsByCustomerEmailAsync("sila.ogrenci@firat.edu.tr");
            Assert.Equal(2, byEmail.Count);
            Assert.Equal(247.50m, byEmail.Sum(t => t.FinalPrice));

            ScreeningSeatMapDto seatMap = await screeningService.GetScreeningSeatMapAsync(insideOutScreeningId);
            Assert.Equal(60, seatMap.TotalSeats);
            Assert.Equal(2, seatMap.BookedSeats);
            Assert.Equal(58, seatMap.AvailableSeats);
            Assert.True(seatMap.Seats.Single(s => s.SeatCode == "A5").IsBooked);
            Assert.True(seatMap.Seats.Single(s => s.SeatCode == "E6").IsBooked);
        }
    }

    [Fact]
    public async Task DoubleBooking_ShouldBeBlockedByServiceAndBySqliteFilteredUniqueIndex_AndAllowedAfterCancel()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        DbContextOptions<CineSeatDbContext> options = CreateOptions(connection);
        int screeningId;

        await using (var setupContext = new CineSeatDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            await DatabaseSeeder.SeedAsync(setupContext);
            screeningId = await setupContext.Screenings.Select(s => s.Id).FirstAsync();
        }

        string bookedPnr;

        // 1. İlk bilet satışı başarılı
        await using (var ctx1 = new CineSeatDbContext(options))
        {
            BookingService service = CreateBookingService(ctx1);
            IReadOnlyList<TicketDto> result = await service.CreateBookingAsync(new CreateBookingRequest(
                ScreeningId: screeningId,
                SeatCodes: new[] { "B4" },
                CustomerFullName: "Birinci Müşteri",
                CustomerEmail: "birinci@example.com",
                CustomerPhoneNumber: "05551112233",
                TicketType: TicketType.Standard));

            bookedPnr = result[0].PnrCode;
        }

        // 2. Servis seviyesinde aynı koltuğa ikinci satış engellenir
        await using (var ctx2 = new CineSeatDbContext(options))
        {
            BookingService service = CreateBookingService(ctx2);
            await Assert.ThrowsAsync<SeatAlreadyBookedException>(() =>
                service.CreateBookingAsync(new CreateBookingRequest(
                    ScreeningId: screeningId,
                    SeatCodes: new[] { "B4" },
                    CustomerFullName: "İkinci Müşteri",
                    CustomerEmail: "ikinci@example.com",
                    CustomerPhoneNumber: "05554445566",
                    TicketType: TicketType.Student)));
        }

        // 3. Domain kontrolü atlanıp doğrudan DB'ye aynı (ScreeningId, SeatId) eklenmeye çalışıldığında
        // SQLite filtrelenmiş unique index'i DbUpdateException ile engellemelidir
        await using (var ctx3 = new CineSeatDbContext(options))
        {
            Screening screening = await ctx3.Screenings
                .Include(s => s.Hall)
                    .ThenInclude(h => h!.Seats)
                .FirstAsync(s => s.Id == screeningId);

            Seat seatB4 = screening.Hall!.GetSeat("B", 4);
            Customer directCustomer = Customer.Create(
                "Doğrudan Test",
                "direct@example.com",
                "05557778899");
            await ctx3.Customers.AddAsync(directCustomer);
            await ctx3.SaveChangesAsync();

            Ticket duplicateTicket = Ticket.Create(
                screening,
                seatB4,
                directCustomer,
                TicketType.Standard,
                unitBasePrice: 200m,
                discountAmount: 0m,
                finalPrice: 200m);

            await ctx3.Tickets.AddAsync(duplicateTicket);
            await Assert.ThrowsAsync<DbUpdateException>(() => ctx3.SaveChangesAsync());
        }

        // 4. İlk bilet iptal edildiğinde filtrelenmiş unique index (Status <> 3) nedeniyle
        // aynı koltuk yeni bir müşteri için yeniden satılabilir
        await using (var ctx4 = new CineSeatDbContext(options))
        {
            BookingService service = CreateBookingService(ctx4);
            TicketDto cancelled = await service.CancelTicketAsync(bookedPnr);
            Assert.Equal(TicketStatus.Cancelled, cancelled.Status);

            IReadOnlyList<TicketDto> rebooked = await service.CreateBookingAsync(new CreateBookingRequest(
                ScreeningId: screeningId,
                SeatCodes: new[] { "B4" },
                CustomerFullName: "Yeni Müşteri",
                CustomerEmail: "yeni@example.com",
                CustomerPhoneNumber: "05559990011",
                TicketType: TicketType.Student));

            Assert.Single(rebooked);
            Assert.Equal("B4", rebooked[0].SeatCode);
            Assert.Equal(TicketStatus.Reserved, rebooked[0].Status);
        }
    }

    [Fact]
    public async Task DependencyInjection_AddCineSeatInfrastructure_ShouldResolveAllServicesWithSqliteFile()
    {
        string tempDbPath = Path.Combine(Path.GetTempPath(), $"cineseat_test_{Guid.NewGuid():N}.db");
        string connectionString = $"Data Source={tempDbPath}";

        try
        {
            var services = new ServiceCollection();
            services.AddCineSeatInfrastructure(connectionString);

            await using ServiceProvider provider = services.BuildServiceProvider();
            using IServiceScope scope = provider.CreateScope();

            CineSeatDbContext dbContext = scope.ServiceProvider.GetRequiredService<CineSeatDbContext>();
            await dbContext.Database.EnsureCreatedAsync();
            await DatabaseSeeder.SeedAsync(dbContext);

            IFilmService filmService = scope.ServiceProvider.GetRequiredService<IFilmService>();
            IScreeningService screeningService = scope.ServiceProvider.GetRequiredService<IScreeningService>();
            IBookingService bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();

            IReadOnlyList<FilmSummaryDto> featured = await filmService.GetFeaturedFilmsAsync();
            Assert.NotEmpty(featured);

            IReadOnlyList<ScreeningSummaryDto> screenings = await screeningService.GetActiveScreeningsAsync();
            Assert.NotEmpty(screenings);

            IReadOnlyList<TicketDto> booking = await bookingService.CreateBookingAsync(new CreateBookingRequest(
                ScreeningId: screenings[0].ScreeningId,
                SeatCodes: new[] { "A1" },
                CustomerFullName: "DI Test Müşterisi",
                CustomerEmail: "di.test@example.com",
                CustomerPhoneNumber: "05552223344",
                TicketType: TicketType.Student));

            Assert.Single(booking);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(tempDbPath))
            {
                File.Delete(tempDbPath);
            }
        }
    }

    private static DbContextOptions<CineSeatDbContext> CreateOptions(SqliteConnection connection)
    {
        return new DbContextOptionsBuilder<CineSeatDbContext>()
            .UseSqlite(connection)
            .Options;
    }

    private static BookingService CreateBookingService(CineSeatDbContext context)
    {
        return new BookingService(
            new ScreeningRepository(context),
            new CustomerRepository(context),
            new TicketRepository(context),
            new UnitOfWork(context));
    }
}
