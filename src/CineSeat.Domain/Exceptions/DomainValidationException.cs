namespace CineSeat.Domain.Exceptions;

public sealed class DomainValidationException : CineSeatException
{
    public DomainValidationException(string message)
        : base(message)
    {
    }
}
