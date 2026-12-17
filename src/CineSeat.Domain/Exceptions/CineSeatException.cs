namespace CineSeat.Domain.Exceptions;

public abstract class CineSeatException : Exception
{
    protected CineSeatException(string message)
        : base(message)
    {
    }

    protected CineSeatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
