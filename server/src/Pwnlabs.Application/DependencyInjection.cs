using Microsoft.Extensions.DependencyInjection;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Groups;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms;
using Pwnlabs.Application.Rooms.Models;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Rooms.Store;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Themes;

namespace Pwnlabs.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITeacherAccountService, TeacherAccountService>();
        services.AddSingleton<OwnerSetup>();
        services.AddScoped<IThemeService, ThemeService>();
        services.AddScoped<IGroupService, GroupService>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<ISessionCheckService, SessionCheckService>();
        services.AddScoped<ILabService, LabService>();
        services.AddSingleton<LabStartGate>();
        services.AddSingleton<DuelQueue>();
        services.AddSingleton<DesktopScreens>();
        services.AddScoped<IDesktopService, DesktopService>();
        services.AddSingleton<LabAccessList>();
        services.AddScoped<IRoomService, RoomService>();
        services.AddSingleton<IAiRoutes, AiRoutes>();
        services.AddScoped<IAiAnswerService, AiAnswerService>();
        services.AddScoped<ITeacherAiService, TeacherAiService>();
        services.AddScoped<IRoomVerifier, RoomVerifier>();
        services.AddScoped<IRoomModels, RoomModels>();
        services.AddScoped<IRoomModelService, RoomModelService>();
        services.AddScoped<ITeacherRoomService, TeacherRoomService>();
        services.AddScoped<IStoreService, StoreService>();
        services.AddScoped<IServerCapacity, ServerCapacity>();
        services.AddScoped<IServerService, ServerService>();
        
        return services;
    }
}
