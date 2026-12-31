using System.Security.Cryptography;
using ChaosParty.Application.Realtime;
using ChaosParty.Domain.Entities;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ChaosParty.Application.Rooms;

public sealed class RoomService
{
    private const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int MaxCreateCodeRetries = 5;
    private readonly IRoomRepository _roomRepository;
    private readonly IGameNotifier _notifier;
    private readonly ILogger<RoomService> _logger;

    public RoomService(
        IRoomRepository roomRepository,
        IGameNotifier notifier,
        ILogger<RoomService>? logger = null)
    {
        _roomRepository = roomRepository;
        _notifier = notifier;
        _logger = logger ?? NullLogger<RoomService>.Instance;
    }

    public async Task<RoomDto> CreateRoomAsync(Guid hostPlayerId, string hostDisplayName, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; attempt <= MaxCreateCodeRetries; attempt++)
        {
            var code = await GenerateUniqueCodeAsync(cancellationToken);
            var room = Room.Create(code, hostPlayerId, hostDisplayName, DateTimeOffset.UtcNow);
            try
            {
                await _roomRepository.AddAsync(room, cancellationToken);
                await _roomRepository.SaveChangesAsync(cancellationToken);
                return MapToDto(room);
            }
            catch (Exception ex) when (attempt < MaxCreateCodeRetries && IsUniqueRoomCodeViolation(ex))
            {
                _logger.LogWarning(ex,
                    "Unique room code collision on attempt {Attempt} for code {RoomCode}; regenerating.",
                    attempt, code);
                _roomRepository.ClearTracking();
            }
        }

