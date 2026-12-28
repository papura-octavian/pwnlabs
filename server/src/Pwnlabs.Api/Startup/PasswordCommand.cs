using System.Data.Common;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Common.Exceptions;

namespace Pwnlabs.Api.Startup;

/// <summary>
/// "Pwnlabs.Api password [email]" writes a new password for a teacher who forgot theirs, and ends without starting the
/// server. Only somebody on the server itself, who also has its secrets, can run it: pwnlabs password.
/// </summary>
public static class PasswordCommand
{
    public static bool IsAsked(string[] args) => args is ["password", ..];

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var made = await scope.ServiceProvider.GetRequiredService<ITeacherAccountService>().NewPasswordAsync(args.ElementAtOrDefault(1));
            Console.WriteLine($"""

                A new password for {made.Name}:

                    email     {made.Email}
                    password  {made.Password}

                After the login pwnlabs asks for another one. The old password no longer works.
                """);
            return 0;
        }
        catch (Exception ex) when (ex is NotFoundException or ConflictException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        catch (DbException ex)
        {
            Console.Error.WriteLine($"The accounts could not be read ({ex.Message.Split('\n')[0].Trim()}). Start pwnlabs once, then try again: pwnlabs start");
            return 1;
        }
    }
}
