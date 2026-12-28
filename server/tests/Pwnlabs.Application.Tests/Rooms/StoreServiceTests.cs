using System.Text.Json;
using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Application.Rooms.Store;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Tests.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Rooms;

public class StoreServiceTests
{
    private readonly IRoomStore _store = Substitute.For<IRoomStore>();
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly IRoomPackageReader _packages = Substitute.For<IRoomPackageReader>();
    private readonly IRoomBuilder _builder = Substitute.For<IRoomBuilder>();
    private readonly IRoomJobQueue _queue = Substitute.For<IRoomJobQueue>();
    private readonly ILabOrchestrator _orchestrator = Substitute.For<ILabOrchestrator>();
    private readonly Guid _teacher = Guid.NewGuid();
    private readonly List<InstalledRoom> _installed = [];
    private readonly IServerCapacity _capacity = Capacity.Of();
    private readonly IAiModels _models = Substitute.For<IAiModels>();
    private readonly StoreService _sut;

    public StoreServiceTests()
    {
        _rooms.GetInstalledAsync(_teacher).Returns(_installed);
        _rooms.GetVersionsAsync("shop").Returns([]);
        _rooms.GetUnusedAsync().Returns([]);
        _orchestrator.ImageExistsAsync(Arg.Any<string>()).Returns(true);
        _packages.ReadAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(_ => PackageOf("shop"));
        GivenStoreVersion(1);
        _sut = new StoreService(_store, _rooms, _packages, _builder, _queue, _orchestrator, _capacity, _models,
            Options.Create(new LabOptions { MemoryLimitMb = 128, CpuLimit = 0.5 }));
    }

    [Fact]
    public async Task Install_RoomNobodyHas_IsBuiltOnceForTheServer()
    {
        Room? made = null;
        InstalledRoom? link = null;
        _rooms.Add(Arg.Do<Room>(r => made = r));
        _rooms.Add(Arg.Do<InstalledRoom>(i => link = i));

        Assert.Null(await InstallAsync());

        Assert.NotNull(made);
        Assert.Null(made.OwnerId);
        Assert.Equal(("shop", "shop", RoomBuildStatus.Building), (made.Slug, made.StoreSlug, made.BuildStatus));
        Assert.Equal((_teacher, made.Id), (link!.TeacherId, link.RoomId));
        _queue.Received(1).Add(Arg.Is<RoomJob>(j => j.RoomId == made.Id && j.Package != null));
    }

    [Fact]
    public async Task Install_DiskAlmostFull_OnlyRoomsTheServerHas()
    {
        _capacity.CheckDiskAsync().Returns(Task.FromException(new ConflictException("The disk is almost full.")));
        Assert.Equal("The disk is almost full.", await InstallAsync());
        _queue.DidNotReceive().Add(Arg.Any<RoomJob>());

        GivenVersion(1);
        Assert.Null(await InstallAsync());
    }

    [Fact]
    public async Task Install_RoomTheServerHas_IsThereAtOnce()
    {
        var room = GivenVersion(1);
        Assert.Null(await InstallAsync());
        _rooms.Received(1).Add(Arg.Is<InstalledRoom>(i => i.RoomId == room.Id));
        _queue.DidNotReceive().Add(Arg.Any<RoomJob>());
    }

    [Fact]
    public async Task Install_RoomWhoseImageWasDeletedInDocker_IsBuiltAgainInTheSameRow()
    {
        var room = GivenVersion(1);
        _orchestrator.ImageExistsAsync(Arg.Any<string>()).Returns(false);

        await InstallAsync();

        _rooms.DidNotReceive().Add(Arg.Any<Room>());
        _queue.Received(1).Add(Arg.Is<RoomJob>(j => j.RoomId == room.Id && j.Package != null));
    }

    [Fact]
    public async Task Install_WhenAnOldRoomOfThisServerHasTheName_GetsAnotherSlug()
    {
        GivenVersion(1, storeSlug: null).IsPublished = false;
        Room? made = null;
        _rooms.Add(Arg.Do<Room>(r => made = r));

        await InstallAsync();

        Assert.Equal(("shop-v1", "shop"), (made!.Slug, made.StoreSlug));
    }

