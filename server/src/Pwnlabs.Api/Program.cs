using Pwnlabs.Infrastructure;
using Pwnlabs.Application;
using Pwnlabs.Api.ExceptionHandling;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Pwnlabs.Infrastructure.Security;
using Pwnlabs.Api.Ai;
using Pwnlabs.Api.BackgroundJobs;
using Pwnlabs.Api.Controllers;
using Pwnlabs.Api.Startup;
using Pwnlabs.Api.Live;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Labs;
using Pwnlabs.Api.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
// The answer is for a person who reads it, so nothing else is written there.
if (PasswordCommand.IsAsked(args)) builder.Logging.ClearProviders();

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddHealthChecks();

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.ResolveRoomPaths(builder.Environment.ContentRootPath);

var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()
    ?? throw new InvalidOperationException("Jwt section is not configured.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,

            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

            NameClaimType = "username",
            RoleClaimType = "role"
        };

        // A browser cannot set headers on a WebSocket, so SignalR and the screens send the token in the address.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Path.StartsWithSegments("/hubs") || context.Request.Path.StartsWithSegments(ScreensController.Path))
                {
                    context.Token = context.Request.Query["access_token"];
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddPolicies();

builder.Services.AddApplication();

builder.Services.AddSignalR();
builder.Services.AddSingleton<ISessionNotifier, SessionNotifier>();

builder.Services.AddAttemptLimits(builder.Configuration);

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddSingleton<AiDoor>();
builder.Services.AddSingleton<IAiDoor>(services => services.GetRequiredService<AiDoor>());
builder.Services.AddHostedService(services => services.GetRequiredService<AiDoor>());

builder.Services.AddHostedService<LabExpirationWorker>();
builder.Services.AddHostedService<RoomBuildWorker>();
builder.Services.AddHostedService<OwnerLink>();

builder.UseOwnCertificate();

var app = builder.Build();

if (PasswordCommand.IsAsked(args)) return await PasswordCommand.RunAsync(app.Services, args);

await app.UpdateDatabaseAsync();

// Behind a proxy on this machine (such as the Angular dev server) the address of the visitor is in
// X-Forwarded-For. The header is believed only when it comes from the machine itself.
app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor });

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    // Ignored for addresses with a certificate the browser had to be asked about. Labs open over plain HTTP, but
    // at an IP address (Labs:PublicHost), and the rule holds only for names.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseClientFiles();

app.UseWebSockets();

app.UseAuthentication();
app.UseAuthorization();

// A lab opens only for the addresses its owner uses pwnlabs from.
app.Use((context, next) =>
{
    if (Guid.TryParse(context.User.FindFirst("sub")?.Value, out var userId) && context.Connection.RemoteIpAddress is { } address)
    {
        context.RequestServices.GetRequiredService<LabAccessList>().Remember(userId, address);
    }

    return next(context);
});

app.UseRateLimiter(); // after authentication: the flag limit is per user

app.MapControllers();
app.MapHub<SessionHub>("/hubs/sessions");
app.MapHealthChecks("/health");
app.MapClient();

app.Run();
return 0;
