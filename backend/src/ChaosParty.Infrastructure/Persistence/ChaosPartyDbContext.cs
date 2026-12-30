using ChaosParty.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Reflection.Emit;

namespace ChaosParty.Infrastructure.Persistence;

public sealed class ChaosPartyDbContext : DbContext
{
    public ChaosPartyDbContext(DbContextOptions<ChaosPartyDbContext> options)
        : base(options)
    {
    }

    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomPlayer> RoomPlayers => Set<RoomPlayer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChaosPartyDbContext).Assembly);
    }
}