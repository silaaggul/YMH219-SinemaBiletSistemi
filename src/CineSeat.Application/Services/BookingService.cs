using CineSeat.Application.DTOs;
using CineSeat.Application.Interfaces;
using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Application.Services;

public sealed class BookingService : IBookingService
{
    private readonly IScreeningRepository _screeningRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly ITicketRepository _ticketRepository;
    private readonly IUnitOfWork _unitOfWork;

    public BookingService(
        IScreeningRepository screeningRepository,
        ICustomerRepository customerRepository,
        ITicketRepository ticketRepository,
        IUnitOfWork unitOfWork)
    {
        _screeningRepository = screeningRepository ?? throw new ArgumentNullException(nameof(screeningRepository));
        _customerRepository = customerRepository ?? throw new ArgumentNullException(nameof(customerRepository));
        _ticketRepository = ticketRepository ?? throw new ArgumentNullException(nameof(ticketRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    public async Task<IReadOnlyList<TicketDto>> CreateBookingAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw new InvalidBookingException("Bilet oluşturma isteği boş olamaz.");
        }

        if (request.SeatCodes is null || request.SeatCodes.Count == 0)
        {
            throw new InvalidBookingException("En az bir koltuk seçilmelidir.");
        }

        var normalizedSeatCodes = request.SeatCodes
            .Select(code => (code ?? string.Empty).Trim().ToUpperInvariant())
            .ToList();

        if (normalizedSeatCodes.Any(string.IsNullOrWhiteSpace))
        {
            throw new DomainValidationException("Koltuk kodu boş olamaz.");
        }

        if (normalizedSeatCodes.Distinct(StringComparer.Ordinal).Count() != normalizedSeatCodes.Count)
        {
            throw new InvalidBookingException("Aynı koltuk tek bir bilet isteğinde birden fazla kez seçilemez.");
        }

        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            Screening? screening = await _screeningRepository.GetByIdWithDetailsAsync(
                request.ScreeningId,
                cancellationToken);

            if (screening is null)
            {
                throw new EntityNotFoundException(nameof(Screening), request.ScreeningId);
            }

            if (screening.Hall is null)
            {
                throw new InvalidBookingException("Seansa ait salon bilgisi bulunamadı.");
            }

            Customer customer = await FindOrCreateCustomerAsync(request, cancellationToken);

            var createdTickets = new List<Ticket>(normalizedSeatCodes.Count);

            foreach (string seatCode in normalizedSeatCodes)
            {
                (string rowLabel, int seatNumber) = ParseSeatCode(seatCode);
                Seat seat = screening.Hall.GetSeat(rowLabel, seatNumber);

                if (seat.Id > 0 && await _ticketRepository.IsSeatBookedAsync(screening.Id, seat.Id, cancellationToken))
                {
                    throw new SeatAlreadyBookedException(screening.Id, seat.SeatCode);
                }

                Ticket ticket = screening.BookSeat(customer, seat, request.TicketType);

                if (request.MarkAsPaidImmediately)
                {
                    ticket.MarkAsPaid();
                }

                await _ticketRepository.AddAsync(ticket, cancellationToken);
                createdTickets.Add(ticket);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return createdTickets.Select(MapToTicketDto).ToList();
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }

    public async Task<TicketDto> MarkTicketAsPaidAsync(
        string pnrCode,
        CancellationToken cancellationToken = default)
    {
        Ticket ticket = await GetRequiredTicketByPnrAsync(pnrCode, cancellationToken);

        ticket.MarkAsPaid();
        _ticketRepository.Update(ticket);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToTicketDto(ticket);
    }

    public async Task<TicketDto> CancelTicketAsync(
        string pnrCode,
        CancellationToken cancellationToken = default)
    {
        Ticket ticket = await GetRequiredTicketByPnrAsync(pnrCode, cancellationToken);

        ticket.Cancel();
        _ticketRepository.Update(ticket);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapToTicketDto(ticket);
    }

    public async Task<TicketDto> GetTicketByPnrAsync(
        string pnrCode,
        CancellationToken cancellationToken = default)
    {
        Ticket ticket = await GetRequiredTicketByPnrAsync(pnrCode, cancellationToken);
        return MapToTicketDto(ticket);
    }

    public async Task<IReadOnlyList<TicketDto>> GetTicketsByCustomerEmailAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainValidationException("Müşteri e-posta adresi boş olamaz.");
        }

        string normalizedEmail = email.Trim().ToLowerInvariant();
        IReadOnlyList<Ticket> tickets = await _ticketRepository.GetByCustomerEmailAsync(
            normalizedEmail,
            cancellationToken);

        return tickets
            .OrderByDescending(t => t.PurchasedAt)
            .Select(MapToTicketDto)
            .ToList();
    }