    [Fact]
    public async Task Install_WhileAnotherTeacherInstallsIt_WaitsForTheSameBuild()
    {
        var room = GivenVersion(1);
        (room.Image, room.BuildStatus) = ("", RoomBuildStatus.Building);

        await InstallAsync();

        _rooms.Received(1).Add(Arg.Is<InstalledRoom>(i => i.RoomId == room.Id));
        _queue.DidNotReceive().Add(Arg.Any<RoomJob>());
    }

    [Fact]
    public async Task Update_KeepsTheOldVersionUntilTheNewOneIsBuilt()
    {
        var old = GivenVersion(1);
        var mine = GivenInstalled(old);
        (mine.AiModel, mine.AiModelPassed) = ("weak:4b", true);
        GivenStoreVersion(2);
        Room? made = null;
        _rooms.Add(Arg.Do<Room>(r => made = r));

        await InstallAsync();

        Assert.Equal(("shop-v2", 2), (made!.Slug, made.Version));
        Assert.Equal((old.Id, (Guid?)made.Id), (mine.RoomId, mine.NextRoomId));

        _rooms.GetWaitingForAsync(made.Id).Returns([mine]);
        await _sut.FinishAsync(made);
        Assert.Equal((made.Id, (Guid?)null), (mine.RoomId, mine.NextRoomId));
        await _rooms.Received(1).MoveStarAsync(_teacher, old.Id, made.Id);
        Assert.Equal(("weak:4b", null), (mine.AiModel, mine.AiModelPassed));
    }

    [Fact]
    public async Task ChangingTheRoom_WaitsForTheTestOfItsModel()
    {
        var mine = GivenInstalled(GivenVersion(1));
        mine.AiTest = ModelTestStatus.Running;
        GivenStoreVersion(2);

        Assert.Contains("is tested", await InstallAsync());
        await Assert.ThrowsAsync<ConflictException>(() => _sut.RemoveAsync(_teacher, "shop"));
    }

    [Fact]
    public async Task GetRoom_WithAnAi_SaysIfItsModelIsHere()
    {
        var entry = new StoreEntry("shop", "Shop", "d", "Ai", "Easy", 10, "shop.zip", "00", UsesAi: true, AiModel: "m:9b");
        _store.GetAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new StoreList([entry], DateTime.UtcNow, false));
        _models.GetAsync(Arg.Any<CancellationToken>()).Returns([new InstalledModel("m:9b", 6000)], [], null);

