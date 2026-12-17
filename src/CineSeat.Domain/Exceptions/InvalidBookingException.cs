namespace CineSeat.Domain.Exceptions;

public sealed class InvalidBookingException : CineSeatException
{
    public InvalidBookingException(string message)
        : base(message)
    {
    }
}
