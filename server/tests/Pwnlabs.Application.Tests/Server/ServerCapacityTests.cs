using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Tests.Server;

public class ServerCapacityTests
{
    private const int Gb = 1024;

    private readonly IServerSettingsRepository _settings = Substitute.For<IServerSettingsRepository>();
    private readonly ILabOrchestrator _orchestrator = Substitute.For<ILabOrchestrator>();
    private readonly IServerHardware _hardware = Substitute.For<IServerHardware>();
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly ILabRepository _labs = Substitute.For<ILabRepository>();
    private readonly IDesktopRepository _desktops = Substitute.For<IDesktopRepository>();
    private readonly DesktopOptions _desktopOptions = new() { Max = 100, UsualMemoryMb = 1300 };
    private readonly ServerSettings _chosen = new();
    private readonly ServerCapacity _sut;

    public ServerCapacityTests()
    {
        _settings.GetAsync().Returns(_chosen);
        _rooms.GetHeaviestRoomsAsync(Arg.Any<int>()).Returns([new HeavyRoom("Guestbook", 171, null), new HeavyRoom("Corridor", 156, null), new HeavyRoom("Locksmith", 112, null)]);
        GivenMemory(128 * Gb);
        _sut = new ServerCapacity(_settings, _orchestrator, _hardware, _rooms, _labs, _desktops, Options.Create(new ServerOptions()),
            Options.Create(new LabOptions { MemoryLimitMb = 128, MaxActiveLabsServer = 100, MaxActiveLabsPerUser = 1 }), Options.Create(_desktopOptions));
    }

    [Theory]
    [InlineData(128 * Gb, 112, 100, 77)] // stops at the 100 labs that were tested
    [InlineData(15803, 13, 77, 9)]
    [InlineData(3 * Gb, 1, 5, 0)]
    public async Task Limits_NobodyChose_ComeFromTheMemory(long total, int memoryGb, int labs, int desktops)
    {
        GivenMemory(total);

        var limits = await _sut.GetLimitsAsync();

        Assert.Equal((memoryGb * Gb, labs, desktops), (limits.MemoryMb, limits.LabLimit, limits.DesktopLimit));
    }

    [Fact]
    public async Task Limits_NoRoomWasMeasured_CountWithTheLimitOfALab()
    {
        _rooms.GetHeaviestRoomsAsync(Arg.Any<int>()).Returns([]);
        Assert.Equal(128, (await _sut.GetLimitsAsync()).StudentMb);

        _chosen.LabsEach = 2;
        GivenMemory(3 * Gb); // 1024 MB for labs of 128
        Assert.Equal(4 * 2, (await _sut.GetLimitsAsync()).LabLimit);
    }

    [Fact]
    public async Task Limits_NobodyChoseLabsEach_ComesFromTheConfiguration() => Assert.Equal(1, (await _sut.GetLimitsAsync()).LabsEach);

    [Theory]
    [InlineData(3, 300, 65)] // 171 + 156 + 112 MB for each student, and 1300 more with Kali
    [InlineData(5, 500, 65)] // there are only three rooms to open
    public async Task Limits_MoreLabsEach_CountWithThatManyOfTheHeaviestRooms(int each, int labs, int desktops)
    {
        _chosen.LabsEach = each;

        var limits = await _sut.GetLimitsAsync();

        Assert.Equal((each, labs, desktops, 171), (limits.LabsEach, limits.LabLimit, limits.DesktopLimit, limits.StudentMb));
    }

    [Fact]
    public async Task Limits_TheOwnerChose_AreKept()
    {
        (_chosen.MemoryMb, _chosen.LabLimit, _chosen.DesktopLimit) = (64 * Gb, 150, 20);

        var limits = await _sut.GetLimitsAsync();

        Assert.Equal((64 * Gb, 150, 20), (limits.MemoryMb, limits.LabLimit, limits.DesktopLimit));
    }

    [Fact]
    public async Task Limits_ComputerLostMemory_NeverMoreThanItHas()
    {
        _chosen.MemoryMb = 200 * Gb;
        Assert.Equal(128 * Gb, (await _sut.GetLimitsAsync()).MemoryMb);
    }

    [Fact]
    public async Task Limits_DesktopsTurnedOff_StayOff()
    {
        _desktopOptions.Max = 0;
        _chosen.DesktopLimit = 20;
        Assert.Equal(0, (await _sut.GetLimitsAsync()).DesktopLimit);
    }

    [Fact]
    public async Task Use_CountsWhatEachRoomUsuallyTakes()
    {
        // The two players of a duel share its memory.
        _labs.GetRunningRoomsAsync().Returns([RoomOf(60), RoomOf(null), RoomOf(80, players: 2), RoomOf(80, players: 2)]);
        _desktops.CountAsync().Returns(2);

        Assert.Equal(new ServerUse(4, 2, 60 + 128 + 80 + 2 * 1300), await _sut.GetUseAsync());
    }

    [Fact]
    public async Task CheckDisk_RefusesOnlyWhenItIsAlmostFull()
    {
        _hardware.GetFreeDiskMb("/var/lib/docker").Returns(5120, null, 5119);

        await _sut.CheckDiskAsync();
        await _sut.CheckDiskAsync(); // not known: nobody is stopped for it
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CheckDiskAsync());
    }

    [Fact]
    public async Task CheckDisk_CountsWhatIsComing()
    {
        _hardware.GetFreeDiskMb("/var/lib/docker").Returns(5120 + 6000);
        await _sut.CheckDiskAsync(6000);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CheckDiskAsync(6001));
    }

    private void GivenMemory(long mb) => _orchestrator.GetMachineAsync().Returns(new LabMachine(mb, 8, "/var/lib/docker"));

    private static Room RoomOf(int? memoryMb, int players = 1) => new()
    {
        Slug = "r", Title = "R", Description = "d", Image = "i", UsualMemoryMb = memoryMb, Players = players
    };
}
