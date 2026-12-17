using System.Text.RegularExpressions;
using CineSeat.Domain.Common;
using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;
using Xunit;

namespace CineSeat.Tests;

public class DomainRulesTests
{
    private static Film CreateSampleFilm()
    {
        return Film.Create(
            title: "Interstellar",
            description: "İnsanlığın geleceği için yıldızlararası yolculuk.",
            genres: "Bilim Kurgu, Dram",
            director: "Christopher Nolan",
            cast: "Matthew McConaughey, Anne Hathaway",
            releaseYear: 2014,
            durationMinutes: 169,
            imdbRating: 8.7m,
            isFeatured: true);
    }

    private static Customer CreateSampleCustomer(bool isStudent = false)
    {
        return Customer.Create(
            fullName: "Sıla Akgül",
            email: "sila@example.com",
            phoneNumber: "05551234567",
            isStudent: isStudent);
    }

    [Fact]
    public void HallCreate_ShouldGenerate60Seats_WithRowsAToDStandard_AndRowsEToFVip()
    {
        Hall hall = Hall.Create("Salon 5 - Klasik & Aile", "Klasik & Aile", 1.00m);

        Assert.Equal(PricingRules.TotalSeatsPerHall, hall.Seats.Count);
        Assert.Equal(60, hall.TotalCapacity);

        var standardSeats = hall.Seats.Where(s => s.Category == SeatCategory.Standard).ToList();
        var vipSeats = hall.Seats.Where(s => s.Category == SeatCategory.Vip).ToList();

        Assert.Equal(40, standardSeats.Count);
        Assert.Equal(20, vipSeats.Count);

        Assert.All(standardSeats, s => Assert.Contains(s.RowLabel, PricingRules.StandardRowLabels));
        Assert.All(vipSeats, s => Assert.Contains(s.RowLabel, PricingRules.VipRowLabels));

        Assert.Equal(60, hall.Seats.Select(s => s.SeatCode).Distinct().Count());
    }

    [Theory]
    [InlineData("G", 1)]
    [InlineData("Z", 5)]
    [InlineData("A", 0)]
    [InlineData("F", 11)]
    public void SeatCreate_WithInvalidRowOrNumber_ShouldThrowDomainValidationException(
        string rowLabel,
        int seatNumber)
    {
        Hall hall = Hall.Create("Salon 1 - IMAX Laser", "IMAX Laser", 1.35m);

        Assert.Throws<DomainValidationException>(() => Seat.Create(hall, rowLabel, seatNumber));
    }

    [Fact]
    public void PricingRules_StudentDiscount_ShouldApply25PercentWithHallMultiplierUsingDecimal()
    {
        Assert.Equal(0.25m, PricingRules.StudentDiscountRate);

        Film film = CreateSampleFilm();
        Hall classicHall = Hall.Create("Salon 5 - Klasik & Aile", "Klasik & Aile", 1.00m);
        Hall imaxHall = Hall.Create("Salon 1 - IMAX Laser", "IMAX Laser", 1.35m);

        Screening classicScreening = Screening.Create(
            film,
            classicHall,
            new DateTime(2026, 12, 20, 12, 30, 0),
            baseStandardPrice: 130m,
            baseVipPrice: 200m);

        Screening imaxScreening = Screening.Create(
            film,
            imaxHall,
            new DateTime(2026, 12, 20, 18, 0, 0),
            baseStandardPrice: 160m,
            baseVipPrice: 200m);

        Seat classicStandardSeat = classicHall.GetSeat("A", 5);
        Seat classicVipSeat = classicHall.GetSeat("E", 6);
        Seat imaxStandardSeat = imaxHall.GetSeat("B", 3);
        Seat imaxVipSeat = imaxHall.GetSeat("F", 8);

        // Klasik salon (x1.00): Standart 130 -> Öğrenci 97.50 | VIP 200 -> Öğrenci 150.00
        Assert.Equal(130.00m, classicScreening.CalculateSeatPrice(classicStandardSeat, TicketType.Standard));
        Assert.Equal(97.50m, classicScreening.CalculateSeatPrice(classicStandardSeat, TicketType.Student));
        Assert.Equal(200.00m, classicScreening.CalculateSeatPrice(classicVipSeat, TicketType.Standard));
        Assert.Equal(150.00m, classicScreening.CalculateSeatPrice(classicVipSeat, TicketType.Student));

        // IMAX salon (x1.35): Standart 160*1.35=216 -> Öğrenci 162.00 | VIP 200*1.35=270 -> Öğrenci 202.50
        Assert.Equal(216.00m, imaxScreening.CalculateSeatPrice(imaxStandardSeat, TicketType.Standard));
        Assert.Equal(162.00m, imaxScreening.CalculateSeatPrice(imaxStandardSeat, TicketType.Student));
        Assert.Equal(270.00m, imaxScreening.CalculateSeatPrice(imaxVipSeat, TicketType.Standard));
        Assert.Equal(202.50m, imaxScreening.CalculateSeatPrice(imaxVipSeat, TicketType.Student));
    }

