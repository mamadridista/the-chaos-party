using ChaosParty.Application.Rooms;
using ChaosParty.Infrastructure.Persistence;
using ChaosParty.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ChaosParty.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<ChaosPartyDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IRoomRepository, RoomRepository>();

        return services;
    }
}