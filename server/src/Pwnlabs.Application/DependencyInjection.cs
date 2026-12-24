using Microsoft.Extensions.DependencyInjection;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Groups;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Rooms.Store;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Themes;

namespace Pwnlabs.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IThemeService, ThemeService>();
        services.AddScoped<IGroupService, GroupService>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<ILabService, LabService>();
        services.AddSingleton<LabStartGate>();
        services.AddSingleton<DuelQueue>();
        services.AddSingleton<DesktopScreens>();
        services.AddScoped<IDesktopService, DesktopService>();
        services.AddSingleton<LabAccessList>();
        services.AddScoped<IRoomService, RoomService>();
        services.AddScoped<IRoomCatalogSync, RoomCatalogSync>();
        services.AddScoped<IRoomVerifier, RoomVerifier>();
        services.AddScoped<ITeacherRoomService, TeacherRoomService>();
        services.AddScoped<IStoreService, StoreService>();
        
        return services;
    }
}
