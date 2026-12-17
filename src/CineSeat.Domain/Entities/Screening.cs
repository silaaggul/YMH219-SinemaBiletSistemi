using CineSeat.Domain.Common;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Domain.Entities;

public class Screening : BaseEntity
{
    private readonly List<Ticket> _tickets = new();

    public int FilmId { get; private set; }

    public Film? Film { get; private set; }

    public int HallId { get; private set; }

    public Hall? Hall { get; private set; }

    public DateTime StartTime { get; private set; }

    public decimal BaseStandardPrice { get; private set; }

    public decimal BaseVipPrice { get; private set; }

    public decimal HallPriceMultiplier { get; private set; }

    public bool IsActive { get; private set; }

    public IReadOnlyCollection<Ticket> Tickets => _tickets.AsReadOnly();

    protected Screening()
    {
    }

    private Screening(
        Film film,
        Hall hall,
        DateTime startTime,
        decimal baseStandardPrice,
        decimal baseVipPrice)
    {
        if (film is null)
        {
            throw new DomainValidationException("Seans için geçerli bir film seçilmelidir.");
        }

        if (hall is null)
        {
            throw new DomainValidationException("Seans için geçerli bir salon seçilmelidir.");
        }

        if (startTime == default)
        {
            throw new DomainValidationException("Seans başlangıç saati geçerli olmalıdır.");
        }

        if (baseStandardPrice <= 0m)
        {
            throw new DomainValidationException("Standart koltuk taban fiyatı 0'dan büyük olmalıdır.");
        }

        if (baseVipPrice < baseStandardPrice)
        {
            throw new DomainValidationException("VIP koltuk taban fiyatı standart fiyattan düşük olamaz.");
        }

        Film = film;
        FilmId = film.Id;
        Hall = hall;
        HallId = hall.Id;
        StartTime = startTime;
        BaseStandardPrice = Math.Round(baseStandardPrice, 2, MidpointRounding.AwayFromZero);
        BaseVipPrice = Math.Round(baseVipPrice, 2, MidpointRounding.AwayFromZero);
        HallPriceMultiplier = hall.PriceMultiplier;
        IsActive = true;

        film.AddScreening(this);
        hall.AddScreening(this);
    }

    public static Screening Create(
        Film film,
        Hall hall,
        DateTime startTime,
        decimal baseStandardPrice,
        decimal baseVipPrice)
    {
        return new Screening(film, hall, startTime, baseStandardPrice, baseVipPrice);
    }

    public decimal GetBasePrice(SeatCategory category)
    {
        return category == SeatCategory.Vip ? BaseVipPrice : BaseStandardPrice;
    }

    public decimal CalculatePrice(SeatCategory category, TicketType ticketType)
    {
        decimal basePrice = GetBasePrice(category);
        return PricingRules.CalculateFinalPrice(basePrice, HallPriceMultiplier, ticketType);
    }

    public decimal CalculateSeatPrice(Seat seat, TicketType ticketType)
    {
        ValidateSeatBelongsToHall(seat);
        return CalculatePrice(seat.Category, ticketType);
    }

    public bool IsSeatBooked(Seat seat)
    {
        if (seat is null)
        {
            return false;
        }

        return _tickets.Any(t =>
            t.Status != TicketStatus.Cancelled && IsSameSeat(t, seat));
    }

    public Ticket BookSeat(Customer customer, Seat seat)
    {
        if (customer is null)
        {
            throw new InvalidBookingException("Bilet oluşturmak için müşteri bilgisi zorunludur.");
        }

        TicketType ticketType = customer.IsStudent ? TicketType.Student : TicketType.Standard;
        return BookSeat(customer, seat, ticketType);
    }

    public Ticket BookSeat(Customer customer, Seat seat, TicketType ticketType)
    {
        if (!IsActive)
        {
            throw new InvalidBookingException("Pasif durumdaki bir seans için bilet satın alınamaz.");
        }

        if (customer is null)
        {
            throw new InvalidBookingException("Bilet oluşturmak için müşteri bilgisi zorunludur.");
        }

        ValidateSeatBelongsToHall(seat);

        if (IsSeatBooked(seat))
        {
            throw new SeatAlreadyBookedException(Id, seat.SeatCode);
        }

        decimal baseSeatPrice = GetBasePrice(seat.Category);
        decimal grossPrice = PricingRules.CalculateGrossPrice(baseSeatPrice, HallPriceMultiplier);
        decimal discountAmount = PricingRules.CalculateDiscountAmount(baseSeatPrice, HallPriceMultiplier, ticketType);
        decimal finalPrice = PricingRules.CalculateFinalPrice(baseSeatPrice, HallPriceMultiplier, ticketType);

        Ticket ticket = Ticket.Create(
            this,
            seat,
            customer,
            ticketType,
            grossPrice,
            discountAmount,
            finalPrice);

        _tickets.Add(ticket);
        customer.AddTicket(ticket);

        return ticket;
    }

    public void Deactivate()
    {
        IsActive = false;
        MarkUpdated();
    }

    private void ValidateSeatBelongsToHall(Seat seat)
    {
        if (seat is null)
        {
            throw new InvalidBookingException("Koltuk seçimi boş olamaz.");
        }

        if (Hall is not null)
        {
            if (!Hall.ContainsSeat(seat))
            {
                throw new InvalidBookingException(
                    $"'{seat.SeatCode}' koltuğu bu seansın yapıldığı salona ('{Hall.Name}') ait değildir.");
            }
        }
        else if (HallId > 0 && seat.HallId > 0 && seat.HallId != HallId)
        {
            throw new InvalidBookingException(
                $"'{seat.SeatCode}' koltuğu bu seansın yapıldığı salona ait değildir.");
        }
    }

    private static bool IsSameSeat(Ticket existingTicket, Seat seat)
    {
        if (existingTicket.SeatId > 0 && seat.Id > 0)
        {
            return existingTicket.SeatId == seat.Id;
        }

        if (existingTicket.Seat is not null)
        {
            return ReferenceEquals(existingTicket.Seat, seat)
                || (existingTicket.Seat.RowLabel == seat.RowLabel
                    && existingTicket.Seat.SeatNumber == seat.SeatNumber);
        }

        return false;
    }
}
