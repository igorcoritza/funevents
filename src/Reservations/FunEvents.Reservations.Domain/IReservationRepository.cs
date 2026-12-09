namespace FunEvents.Reservations.Domain;

public interface IReservationRepository
{
    Task<Reservation?> GetAsync(Guid id, CancellationToken ct);
    void Add(Reservation reservation);
}

public interface IBuyerRepository
{
    Task<bool> ExistsAsync(string code, CancellationToken ct);
}
