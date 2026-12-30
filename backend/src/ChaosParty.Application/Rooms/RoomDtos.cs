using ChaosParty.Domain.Enums;

namespace ChaosParty.Application.Rooms;

public sealed record RoomPlayerDto(
    Guid PlayerId,
    string DisplayName,
    bool IsHost,
    PlayerStatus Status,
    DateTimeOffset JoinedAt);

public sealed record RoomDto(
    Guid Id,
    string Code,
    RoomStatus Status,
    Guid HostPlayerId,
    DateTimeOffset CreatedAt,
    IReadOnlyCollection<RoomPlayerDto> Players);