using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Domain.Common;

public static class PricingRules
{
    public const decimal StudentDiscountRate = 0.25m;
    public const decimal StudentPriceMultiplier = 1m - StudentDiscountRate;

    public const int RowCount = 6;
    public const int SeatsPerRow = 10;
    public const int TotalSeatsPerHall = RowCount * SeatsPerRow;

    public static readonly IReadOnlyList<string> RowLabels = new[] { "A", "B", "C", "D", "E", "F" };
    public static readonly IReadOnlyList<string> StandardRowLabels = new[] { "A", "B", "C", "D" };
    public static readonly IReadOnlyList<string> VipRowLabels = new[] { "E", "F" };

    public static bool IsValidRowLabel(string? rowLabel)
    {
        if (string.IsNullOrWhiteSpace(rowLabel))
        {
            return false;
        }

        string normalized = rowLabel.Trim().ToUpperInvariant();
        return RowLabels.Contains(normalized);
    }

    public static bool IsValidSeatNumber(int seatNumber)
    {
        return seatNumber >= 1 && seatNumber <= SeatsPerRow;
    }

    public static SeatCategory GetSeatCategoryForRow(string? rowLabel)
    {
        if (string.IsNullOrWhiteSpace(rowLabel))
        {
            throw new DomainValidationException("Koltuk sıra harfi boş olamaz.");
        }

        string normalized = rowLabel.Trim().ToUpperInvariant();

        if (StandardRowLabels.Contains(normalized))
        {
            return SeatCategory.Standard;
        }

        if (VipRowLabels.Contains(normalized))
        {
            return SeatCategory.Vip;
        }

        throw new DomainValidationException(
            $"Geçersiz sıra harfi: '{rowLabel}'. Sıra harfi A ile F arasında olmalıdır.");
    }

    public static decimal CalculateGrossPrice(decimal baseSeatPrice, decimal hallPriceMultiplier)
    {
        if (baseSeatPrice <= 0m)
        {
            throw new DomainValidationException("Taban koltuk fiyatı 0'dan büyük olmalıdır.");
        }

        if (hallPriceMultiplier <= 0m)
        {
            throw new DomainValidationException("Salon fiyat çarpanı 0'dan büyük olmalıdır.");
        }

        return Math.Round(baseSeatPrice * hallPriceMultiplier, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal CalculateFinalPrice(
        decimal baseSeatPrice,
        decimal hallPriceMultiplier,
        TicketType ticketType)
    {
        decimal grossPrice = CalculateGrossPrice(baseSeatPrice, hallPriceMultiplier);
        decimal discountRate = ticketType == TicketType.Student ? StudentDiscountRate : 0m;
        decimal discountAmount = Math.Round(grossPrice * discountRate, 2, MidpointRounding.AwayFromZero);
        return grossPrice - discountAmount;
    }

    public static decimal CalculateDiscountAmount(
        decimal baseSeatPrice,
        decimal hallPriceMultiplier,
        TicketType ticketType)
    {
        decimal grossPrice = CalculateGrossPrice(baseSeatPrice, hallPriceMultiplier);
        decimal finalPrice = CalculateFinalPrice(baseSeatPrice, hallPriceMultiplier, ticketType);
        return grossPrice - finalPrice;
    }
}