        throw new DomainException("Failed to generate a unique room code.");
    }

    public async Task<RoomDto?> GetRoomForPlayerAsync(Guid roomId, Guid playerId, CancellationToken cancellationToken = default)
    {
        var room = await _roomRepository.GetByIdAsync(roomId, cancellationToken);
        return room is null || !room.Players.Any(p => p.Id == playerId) ? null : MapToDto(room);
    }

    public async Task<RoomDto?> GetActiveWaitingRoomForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var room = await _roomRepository.GetActiveWaitingRoomForPlayerAsync(playerId, cancellationToken);
        return room is null ? null : MapToDto(room);
    }

    public async Task<bool> IsPlayerMemberOfRoomCodeAsync(string roomCode, Guid playerId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(roomCode))
            return false;

        var room = await _roomRepository.GetByCodeAsync(roomCode.Trim().ToUpperInvariant(), cancellationToken);
        return room is not null && room.Players.Any(p => p.Id == playerId);
    }

    public async Task<RoomDto> JoinRoomAsync(string code, Guid playerId, string displayName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Room code cannot be empty.");

        var normalizedCode = code.Trim().ToUpperInvariant();

        var (dto, changed) = await _roomRepository.ExecuteInTransactionAsync(async ct =>
        {
            var room = await _roomRepository.GetByCodeForUpdateAsync(normalizedCode, ct)
                ?? throw new DomainException("Room not found.");

            if (room.Status == RoomStatus.Waiting && room.Players.Any(p => p.Id == playerId))
                return (MapToDto(room), Changed: false);

            room.Join(playerId, displayName, DateTimeOffset.UtcNow);
            await _roomRepository.SaveChangesAsync(ct);

            return (MapToDto(room), Changed: true);
        }, cancellationToken);

        if (changed)
            await NotifyRoomUpdatedSafeAsync(dto, cancellationToken);

        return dto;
    }

    public async Task<RoomDto> LeaveRoomAsync(Guid roomId, Guid playerId, CancellationToken cancellationToken = default)
    {
        var dto = await _roomRepository.ExecuteInTransactionAsync(async ct =>
        {
            var room = await _roomRepository.GetByIdForUpdateAsync(roomId, ct)
                ?? throw new DomainException("Room not found.");

            room.Leave(playerId);
            await _roomRepository.SaveChangesAsync(ct);
            return MapToDto(room);
        }, cancellationToken);

        await NotifyRoomUpdatedSafeAsync(dto, cancellationToken);
        return dto;
    }

    public async Task<RoomDto> SetReadyAsync(Guid roomId, Guid playerId, bool isReady, CancellationToken cancellationToken = default)
    {
        var dto = await _roomRepository.ExecuteInTransactionAsync(async ct =>
        {
            var room = await _roomRepository.GetByIdForUpdateAsync(roomId, ct)
                ?? throw new DomainException("Room not found.");

            room.SetReady(playerId, isReady);
            await _roomRepository.SaveChangesAsync(ct);
            return MapToDto(room);
        }, cancellationToken);

        await NotifyRoomUpdatedSafeAsync(dto, cancellationToken);
        return dto;
    }

    public async Task<RoomDto> StartRoomAsync(Guid roomId, Guid requestingPlayerId, CancellationToken cancellationToken = default)
    {
        var dto = await _roomRepository.ExecuteInTransactionAsync(async ct =>
        {
            var room = await _roomRepository.GetByIdForUpdateAsync(roomId, ct)
                ?? throw new DomainException("Room not found.");

            room.Start(requestingPlayerId);
            await _roomRepository.SaveChangesAsync(ct);
            return MapToDto(room);
        }, cancellationToken);

        await NotifyRoomUpdatedSafeAsync(dto, cancellationToken);
        return dto;
    }

    public async Task<RoomDto?> RevertStartAsync(Guid roomId, CancellationToken cancellationToken = default)
    {
        _roomRepository.ClearTracking();

        var (dto, reverted) = await _roomRepository.ExecuteInTransactionAsync<(RoomDto? Dto, bool Reverted)>(async ct =>
        {
            var room = await _roomRepository.GetByIdForUpdateAsync(roomId, ct);
            if (room is null)
                return (null, false);

            if (room.Status != RoomStatus.Starting)
                return (MapToDto(room), false);

            room.RevertToWaiting();
            await _roomRepository.SaveChangesAsync(ct);
            return (MapToDto(room), true);
        }, cancellationToken);

        if (reverted && dto is not null)
            await NotifyRoomUpdatedSafeAsync(dto, cancellationToken);

        return dto;
    }

    public async Task<RoomDto> ReturnToLobbyAsync(Guid roomId, Guid requestingPlayerId, CancellationToken cancellationToken = default)
    {
        var (dto, changed) = await _roomRepository.ExecuteInTransactionAsync(async ct =>
        {
            var room = await _roomRepository.GetByIdForUpdateAsync(roomId, ct)
                ?? throw new DomainException("Room not found.");

            var wasWaiting = room.Status == RoomStatus.Waiting;
            room.ReturnToLobby(requestingPlayerId);
            await _roomRepository.SaveChangesAsync(ct);

            return (MapToDto(room), Changed: !wasWaiting);
        }, cancellationToken);

        if (changed)
            await NotifyRoomUpdatedSafeAsync(dto, cancellationToken);

        return dto;
    }

    private async Task NotifyRoomUpdatedSafeAsync(RoomDto dto, CancellationToken cancellationToken)
    {
        try
        {
            await _notifier.NotifyRoomUpdatedAsync(dto, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "SignalR RoomUpdated notification failed for RoomId={RoomId}, Code={RoomCode}, Status={Status}.",
                dto.Id, dto.Code, dto.Status);
        }
    }

    private static bool IsUniqueRoomCodeViolation(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            var sqlState = current.GetType().GetProperty("SqlState")?.GetValue(current) as string;
            if (string.Equals(sqlState, "23505", StringComparison.Ordinal))
            {
                var constraint = current.GetType().GetProperty("ConstraintName")?.GetValue(current) as string;
                if (string.IsNullOrWhiteSpace(constraint) ||
                    constraint.Contains("Code", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (current.Message.Contains("IX_rooms_Code", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private async Task<string> GenerateUniqueCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var code = RandomNumberGenerator.GetString(CodeChars, 6);
            if (!await _roomRepository.CodeExistsAsync(code, cancellationToken))
                return code;
        }
        throw new DomainException("Failed to generate a unique room code.");
    }

    private static RoomDto MapToDto(Room room)
    {
        var players = room.Players
            .Select(p => new RoomPlayerDto(p.Id, p.DisplayName, p.IsHost, p.Status, p.JoinedAt))
            .ToList();
        return new RoomDto(room.Id, room.Code, room.Status, room.HostPlayerId, room.CreatedAt, players);
    }
}