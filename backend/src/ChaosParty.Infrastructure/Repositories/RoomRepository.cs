using ChaosParty.Application.Rooms;
using ChaosParty.Domain.Entities;
using ChaosParty.Domain.Enums;
using ChaosParty.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChaosParty.Infrastructure.Repositories;

public sealed class RoomRepository : IRoomRepository
{
    private readonly ChaosPartyDbContext _dbContext;

    public RoomRepository(ChaosPartyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Room?> GetByIdAsync(Guid roomId, CancellationToken cancellationToken = default) =>
        _dbContext.Rooms.Include(r => r.Players).FirstOrDefaultAsync(r => r.Id == roomId, cancellationToken);

    public async Task<Room?> GetByIdForUpdateAsync(Guid roomId, CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM rooms WHERE \"Id\" = {roomId} FOR UPDATE",
            cancellationToken);

        return await _dbContext.Rooms
            .Include(r => r.Players)
            .FirstOrDefaultAsync(r => r.Id == roomId, cancellationToken);
    }

    public Task<Room?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        _dbContext.Rooms.Include(r => r.Players).FirstOrDefaultAsync(r => r.Code == code, cancellationToken);

    public async Task<Room?> GetByCodeForUpdateAsync(string code, CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM rooms WHERE \"Code\" = {code} FOR UPDATE",
            cancellationToken);

        return await _dbContext.Rooms
            .Include(r => r.Players)
            .FirstOrDefaultAsync(r => r.Code == code, cancellationToken);
    }

    public Task<Room?> GetActiveWaitingRoomForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) =>
        _dbContext.Rooms
            .Include(r => r.Players)
            .Where(r => r.Status == RoomStatus.Waiting && r.Players.Any(p => p.Id == playerId))
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default) =>
        _dbContext.Rooms.AnyAsync(r => r.Code == code, cancellationToken);

    public async Task AddAsync(Room room, CancellationToken cancellationToken = default) =>
        await _dbContext.Rooms.AddAsync(room, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _dbContext.SaveChangesAsync(cancellationToken);

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is not null)
            return await operation(cancellationToken);

        await using var tx = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await operation(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public Task<int> CloseOrphanedActiveRoomsAsync(CancellationToken cancellationToken = default) =>
        _dbContext.Rooms
            .Where(r => r.Status == RoomStatus.Starting || r.Status == RoomStatus.InProgress)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(r => r.Status, RoomStatus.Cancelled),
                cancellationToken);

    public void ClearTracking() => _dbContext.ChangeTracker.Clear();
}