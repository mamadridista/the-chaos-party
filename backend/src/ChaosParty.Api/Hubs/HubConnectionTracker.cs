namespace ChaosParty.Api.Hubs;

public sealed record RoomLeaveResult(
    Guid PlayerId,
    string RoomCode,
    bool ConnectionHasRemainingRooms,
    bool PlayerHasRemainingConnectionsInRoom);

public sealed record ConnectionDisconnectResult(
    Guid PlayerId,
    IReadOnlyList<string> RoomsWithNoRemainingPlayerConnections);

public sealed class HubConnectionTracker
{
    private readonly object _lock = new();
    private readonly Dictionary<string, (Guid PlayerId, HashSet<string> Rooms)> _connections = new(StringComparer.Ordinal);
    private readonly Dictionary<(Guid PlayerId, string RoomCode), HashSet<string>> _playerRoomConnections = new();

    public void Register(string connectionId, Guid playerId, string roomCode)
    {
        var normalized = NormalizeCode(roomCode);
        lock (_lock)
        {
            if (_connections.TryGetValue(connectionId, out var existing))
            {
                if (existing.PlayerId != playerId)
                {
                    RemoveConnectionLocked(connectionId);
                    existing = (playerId, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                    _connections[connectionId] = existing;
                }
                existing.Rooms.Add(normalized);
            }
            else
            {
                _connections[connectionId] = (playerId, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { normalized });
            }

            var key = (playerId, normalized);
            if (!_playerRoomConnections.TryGetValue(key, out var connSet))
            {
                connSet = new HashSet<string>(StringComparer.Ordinal);
                _playerRoomConnections[key] = connSet;
            }
            connSet.Add(connectionId);
        }
    }

    public RoomLeaveResult? UnregisterFromRoom(string connectionId, string roomCode)
    {
        var normalized = NormalizeCode(roomCode);
        lock (_lock)
        {
            if (!_connections.TryGetValue(connectionId, out var entry) || !entry.Rooms.Remove(normalized))
                return null;

            var key = (entry.PlayerId, normalized);
            var playerStillInRoom = false;
            if (_playerRoomConnections.TryGetValue(key, out var connSet))
            {
                connSet.Remove(connectionId);
                if (connSet.Count == 0) _playerRoomConnections.Remove(key);
                else playerStillInRoom = true;
            }

            var connectionHasRemainingRooms = entry.Rooms.Count > 0;
            if (!connectionHasRemainingRooms)
                _connections.Remove(connectionId);

            return new RoomLeaveResult(entry.PlayerId, normalized, connectionHasRemainingRooms, playerStillInRoom);
        }
    }

    public ConnectionDisconnectResult? UnregisterConnection(string connectionId)
    {
        lock (_lock)
        {
            return RemoveConnectionLocked(connectionId);
        }
    }

    private ConnectionDisconnectResult? RemoveConnectionLocked(string connectionId)
    {
        if (!_connections.Remove(connectionId, out var entry))
            return null;

        var orphanedRooms = new List<string>();
        foreach (var roomCode in entry.Rooms)
        {
            var key = (entry.PlayerId, roomCode);
            if (_playerRoomConnections.TryGetValue(key, out var connSet))
            {
                connSet.Remove(connectionId);
                if (connSet.Count == 0)
                {
                    _playerRoomConnections.Remove(key);
                    orphanedRooms.Add(roomCode);
                }
            }
        }
        return new ConnectionDisconnectResult(entry.PlayerId, orphanedRooms);
    }

    private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();
}