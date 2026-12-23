using Pwnlabs.Infrastructure;
using Pwnlabs.Application;
using Pwnlabs.Api.ExceptionHandling;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Pwnlabs.Infrastructure.Security;
using Pwnlabs.Api.BackgroundJobs;
using Pwnlabs.Api.Startup;
using Pwnlabs.Application.Labs;
using Pwnlabs.Api.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddHealthChecks();

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.ResolveRoomCatalogPath(builder.Environment.ContentRootPath);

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
    });

builder.Services.AddAuthorization();

builder.Services.AddApplication();

builder.Services.AddAttemptLimits(builder.Configuration);

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddHostedService<LabExpirationWorker>();

var app = builder.Build();

await app.SyncRoomCatalogAsync();

// Behind a proxy on this machine (such as the Angular dev server) the address of the visitor is in
// X-Forwarded-For. The header is believed only when it comes from the machine itself.
app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor });

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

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
app.MapHealthChecks("/health");

app.Run();
