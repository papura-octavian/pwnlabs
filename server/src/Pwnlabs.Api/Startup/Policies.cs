using Microsoft.AspNetCore.Authorization;
using Pwnlabs.Application.Auth;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Api.Startup;

/// <summary>
/// Who may call what. A plain [Authorize] means "signed in, with a password of their own": an account
/// that still has its generated password can only change it (<see cref="AnyPassword"/>).
/// </summary>
public static class Policies
{
    public const string Teacher = "teacher";
    public const string Student = "student";
    public const string AnyPassword = "any-password";

    public static IServiceCollection AddPolicies(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(OwnPassword().Build())
            .AddPolicy(Teacher, OwnPassword().RequireRole(nameof(UserRole.Teacher)).Build())
            .AddPolicy(Student, OwnPassword().RequireRole(nameof(UserRole.Student)).Build())
            .AddPolicy(AnyPassword, policy => policy.RequireAuthenticatedUser());

        return services;
    }

    private static AuthorizationPolicyBuilder OwnPassword() => new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(context => !context.User.HasClaim(c => c.Type == TokenClaims.MustChangePassword));
}
