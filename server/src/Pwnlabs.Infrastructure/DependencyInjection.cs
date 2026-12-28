using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pwnlabs.Infrastructure.Persistence;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Infrastructure.Persistence.Repositories;
using Pwnlabs.Infrastructure.Security;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Rooms.Store;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Sessions;
using Pwnlabs.Infrastructure.Ai;
using Pwnlabs.Infrastructure.Labs;
using Pwnlabs.Infrastructure.Rooms;
using Pwnlabs.Infrastructure.Server;

namespace Pwnlabs.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is not configured. " +
                "Set it with: dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"<value>\" --project server/src/Pwnlabs.Api");

        // Windows tries "localhost" as ::1 first. Docker publishes the database only on 127.0.0.1, so every
        // new connection would lose two seconds there.
        var database = new NpgsqlConnectionStringBuilder(connectionString);
        if (database.Host == "localhost") database.Host = "127.0.0.1";

        services.AddDbContext<PwnlabsDbContext>(options =>
            options.UseNpgsql(database.ConnectionString));

        services.Configure<JwtOptions>(configuration.GetSection("Jwt"));
        services.Configure<FeatureOptions>(configuration.GetSection("Features"));
        services.Configure<SignInOptions>(configuration.GetSection("SignIn"));
        services.Configure<SessionOptions>(configuration.GetSection("Sessions"));
        services.Configure<LabOptions>(configuration.GetSection("Labs"));

        services.Configure<ServerOptions>(configuration.GetSection("Server"));
        services.AddScoped<IServerSettingsRepository, ServerSettingsRepository>();
        services.AddSingleton<IServerHardware, ServerHardwareReader>();
        services.AddSingleton<IAiModels, OllamaModels>();
        services.AddSingleton<IAiProvider, AiProvider>();
        services.AddSingleton<IServerAi, ServerAiReader>();
        services.AddSingleton<ISecretBox, SecretBox>();
        services.AddScoped<IAiRepository, AiRepository>();

        services.AddHealthChecks()
            .AddDbContextCheck<PwnlabsDbContext>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IInvitationRepository, InvitationRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<ILabRepository, LabRepository>();
        services.AddScoped<IRoomRepository, RoomRepository>();
        services.AddScoped<ISolveRepository, SolveRepository>();

        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IFlagGenerator, FlagGenerator>();
        services.AddSingleton<ILabOrchestrator, DockerLabOrchestrator>();
        services.AddSingleton<ILabGateway, TcpLabGateway>();

        services.Configure<DesktopOptions>(configuration.GetSection("Desktops"));
        services.AddScoped<IDesktopRepository, DesktopRepository>();
        services.AddSingleton<IDesktopOrchestrator, DockerDesktopOrchestrator>();

        services.Configure<TeacherRoomOptions>(configuration.GetSection("TeacherRooms"));
        services.Configure<RoomStoreOptions>(configuration.GetSection("RoomStore"));
        services.AddHttpClient();
        services.AddSingleton<IRoomPackageReader, ZipRoomPackageReader>();
        services.AddSingleton<IRoomBuilder, DockerRoomBuilder>();
        services.AddSingleton<IRoomProbe, HttpRoomProbe>();
        services.AddSingleton<IRoomJobQueue, RoomJobQueue>();
        services.AddSingleton<IRoomStore, RoomStore>();

        return services;
    }
}
