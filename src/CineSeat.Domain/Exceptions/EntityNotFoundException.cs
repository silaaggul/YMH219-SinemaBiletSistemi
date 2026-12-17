namespace CineSeat.Domain.Exceptions;

public sealed class EntityNotFoundException : CineSeatException
{
    public string EntityName { get; }

    public object Key { get; }

    public EntityNotFoundException(string entityName, object key)
        : base($"{entityName} kaydı bulunamadı (Anahtar: {key}).")
    {
        EntityName = entityName;
        Key = key;
    }
}
