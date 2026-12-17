using CineSeat.Domain.Common;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Domain.Entities;

public class Seat : BaseEntity
{
    public int HallId { get; private set; }

    public Hall? Hall { get; private set; }

    public string RowLabel { get; private set; } = string.Empty;

    public int SeatNumber { get; private set; }

    public SeatCategory Category { get; private set; }

    public string SeatCode => $"{RowLabel}{SeatNumber}";

    protected Seat()
    {
    }

    private Seat(Hall? hall, int hallId, string rowLabel, int seatNumber)
    {
        if (!PricingRules.IsValidRowLabel(rowLabel))
        {
            throw new DomainValidationException(
                $"Geçersiz koltuk sırası: '{rowLabel}'. Sıra harfi A ile F arasında olmalıdır.");
        }

        if (!PricingRules.IsValidSeatNumber(seatNumber))
        {
            throw new DomainValidationException(
                $"Geçersiz koltuk numarası: {seatNumber}. Koltuk numarası 1 ile {PricingRules.SeatsPerRow} arasında olmalıdır.");
        }

        string normalizedRow = rowLabel.Trim().ToUpperInvariant();

        Hall = hall;
        HallId = hall?.Id ?? hallId;
        RowLabel = normalizedRow;
        SeatNumber = seatNumber;
        Category = PricingRules.GetSeatCategoryForRow(normalizedRow);
    }

    public static Seat Create(Hall hall, string rowLabel, int seatNumber)
    {
        if (hall is null)
        {
            throw new DomainValidationException("Koltuk bir salona bağlı olmalıdır.");
        }

        return new Seat(hall, hall.Id, rowLabel, seatNumber);
    }

    public static Seat Create(int hallId, string rowLabel, int seatNumber)
    {
        if (hallId <= 0)
        {
            throw new DomainValidationException("Geçerli bir salon kimliği (HallId) belirtilmelidir.");
        }

        return new Seat(null, hallId, rowLabel, seatNumber);
    }
}
