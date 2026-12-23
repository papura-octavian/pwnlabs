using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Themes;

public interface IThemeService
{
    /// <summary>Null while the user has not picked one.</summary>
    Task<ThemeDto?> GetAsync(Guid userId);
    Task SaveAsync(Guid userId, ThemeDto theme);
}

public class ThemeService(IUserRepository users) : IThemeService
{
    public async Task<ThemeDto?> GetAsync(Guid userId) => (await FindAsync(userId)).Theme is { } theme
        ? new ThemeDto { Background = theme.Background, Accent = theme.Accent, Text = theme.Text, Glow = theme.Glow }
        : null;

    public async Task SaveAsync(Guid userId, ThemeDto theme)
    {
        var user = await FindAsync(userId);
        user.Theme = new UserTheme { Background = theme.Background, Accent = theme.Accent, Text = theme.Text, Glow = theme.Glow };
        await users.SaveChangesAsync();
    }

    private async Task<User> FindAsync(Guid userId) =>
        await users.GetByIdAsync(userId) ?? throw new NotFoundException("Account not found.");
}
