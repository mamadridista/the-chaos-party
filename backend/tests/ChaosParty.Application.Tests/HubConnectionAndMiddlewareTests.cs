using ChaosParty.Api.Hubs;
using ChaosParty.Api.Security;
using Microsoft.AspNetCore.Http;

namespace ChaosParty.Application.Tests;

public class HubConnectionAndMiddlewareTests
{
    [Fact]
    public void HubConnectionTracker_TwoTabsSameRoom_ClosingFirstTabDoesNotOrphanRoom()
    {
        var tracker = new HubConnectionTracker();
        var playerId = Guid.NewGuid();

        tracker.Register("conn-1", playerId, "room01");
        tracker.Register("conn-2", playerId, "ROOM01");

        var firstDisconnect = tracker.UnregisterConnection("conn-1");
        Assert.NotNull(firstDisconnect);
        Assert.Equal(playerId, firstDisconnect!.PlayerId);
        Assert.Empty(firstDisconnect.RoomsWithNoRemainingPlayerConnections);

        var secondDisconnect = tracker.UnregisterConnection("conn-2");
        Assert.NotNull(secondDisconnect);
        Assert.Single(secondDisconnect!.RoomsWithNoRemainingPlayerConnections);
        Assert.Equal("ROOM01", secondDisconnect.RoomsWithNoRemainingPlayerConnections[0]);
    }

    [Fact]
    public void HubConnectionTracker_SingleConnectionTwoRooms_LeavingOneKeepsOtherAndPlayerGroup()
    {
        var tracker = new HubConnectionTracker();
        var playerId = Guid.NewGuid();

        tracker.Register("conn-1", playerId, "ROOMA1");
        tracker.Register("conn-1", playerId, "ROOMB2");

        var leaveA = tracker.UnregisterFromRoom("conn-1", "rooma1");
        Assert.NotNull(leaveA);
        Assert.True(leaveA!.ConnectionHasRemainingRooms);
        Assert.False(leaveA.PlayerHasRemainingConnectionsInRoom);

        var disconnect = tracker.UnregisterConnection("conn-1");
        Assert.NotNull(disconnect);
        Assert.Single(disconnect!.RoomsWithNoRemainingPlayerConnections);
        Assert.Equal("ROOMB2", disconnect.RoomsWithNoRemainingPlayerConnections[0]);
    }

    [Fact]
    public void HubConnectionTracker_LeaveRoomWhenSecondTabActive_ReportsRemainingConnectionInRoom()
    {
        var tracker = new HubConnectionTracker();
        var playerId = Guid.NewGuid();

        tracker.Register("conn-1", playerId, "ROOM99");
        tracker.Register("conn-2", playerId, "ROOM99");

        var leave = tracker.UnregisterFromRoom("conn-1", "ROOM99");
        Assert.NotNull(leave);
        Assert.False(leave!.ConnectionHasRemainingRooms);
        Assert.True(leave.PlayerHasRemainingConnectionsInRoom);
    }

    [Fact]
    public void HubConnectionTracker_UnknownConnectionOrRoom_ReturnsNullSafely()
    {
        var tracker = new HubConnectionTracker();

        Assert.Null(tracker.UnregisterConnection("missing"));
        Assert.Null(tracker.UnregisterFromRoom("missing", "ROOM01"));
    }

    [Fact]
    public void PlayerTokenMiddleware_ExtractToken_AllowsBearerAndCustomHeaderOnApiRoutes()
    {
        var ctx1 = new DefaultHttpContext();
        ctx1.Request.Path = "/api/rooms";
        ctx1.Request.Headers.Authorization = "Bearer abc.123";
        Assert.Equal("abc.123", PlayerTokenMiddleware.ExtractToken(ctx1.Request));

        var ctx2 = new DefaultHttpContext();
        ctx2.Request.Path = "/api/rooms";
        ctx2.Request.Headers["X-Player-Token"] = "xyz.456";
        Assert.Equal("xyz.456", PlayerTokenMiddleware.ExtractToken(ctx2.Request));
    }

    [Fact]
    public void PlayerTokenMiddleware_ExtractToken_RejectsQueryTokenOnApiRoutes_AllowsOnHubRoutes()
    {
        var apiCtx = new DefaultHttpContext();
        apiCtx.Request.Path = "/api/matches/active";
        apiCtx.Request.QueryString = new QueryString("?access_token=leaked.token");
        Assert.Null(PlayerTokenMiddleware.ExtractToken(apiCtx.Request));

        var hubCtx = new DefaultHttpContext();
        hubCtx.Request.Path = "/hubs/chaos-party";
        hubCtx.Request.QueryString = new QueryString("?access_token=hub.token");
        Assert.Equal("hub.token", PlayerTokenMiddleware.ExtractToken(hubCtx.Request));
    }
}