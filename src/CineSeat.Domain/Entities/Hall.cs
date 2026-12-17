using CineSeat.Domain.Common;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Domain.Entities;

public class Hall : BaseEntity
{
    private readonly List<Seat> _seats = new();
    private readonly List<Screening> _screenings = new();

    public string Name { get; private set; } = string.Empty;

    public string Format { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public decimal PriceMultiplier { get; private set; }

    public int RowCount { get; private set; }

    public int SeatsPerRow { get; private set; }

    public int TotalCapacity => RowCount * SeatsPerRow;

    public IReadOnlyCollection<Seat> Seats => _seats.AsReadOnly();

    public IReadOnlyCollection<Screening> Screenings => _screenings.AsReadOnly();

    protected Hall()
    {
    }

    private Hall(string name, string format, decimal priceMultiplier, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Salon adı boş olamaz.");
        }

        if (string.IsNullOrWhiteSpace(format))
        {
            throw new DomainValidationException("Salon formatı boş olamaz.");
        }

        if (priceMultiplier <= 0m)
        {
            throw new DomainValidationException("Salon fiyat çarpanı 0'dan büyük olmalıdır.");
        }

        Name = name.Trim();
        Format = format.Trim();
        PriceMultiplier = Math.Round(priceMultiplier, 2, MidpointRounding.AwayFromZero);
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        RowCount = PricingRules.RowCount;
        SeatsPerRow = PricingRules.SeatsPerRow;

        GenerateStandardLayout();
    }

    public static Hall Create(
        string name,
        string format,
        decimal priceMultiplier = 1.00m,
        string? description = null)
    {
        return new Hall(name, format, priceMultiplier, description);
    }

    public Seat GetSeat(string rowLabel, int seatNumber)
    {
        if (string.IsNullOrWhiteSpace(rowLabel))
        {
            throw new DomainValidationException("Sıra harfi boş olamaz.");
        }

        string normalizedRow = rowLabel.Trim().ToUpperInvariant();
        Seat? seat = _seats.FirstOrDefault(s =>
            s.RowLabel == normalizedRow && s.SeatNumber == seatNumber);

        if (seat is null)
        {
            throw new EntityNotFoundException(nameof(Seat), $"{normalizedRow}{seatNumber}");
        }

        return seat;
    }

    public bool ContainsSeat(Seat seat)
    {
        if (seat is null)
        {
            return false;
        }

        if (seat.Hall is not null)
        {
            return ReferenceEquals(seat.Hall, this);
        }

        if (Id > 0 && seat.HallId > 0)
        {
            return seat.HallId == Id;
        }

        return _seats.Contains(seat);
    }

    internal void AddScreening(Screening screening)
    {
        if (!_screenings.Contains(screening))
        {
            _screenings.Add(screening);
        }
    }

    private void GenerateStandardLayout()
    {
        foreach (string rowLabel in PricingRules.RowLabels)
        {
            for (int seatNumber = 1; seatNumber <= PricingRules.SeatsPerRow; seatNumber++)
            {
                _seats.Add(Seat.Create(this, rowLabel, seatNumber));
            }
        }
    }
}
