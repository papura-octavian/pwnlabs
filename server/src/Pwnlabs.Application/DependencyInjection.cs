using Microsoft.Extensions.DependencyInjection;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms;
using Pwnlabs.Application.Rooms.Catalog;

namespace Pwnlabs.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ILabService, LabService>();
        services.AddSingleton<LabStartGate>();
        services.AddSingleton<LabAccessList>();
        services.AddScoped<IRoomService, RoomService>();
        services.AddScoped<IRoomCatalogSync, RoomCatalogSync>();
        
        return services;
    }
}
