using System.ComponentModel.DataAnnotations;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Themes;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Tests.Themes;

public class ThemeServiceTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ThemeService _sut;
    private readonly User _ana = new() { Username = "ana", NormalizedUsername = "ana", PasswordHash = "x" };

    public ThemeServiceTests()
    {
        _users.GetByIdAsync(_ana.Id).Returns(_ana);
        _sut = new ThemeService(_users);
    }

    [Fact]
    public async Task GetAsync_NothingChosenYet_IsNull() => Assert.Null(await _sut.GetAsync(_ana.Id));

    [Fact]
    public async Task SaveAsync_IsReadBackTheSame()
    {
        var red = new ThemeDto { Background = "#0c0c0e", Accent = "#ff2e43", Text = "#ebe9ea", Glow = 70 };

        await _sut.SaveAsync(_ana.Id, red);

        await _users.Received(1).SaveChangesAsync();
        Assert.Equal(red, await _sut.GetAsync(_ana.Id));
    }

    [Fact]
    public async Task SaveAsync_AccountIsGone_IsNotFound() =>
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.SaveAsync(Guid.NewGuid(), new ThemeDto()));

    // The values end up in the CSS of the page, so nothing but plain colours may get in.
    [Theory]
    [InlineData("#0c0c0e", 70, true)]
    [InlineData("red", 70, false)]
    [InlineData("#fff", 70, false)]
    [InlineData("#0c0c0e;x", 70, false)]
    [InlineData("#0c0c0e\n", 70, false)]
    [InlineData("#0c0c0e", 101, false)]
    public void ThemeDto_TakesOnlyColoursAndAGlowUpTo100(string colour, int glow, bool valid)
    {
        var theme = new ThemeDto { Background = colour, Accent = "#ff2e43", Text = "#ebe9ea", Glow = glow };
        Assert.Equal(valid, Validator.TryValidateObject(theme, new ValidationContext(theme), null, true));
    }
}
