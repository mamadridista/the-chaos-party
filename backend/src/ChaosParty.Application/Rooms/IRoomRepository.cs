using ChaosParty.Domain.Entities;

namespace ChaosParty.Application.Rooms;

public interface IRoomRepository
{
    Task<Room?> GetByIdAsync(Guid roomId, CancellationToken cancellationToken = default);
    Task<Room?> GetByIdForUpdateAsync(Guid roomId, CancellationToken cancellationToken = default);
    Task<Room?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<Room?> GetByCodeForUpdateAsync(string code, CancellationToken cancellationToken = default);
    Task<Room?> GetActiveWaitingRoomForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default);
    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default);
    Task AddAsync(Room room, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default);
    Task<int> CloseOrphanedActiveRoomsAsync(CancellationToken cancellationToken = default);
    void ClearTracking();
}