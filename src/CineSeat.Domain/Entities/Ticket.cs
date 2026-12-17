using System.Security.Cryptography;
using CineSeat.Domain.Common;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Domain.Entities;

public class Ticket : BaseEntity
{
    private const string PnrPrefix = "CS-";
    private const string PnrAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int PnrRandomLength = 6;

    public string PnrCode { get; private set; } = string.Empty;

    public int ScreeningId { get; private set; }

    public Screening? Screening { get; private set; }

    public int SeatId { get; private set; }

    public Seat? Seat { get; private set; }

    public int CustomerId { get; private set; }

    public Customer? Customer { get; private set; }

    public TicketType TicketType { get; private set; }

    public TicketStatus Status { get; private set; }

    public decimal UnitBasePrice { get; private set; }

    public decimal DiscountAmount { get; private set; }

    public decimal FinalPrice { get; private set; }

    public DateTime PurchasedAt { get; private set; }

    public DateTime? PaidAt { get; private set; }

    public DateTime? CancelledAt { get; private set; }

    protected Ticket()
    {
    }

    private Ticket(
        Screening screening,
        Seat seat,
        Customer customer,
        TicketType ticketType,
        decimal unitBasePrice,
        decimal discountAmount,
        decimal finalPrice,
        string? pnrCode)
    {
        if (screening is null)
        {
            throw new DomainValidationException("Bilet bir seansa bağlı olmalıdır.");
        }

        if (seat is null)
        {
            throw new DomainValidationException("Bilet bir koltuğa bağlı olmalıdır.");
        }

        if (customer is null)
        {
            throw new DomainValidationException("Bilet bir müşteriye bağlı olmalıdır.");
        }

        if (unitBasePrice <= 0m)
        {
            throw new DomainValidationException("Bilet birim fiyatı 0'dan büyük olmalıdır.");
        }

        if (discountAmount < 0m)
        {
            throw new DomainValidationException("İndirim tutarı negatif olamaz.");
        }

        if (finalPrice <= 0m)
        {
            throw new DomainValidationException("Ödenecek bilet tutarı 0'dan büyük olmalıdır.");
        }

        decimal expectedFinalPrice = Math.Round(unitBasePrice - discountAmount, 2, MidpointRounding.AwayFromZero);
        if (Math.Round(finalPrice, 2, MidpointRounding.AwayFromZero) != expectedFinalPrice)
        {
            throw new DomainValidationException(
                "Bilet tutarı tutarsız: Son tutar, birim fiyattan indirim düşülerek elde edilen değere eşit olmalıdır.");
        }

        string resolvedPnr = string.IsNullOrWhiteSpace(pnrCode) ? GeneratePnrCode() : pnrCode.Trim().ToUpperInvariant();
        if (!IsValidPnrFormat(resolvedPnr))
        {
            throw new DomainValidationException(
                $"Geçersiz PNR formatı: '{resolvedPnr}'. PNR kodu 'CS-XXXXXX' biçiminde olmalıdır.");
        }

        PnrCode = resolvedPnr;
        Screening = screening;
        ScreeningId = screening.Id;
        Seat = seat;
        SeatId = seat.Id;
        Customer = customer;
        CustomerId = customer.Id;
        TicketType = ticketType;
        Status = TicketStatus.Reserved;
        UnitBasePrice = Math.Round(unitBasePrice, 2, MidpointRounding.AwayFromZero);
        DiscountAmount = Math.Round(discountAmount, 2, MidpointRounding.AwayFromZero);
        FinalPrice = expectedFinalPrice;
        PurchasedAt = DateTime.UtcNow;
    }

    public static Ticket Create(
        Screening screening,
        Seat seat,
        Customer customer,
        TicketType ticketType,
        decimal unitBasePrice,
        decimal discountAmount,
        decimal finalPrice,
        string? pnrCode = null)
    {
        return new Ticket(
            screening,
            seat,
            customer,
            ticketType,
            unitBasePrice,
            discountAmount,
            finalPrice,
            pnrCode);
    }

    public static string GeneratePnrCode()
    {
        Span<char> chars = stackalloc char[PnrRandomLength];
        for (int i = 0; i < PnrRandomLength; i++)
        {
            int index = RandomNumberGenerator.GetInt32(PnrAlphabet.Length);
            chars[i] = PnrAlphabet[index];
        }

        return $"{PnrPrefix}{new string(chars)}";
    }

    public void MarkAsPaid()
    {
        if (Status == TicketStatus.Cancelled)
        {
            throw new InvalidBookingException("İptal edilmiş bir bilet ödenmiş olarak işaretlenemez.");
        }

        if (Status == TicketStatus.Paid)
        {
            throw new InvalidBookingException("Bu bilet zaten ödenmiş durumdadır.");
        }

        Status = TicketStatus.Paid;
        PaidAt = DateTime.UtcNow;
        MarkUpdated();
    }

    public void Cancel()
    {
        if (Status == TicketStatus.Cancelled)
        {
            throw new InvalidBookingException("Bu bilet zaten iptal edilmiştir.");
        }

        Status = TicketStatus.Cancelled;
        CancelledAt = DateTime.UtcNow;
        MarkUpdated();
    }

    private static bool IsValidPnrFormat(string pnrCode)
    {
        if (pnrCode.Length != PnrPrefix.Length + PnrRandomLength
            || !pnrCode.StartsWith(PnrPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = PnrPrefix.Length; i < pnrCode.Length; i++)
        {
            char ch = pnrCode[i];
            if (!((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')))
            {
                return false;
            }
        }

        return true;
    }
}
