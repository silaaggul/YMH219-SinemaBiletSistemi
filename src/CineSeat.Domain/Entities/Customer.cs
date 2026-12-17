using System.Net.Mail;
using CineSeat.Domain.Common;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Domain.Entities;

public class Customer : BaseEntity
{
    private readonly List<Ticket> _tickets = new();

    public string FullName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string PhoneNumber { get; private set; } = string.Empty;

    public bool IsStudent { get; private set; }

    public IReadOnlyCollection<Ticket> Tickets => _tickets.AsReadOnly();

    protected Customer()
    {
    }

    private Customer(string fullName, string email, string phoneNumber, bool isStudent)
    {
        ApplyContactInfo(fullName, email, phoneNumber, isStudent);
    }

    public static Customer Create(
        string fullName,
        string email,
        string phoneNumber,
        bool isStudent = false)
    {
        return new Customer(fullName, email, phoneNumber, isStudent);
    }

    public void UpdateContactInfo(string fullName, string email, string phoneNumber, bool isStudent)
    {
        ApplyContactInfo(fullName, email, phoneNumber, isStudent);
        MarkUpdated();
    }

    internal void AddTicket(Ticket ticket)
    {
        if (!_tickets.Contains(ticket))
        {
            _tickets.Add(ticket);
        }
    }

    private void ApplyContactInfo(string fullName, string email, string phoneNumber, bool isStudent)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length < 2)
        {
            throw new DomainValidationException("Müşteri ad soyad bilgisi en az 2 karakter olmalıdır.");
        }

        if (string.IsNullOrWhiteSpace(email) || !IsValidEmail(email.Trim()))
        {
            throw new DomainValidationException("Geçerli bir e-posta adresi girilmelidir.");
        }

        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            throw new DomainValidationException("Telefon numarası boş olamaz.");
        }

        int digitCount = phoneNumber.Count(char.IsDigit);
        if (digitCount < 10 || digitCount > 15)
        {
            throw new DomainValidationException("Telefon numarası 10 ile 15 rakam arasında olmalıdır.");
        }

        FullName = fullName.Trim();
        Email = email.Trim().ToLowerInvariant();
        PhoneNumber = phoneNumber.Trim();
        IsStudent = isStudent;
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var address = new MailAddress(email);
            int atIndex = address.Address.IndexOf('@');
            return address.Address.Equals(email, StringComparison.OrdinalIgnoreCase)
                && atIndex > 0
                && address.Address.IndexOf('.', atIndex) > atIndex + 1;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
