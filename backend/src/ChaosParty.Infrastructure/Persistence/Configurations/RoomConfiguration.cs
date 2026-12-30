using ChaosParty.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChaosParty.Infrastructure.Persistence.Configurations;

public sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("rooms");
        builder.HasKey(r => r.Id);

        builder.Property<uint>("xmin").IsRowVersion();

        builder.Property(r => r.Code)
            .IsRequired()
            .HasMaxLength(16);

        builder.HasIndex(r => r.Code)
            .IsUnique();

        builder.HasIndex(r => new { r.Status, r.CreatedAt });

        builder.Property(r => r.Status)
            .IsRequired();

        builder.Property(r => r.HostPlayerId)
            .IsRequired();

        builder.Property(r => r.CreatedAt)
            .IsRequired();

        builder.HasMany(r => r.Players)
            .WithOne()
            .HasForeignKey("RoomId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(r => r.Players)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}