        async Task<StoreRoomAi?> AiAsync() => (await _sut.GetRoomAsync(_teacher, "shop", CancellationToken.None)).Ai;
        Assert.Equal(new StoreRoomAi("m:9b", true, true, 6000, false), await AiAsync());
        Assert.Equal(new StoreRoomAi("m:9b", true, false, null, false), await AiAsync());
        Assert.Equal(new StoreRoomAi("m:9b", false, false, null, false), await AiAsync());
    }

    [Fact]
    public async Task Install_PackageOfAnotherRoom_IsRefusedAndDeleted()
    {
        _packages.ReadAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(PackageOf("other"));
        Assert.Contains("another room", await InstallAsync());
        _packages.Received(1).Delete(Arg.Any<RoomPackage>());
        _rooms.DidNotReceive().Add(Arg.Any<InstalledRoom>());
    }

    [Fact]
    public async Task Install_OneBadRoom_DoesNotStopTheOthers()
    {
        GivenVersion(1);
        var result = await _sut.InstallAsync(_teacher, ["nope", "shop"], CancellationToken.None);
        Assert.Equal([("nope", "The store does not have this room."), ("shop", null)], result.Select(r => (r.Slug, r.Error)));
    }

    [Fact]
    public async Task Remove_CleansWhatNobodyNeeds_AndKeepsTheRow()
    {
        var room = GivenVersion(1);
        room.Companions = [new RoomCompanion { Name = "a", Image = "pwnlabs-store/shop-a:1" }, new RoomCompanion { Name = "b", Image = "pwnlabs/code-runner:latest" }];
        var mine = GivenInstalled(room);
        _rooms.GetUnusedAsync().Returns([room]);

        await _sut.RemoveAsync(_teacher, "shop");

        _rooms.Received(1).Remove(mine);
        _rooms.DidNotReceive().Remove(Arg.Any<Room>());
        await _builder.Received(1).RemoveImageAsync("pwnlabs-store/shop:1");
        await _builder.Received(1).RemoveImageAsync("pwnlabs-store/shop-a:1");
        await _builder.DidNotReceive().RemoveImageAsync("pwnlabs/code-runner:latest");
        Assert.Equal(("", false), (room.Image, room.IsPublished));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.RemoveAsync(_teacher, "never"));
    }

    [Theory]
    [InlineData(false, 1, RoomBuildStatus.Ready, "Available")]
    [InlineData(true, 1, RoomBuildStatus.Ready, "Installed")]
    [InlineData(true, 2, RoomBuildStatus.Ready, "Update")]
    [InlineData(true, 1, RoomBuildStatus.Building, "Installing")]
    [InlineData(true, 1, RoomBuildStatus.Failed, "Failed")]
    public async Task Get_SaysWhereEachRoomIs(bool installed, int storeVersion, RoomBuildStatus status, string expected)
    {
        var room = GivenVersion(1);
        room.BuildStatus = status;
        if (installed) GivenInstalled(room);
        GivenStoreVersion(storeVersion);

        var answer = Assert.Single((await _sut.GetAsync(_teacher, false, CancellationToken.None)).Rooms);
        Assert.Equal(expected, answer.State);
        // One machine next to the main one.
        Assert.Equal((256, 1.0), (answer.Resources.MaxMemoryMb, answer.Resources.MaxCpu));
    }

    [Fact]
    public async Task List_SaysWhenARoomCameIntoTheStore()
    {
        // The list as pwnlabs-rooms writes it; an older list has no date.
        const string list = """
            [{"slug":"a","title":"A","description":"d","category":"Web","difficulty":"Easy","points":10,"file":"a.zip","sha256":"00","added":"2026-12-25T02:30:00Z"},
             {"slug":"b","title":"B","description":"d","category":"Web","difficulty":"Easy","points":10,"file":"b.zip","sha256":"00"}]
            """;
        var entries = JsonSerializer.Deserialize<List<StoreEntry>>(list, JsonSerializerOptions.Web)!;
        _store.GetAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new StoreList(entries, DateTime.UtcNow, false));

        var rooms = (await _sut.GetAsync(_teacher, false, CancellationToken.None)).Rooms;

        Assert.Equal([new DateTime(2026, 12, 25, 2, 30, 0, DateTimeKind.Utc), null], rooms.OrderBy(r => r.Slug).Select(r => r.Added));
    }

    private async Task<string?> InstallAsync() => Assert.Single(await _sut.InstallAsync(_teacher, ["shop"], CancellationToken.None)).Error;

    private void GivenStoreVersion(int version)
    {
        var entry = new StoreEntry("shop", "Shop", "d", "Web", "Easy", 10, "shop.zip", "00", version, Machines: [new StoreMachine("db")]);
        _store.GetAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new StoreList([entry], DateTime.UtcNow, false));
        _store.OpenAsync(entry, Arg.Any<CancellationToken>()).Returns(_ => new MemoryStream());
    }

    private Room GivenVersion(int version, string? storeSlug = "shop")
    {
        var room = new Room
        {
            Slug = "shop", StoreSlug = storeSlug, Title = "Shop", Description = "d", ContainerPort = 80, Version = version,
            Image = storeSlug is null ? "pwnlabs/shop:latest" : $"pwnlabs-store/shop:{version}", IsPublished = true
        };
        _rooms.GetVersionsAsync("shop").Returns([room]);
        return room;
    }

    private InstalledRoom GivenInstalled(Room room)
    {
        var installed = new InstalledRoom { TeacherId = _teacher, RoomId = room.Id, Room = room };
        _installed.Add(installed);
        return installed;
    }

    private static RoomPackage PackageOf(string slug) => new(
        new RoomManifest(slug, "Shop", "d", RoomCategory.Web, RoomDifficulty.Easy, 10, "built-by-pwnlabs", 80, true, [new RoomFlagManifest("main", "Main", "h")]),
        "room.tar", null, new Dictionary<string, string>());
}
