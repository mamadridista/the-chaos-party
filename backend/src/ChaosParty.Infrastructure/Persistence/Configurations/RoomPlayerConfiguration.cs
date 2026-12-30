using ChaosParty.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChaosParty.Infrastructure.Persistence.Configurations;

public sealed class RoomPlayerConfiguration : IEntityTypeConfiguration<RoomPlayer>
{
    public void Configure(EntityTypeBuilder<RoomPlayer> builder)
    {
        builder.ToTable("room_players");

        builder.Property<Guid>("RoomId").IsRequired();
        builder.HasKey("RoomId", nameof(RoomPlayer.Id));

        builder.HasIndex(p => p.Id);

        builder.Property(p => p.DisplayName)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(p => p.IsHost)
            .IsRequired();

        builder.Property(p => p.Status)
            .IsRequired();

        builder.Property(p => p.JoinedAt)
            .IsRequired();
    }
}