    [Fact]
    public void BookSeat_WithSeatFromDifferentHall_ShouldThrowInvalidBookingException()
    {
        Film film = CreateSampleFilm();
        Hall hall1 = Hall.Create("Salon 1 - IMAX Laser", "IMAX Laser", 1.35m);
        Hall hall2 = Hall.Create("Salon 2 - Dolby Atmos", "Dolby Atmos", 1.20m);
        Customer customer = CreateSampleCustomer();

        Screening screeningInHall1 = Screening.Create(
            film,
            hall1,
            new DateTime(2026, 12, 20, 14, 30, 0),
            baseStandardPrice: 160m,
            baseVipPrice: 220m);

        Seat seatFromHall2 = hall2.GetSeat("A", 1);

        Assert.Throws<InvalidBookingException>(() =>
            screeningInHall1.BookSeat(customer, seatFromHall2, TicketType.Standard));
    }

    [Fact]
    public void BookSeat_SameSeatTwiceInSameScreening_ShouldThrowSeatAlreadyBookedException()
    {
        Film film = CreateSampleFilm();
        Hall hall = Hall.Create("Salon 5 - Klasik & Aile", "Klasik & Aile", 1.00m);
        Customer customer1 = CreateSampleCustomer(isStudent: false);
        Customer customer2 = Customer.Create("Ali Yılmaz", "ali@example.com", "05559876543", isStudent: true);

        Screening screening = Screening.Create(
            film,
            hall,
            new DateTime(2026, 12, 20, 15, 0, 0),
            baseStandardPrice: 130m,
            baseVipPrice: 200m);

        Seat targetSeat = hall.GetSeat("C", 4);

        Ticket firstTicket = screening.BookSeat(customer1, targetSeat, TicketType.Standard);

        Assert.Equal(TicketStatus.Reserved, firstTicket.Status);
        Assert.True(screening.IsSeatBooked(targetSeat));

        Assert.Throws<SeatAlreadyBookedException>(() =>
            screening.BookSeat(customer2, targetSeat, TicketType.Student));

        // Bilet iptal edildiğinde koltuk tekrar satın alınabilir olmalıdır
        firstTicket.Cancel();
        Assert.False(screening.IsSeatBooked(targetSeat));

        Ticket rebookedTicket = screening.BookSeat(customer2, targetSeat, TicketType.Student);
        Assert.Equal(97.50m, rebookedTicket.FinalPrice);
        Assert.Equal(32.50m, rebookedTicket.DiscountAmount);
    }

    [Fact]
    public void Ticket_PnrFormatAndStatusTransitions_ShouldFollowDomainRules()
    {
        Film film = CreateSampleFilm();
        Hall hall = Hall.Create("Salon 3 - Gold Class VIP", "Gold Class VIP", 1.25m);
        Customer studentCustomer = CreateSampleCustomer(isStudent: true);

        Screening screening = Screening.Create(
            film,
            hall,
            new DateTime(2026, 12, 20, 21, 15, 0),
            baseStandardPrice: 160m,
            baseVipPrice: 240m);

        Seat vipSeat = hall.GetSeat("F", 5);
        Ticket ticket = screening.BookSeat(studentCustomer, vipSeat);

        Assert.Matches(new Regex("^CS-[A-Z0-9]{6}$"), ticket.PnrCode);
        Assert.Equal(TicketType.Student, ticket.TicketType);
        Assert.Equal(TicketStatus.Reserved, ticket.Status);
        Assert.Equal(300.00m, ticket.UnitBasePrice);
        Assert.Equal(75.00m, ticket.DiscountAmount);
        Assert.Equal(225.00m, ticket.FinalPrice);

        ticket.MarkAsPaid();
        Assert.Equal(TicketStatus.Paid, ticket.Status);
        Assert.NotNull(ticket.PaidAt);

        Assert.Throws<InvalidBookingException>(() => ticket.MarkAsPaid());

        ticket.Cancel();
        Assert.Equal(TicketStatus.Cancelled, ticket.Status);
        Assert.NotNull(ticket.CancelledAt);

        Assert.Throws<InvalidBookingException>(() => ticket.MarkAsPaid());
        Assert.Throws<InvalidBookingException>(() => ticket.Cancel());
    }

    [Fact]
    public void FilmAndCustomer_InvalidInputs_ShouldThrowDomainValidationException()
    {
        Assert.Throws<DomainValidationException>(() =>
            Film.Create(
                title: "Test Film",
                description: "Açıklama",
                genres: "Dram",
                director: "Yönetmen",
                cast: "Oyuncu",
                releaseYear: 2024,
                durationMinutes: 120,
                imdbRating: 10.5m));

        Assert.Throws<DomainValidationException>(() =>
            Customer.Create("Sıla Akgül", "gecersiz-eposta", "05551234567"));
    }
}