    private async Task<Customer> FindOrCreateCustomerAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerEmail))
        {
            throw new DomainValidationException("Geçerli bir e-posta adresi girilmelidir.");
        }

        string normalizedEmail = request.CustomerEmail.Trim().ToLowerInvariant();
        bool isStudent = request.TicketType == TicketType.Student;

        Customer? existingCustomer = await _customerRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (existingCustomer is not null)
        {
            existingCustomer.UpdateContactInfo(
                request.CustomerFullName,
                normalizedEmail,
                request.CustomerPhoneNumber,
                existingCustomer.IsStudent || isStudent);

            _customerRepository.Update(existingCustomer);
            return existingCustomer;
        }

        Customer newCustomer = Customer.Create(
            request.CustomerFullName,
            normalizedEmail,
            request.CustomerPhoneNumber,
            isStudent);

        await _customerRepository.AddAsync(newCustomer, cancellationToken);
        return newCustomer;
    }

    private async Task<Ticket> GetRequiredTicketByPnrAsync(string pnrCode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pnrCode))
        {
            throw new DomainValidationException("PNR kodu boş olamaz.");
        }

        string normalizedPnr = pnrCode.Trim().ToUpperInvariant();
        Ticket? ticket = await _ticketRepository.GetByPnrAsync(normalizedPnr, cancellationToken);
        if (ticket is null)
        {
            throw new EntityNotFoundException(nameof(Ticket), normalizedPnr);
        }

        return ticket;
    }

    private static (string RowLabel, int SeatNumber) ParseSeatCode(string seatCode)
    {
        if (seatCode.Length < 2 || !char.IsLetter(seatCode[0]) || !int.TryParse(seatCode[1..], out int seatNumber))
        {
            throw new DomainValidationException(
                $"Geçersiz koltuk kodu: '{seatCode}'. Örnek geçerli kodlar: A1, C5, F10.");
        }

        string rowLabel = seatCode[..1].ToUpperInvariant();
        return (rowLabel, seatNumber);
    }

    private static TicketDto MapToTicketDto(Ticket ticket)
    {
        return new TicketDto(
            TicketId: ticket.Id,
            PnrCode: ticket.PnrCode,
            ScreeningId: ticket.ScreeningId,
            FilmTitle: ticket.Screening?.Film?.Title ?? string.Empty,
            HallName: ticket.Screening?.Hall?.Name ?? string.Empty,
            StartTime: ticket.Screening?.StartTime ?? default,
            SeatCode: ticket.Seat?.SeatCode ?? string.Empty,
            SeatCategory: ticket.Seat?.Category ?? SeatCategory.Standard,
            CustomerName: ticket.Customer?.FullName ?? string.Empty,
            CustomerEmail: ticket.Customer?.Email ?? string.Empty,
            TicketType: ticket.TicketType,
            Status: ticket.Status,
            UnitBasePrice: ticket.UnitBasePrice,
            DiscountAmount: ticket.DiscountAmount,
            FinalPrice: ticket.FinalPrice,
            PurchasedAt: ticket.PurchasedAt,
            PaidAt: ticket.PaidAt,
            CancelledAt: ticket.CancelledAt);
    }
}
