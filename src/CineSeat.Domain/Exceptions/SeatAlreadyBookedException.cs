namespace CineSeat.Domain.Exceptions;

public sealed class SeatAlreadyBookedException : CineSeatException
{
    public int ScreeningId { get; }

    public string SeatCode { get; }

    public SeatAlreadyBookedException(int screeningId, string seatCode)
        : base($"'{seatCode}' koltuğu bu seans için zaten satın alınmış veya rezerve edilmiştir.")
    {
        ScreeningId = screeningId;
        SeatCode = seatCode;
    }
}
