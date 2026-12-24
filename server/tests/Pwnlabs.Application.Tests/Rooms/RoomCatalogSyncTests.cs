using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Rooms;

public class RoomCatalogSyncTests
{
    private readonly IRoomManifestSource _manifestSource = Substitute.For<IRoomManifestSource>();
    private readonly IRoomRepository _roomRepository = Substitute.For<IRoomRepository>();
    private readonly RoomCatalogSync _sut;

    public RoomCatalogSyncTests()
    {
        _sut = new RoomCatalogSync(_manifestSource, _roomRepository);
    }

    private static RoomManifest Manifest(string slug = "test-room") => new(
        Slug: slug,
        Title: "Test Room",
        Description: "A room used by the tests.",
        Category: RoomCategory.Web,
        Difficulty: RoomDifficulty.Easy,
        Points: 20,
        Image: $"pwnlabs/{slug}:latest",
        ContainerPort: 8080,
        IsPublished: true,
        Flags: [new RoomFlagManifest("main", "Main flag", "Look around.")]
    );

    private static Room RoomFrom(RoomManifest m)
    {
        var room = new Room
        {
            Slug = m.Slug,
            Title = m.Title,
            Description = m.Description,
            Category = m.Category,
            Difficulty = m.Difficulty,
            Points = m.Points,
            Image = m.Image,
            ContainerPort = m.ContainerPort,
            IsPublished = m.IsPublished
        };

        room.Flags = m.Flags.Select((f, i) => new RoomFlag
        {
            RoomId = room.Id,
            Key = f.Key,
            Title = f.Title,
            Hint = f.Hint,
            Order = i
        }).ToList();

        return room;
    }

    private static readonly IReadOnlyList<RoomFlagManifest> ThreeFlags =
    [
        new("history", "Old history", "Check the past."),
        new("server", "Behind the counter", "Plain text."),
        new("premium", "Members only", "Become one.")
    ];

    private void GivenManifests(params RoomManifest[] manifests)
    {
        _manifestSource.LoadAsync(Arg.Any<CancellationToken>()).Returns(manifests);
    }

    private void GivenRoomsInDatabase(params Room[] rooms)
    {
        _roomRepository.GetAllAsync().Returns(rooms.ToList());
    }

    // ---------- Kali ----------

    [Fact]
    public async Task SyncAsync_StoresThatANewRoomNeedsKali()
    {
        GivenManifests(Manifest() with { NeedsKali = true });
        GivenRoomsInDatabase();

        await _sut.SyncAsync(CancellationToken.None);

        _roomRepository.Received(1).Add(Arg.Is<Room>(r => r.NeedsKali));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SyncAsync_UpdatesAnExistingRoom_WhenOnlyNeedsKaliChanged(bool needsKali)
    {
        var room = RoomFrom(Manifest());
        room.NeedsKali = !needsKali;
        GivenManifests(Manifest() with { NeedsKali = needsKali });
        GivenRoomsInDatabase(room);

        await _sut.SyncAsync(CancellationToken.None);

        Assert.Equal(needsKali, room.NeedsKali);
        Assert.Equal(needsKali, Pwnlabs.Application.Rooms.RoomService.ToResponse(room).NeedsKali);
        await _roomRepository.Received(1).SaveChangesAsync();
    }

    // ---------- Memory ----------

    [Fact]
    public async Task SyncAsync_StoresTheMeasuredMemoryOfANewRoom()
    {
        GivenManifests(Manifest() with { UsualMemoryMb = 29 });
        GivenRoomsInDatabase();

        await _sut.SyncAsync(CancellationToken.None);

        _roomRepository.Received(1).Add(Arg.Is<Room>(r => r.UsualMemoryMb == 29));
    }

    [Fact]
    public async Task SyncAsync_UpdatesAnExistingRoom_WhenOnlyTheMeasuredMemoryChanged()
    {
        var room = RoomFrom(Manifest());
        GivenManifests(Manifest() with { UsualMemoryMb = 154 });
        GivenRoomsInDatabase(room);

        await _sut.SyncAsync(CancellationToken.None);

        Assert.Equal(154, room.UsualMemoryMb);
        await _roomRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task SyncAsync_Throws_WhenTheMeasuredMemoryIsNotAboveZero()
    {
        GivenManifests(Manifest() with { UsualMemoryMb = 0 });
        GivenRoomsInDatabase();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SyncAsync(CancellationToken.None));
    }

    // ---------- Topic ----------

    [Fact]
    public async Task SyncAsync_StoresTheTopicOfANewRoom()
    {
        GivenManifests(Manifest() with { Topic = "SQL injection" });
        GivenRoomsInDatabase();

        await _sut.SyncAsync(CancellationToken.None);

        _roomRepository.Received(1).Add(Arg.Is<Room>(r => r.Topic == "SQL injection"));
    }

    [Fact]
    public async Task SyncAsync_UpdatesAnExistingRoom_WhenOnlyTheTopicChanged()
    {
        var room = RoomFrom(Manifest());
        GivenManifests(Manifest() with { Topic = "XSS" });
        GivenRoomsInDatabase(room);

        await _sut.SyncAsync(CancellationToken.None);

        Assert.Equal("XSS", room.Topic);
        Assert.Equal("XSS", Pwnlabs.Application.Rooms.RoomService.ToResponse(room).Topic);
        await _roomRepository.Received(1).SaveChangesAsync();
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("SQL injection, XSS")]
    [InlineData("A topic that goes on and on, far past forty letters")]
    public async Task SyncAsync_Throws_WhenTheTopicIsNotAShortName(string topic)
    {
        GivenManifests(Manifest() with { Topic = topic });
        GivenRoomsInDatabase();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SyncAsync(CancellationToken.None));
    }

    // ---------- Adding ----------

    [Fact]
    public async Task SyncAsync_AddsRoom_WhenSlugIsNotInDatabase()
    {
        // Arrange
        GivenManifests(Manifest("test-room"));
        GivenRoomsInDatabase();

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        _roomRepository.Received(1).Add(Arg.Is<Room>(r =>
            r.Slug == "test-room"
            && r.Title == "Test Room"
            && r.Image == "pwnlabs/test-room:latest"
            && r.ContainerPort == 8080
            && r.IsPublished));
        await _roomRepository.Received(1).SaveChangesAsync();
        Assert.Equal(new RoomCatalogSyncResult(1, 0, 0), result);
    }

    // ---------- Updating ----------

    [Fact]
    public async Task SyncAsync_UpdatesExistingRoom_WhenManifestChanged()
    {
        // Arrange
        var manifest = Manifest("test-room") with { Title = "New Title", Points = 50 };
        var existing = RoomFrom(Manifest("test-room"));
        var originalId = existing.Id;
        GivenManifests(manifest);
        GivenRoomsInDatabase(existing);

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        Assert.Equal("New Title", existing.Title);
        Assert.Equal(50, existing.Points);
        Assert.Equal(originalId, existing.Id);
        _roomRepository.DidNotReceive().Add(Arg.Any<Room>());
        await _roomRepository.Received(1).SaveChangesAsync();
        Assert.Equal(new RoomCatalogSyncResult(0, 1, 0), result);
    }

    [Fact]
    public async Task SyncAsync_DoesNotSave_WhenNothingChanged()
    {
        // Arrange
        var manifest = Manifest("test-room");
        GivenManifests(manifest);
        GivenRoomsInDatabase(RoomFrom(manifest));

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        await _roomRepository.DidNotReceive().SaveChangesAsync();
        Assert.False(result.HasChanges);
    }

    // ---------- Unpublishing ----------

    [Fact]
    public async Task SyncAsync_UnpublishesRoom_WhenItHasNoManifest()
    {
        // Arrange
        var orphan = RoomFrom(Manifest("removed-room"));
        GivenManifests(Manifest("test-room"));
        GivenRoomsInDatabase(RoomFrom(Manifest("test-room")), orphan);

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        Assert.False(orphan.IsPublished);
        await _roomRepository.Received(1).SaveChangesAsync();
        Assert.Equal(new RoomCatalogSyncResult(0, 0, 1), result);
    }

    [Fact]
    public async Task SyncAsync_LeavesUnpublishedRoomAlone_WhenItHasNoManifest()
    {
        // Arrange
        var hidden = RoomFrom(Manifest("old-test-room"));
        hidden.IsPublished = false;
        GivenManifests(Manifest("test-room"));
        GivenRoomsInDatabase(RoomFrom(Manifest("test-room")), hidden);

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        Assert.False(hidden.IsPublished);
        Assert.False(result.HasChanges);
    }

    [Fact]
    public async Task SyncAsync_ChangesNothing_WhenThereAreNoManifests()
    {
        // Arrange
        var room = RoomFrom(Manifest("test-room"));
        GivenManifests();
        GivenRoomsInDatabase(room);

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        Assert.True(room.IsPublished);
        Assert.False(result.HasChanges);
        await _roomRepository.DidNotReceive().GetAllAsync();
        await _roomRepository.DidNotReceive().SaveChangesAsync();
    }

    // ---------- Validation ----------

    [Fact]
    public async Task SyncAsync_Throws_WhenTwoManifestsShareASlug()
    {
        // Arrange
        GivenManifests(Manifest("test-room"), Manifest("test-room"));
        GivenRoomsInDatabase();

        // Act
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.SyncAsync(CancellationToken.None));

        // Assert
        Assert.Contains("test-room", ex.Message);
        await _roomRepository.DidNotReceive().SaveChangesAsync();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(70000)]
    public async Task SyncAsync_Throws_WhenContainerPortIsInvalid(int port)
    {
        // Arrange
        GivenManifests(Manifest("test-room") with { ContainerPort = port });
        GivenRoomsInDatabase();

        // Act + Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.SyncAsync(CancellationToken.None));
        _roomRepository.DidNotReceive().Add(Arg.Any<Room>());
    }

    [Fact]
    public async Task SyncAsync_Throws_WhenImageIsMissing()
    {
        // Arrange
        GivenManifests(Manifest("test-room") with { Image = " " });
        GivenRoomsInDatabase();

        // Act + Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.SyncAsync(CancellationToken.None));
    }

    // ---------- Starting account ----------

    [Fact]
    public async Task SyncAsync_StoresStartingAccount_FromManifest()
    {
        // Arrange
        var existing = RoomFrom(Manifest("test-room"));
        GivenManifests(Manifest("test-room") with { StartingAccount = new RoomAccount("player", "secret123") });
        GivenRoomsInDatabase(existing);

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        Assert.Equal("player", existing.StartingUsername);
        Assert.Equal("secret123", existing.StartingPassword);
        Assert.Equal(new RoomCatalogSyncResult(0, 1, 0), result);
    }

    [Fact]
    public async Task SyncAsync_Throws_WhenStartingAccountHasNoPassword()
    {
        // Arrange
        GivenManifests(Manifest("test-room") with { StartingAccount = new RoomAccount("player", "") });
        GivenRoomsInDatabase();

        // Act + Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.SyncAsync(CancellationToken.None));
    }

    // ---------- Flags ----------

    [Fact]
    public async Task SyncAsync_AddsRoomWithItsFlags_InManifestOrder()
    {
        // Arrange
        GivenManifests(Manifest("test-room") with { Flags = ThreeFlags });
        GivenRoomsInDatabase();

        // Act
        await _sut.SyncAsync(CancellationToken.None);

        // Assert
        _roomRepository.Received(1).Add(Arg.Is<Room>(r =>
            r.Flags.Count == 3
            && r.Flags[0].Key == "history" && r.Flags[0].Order == 0
            && r.Flags[1].Key == "server" && r.Flags[1].Order == 1
            && r.Flags[2].Key == "premium" && r.Flags[2].Title == "Members only" && r.Flags[2].Order == 2
            && r.Flags.All(f => f.RoomId == r.Id)));
    }

    [Fact]
    public async Task SyncAsync_AddsFlag_WhenManifestHasANewOne()
    {
        // Arrange
        var existing = RoomFrom(Manifest("test-room"));
        GivenManifests(Manifest("test-room") with
        {
            Flags = [new("main", "Main flag", "Look around."), new("extra", "Extra", "More.")]
        });
        GivenRoomsInDatabase(existing);

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        Assert.Equal(["main", "extra"], existing.Flags.Select(f => f.Key));
        Assert.Equal(1, existing.Flags.Single(f => f.Key == "extra").Order);
        Assert.Equal(new RoomCatalogSyncResult(0, 1, 0), result);
    }

    [Fact]
    public async Task SyncAsync_UpdatesFlagTitleAndHint_AndKeepsItsId()
    {
        // Arrange
        var existing = RoomFrom(Manifest("test-room"));
        var flagId = existing.Flags[0].Id;
        GivenManifests(Manifest("test-room") with { Flags = [new("main", "Renamed", "New hint.")] });
        GivenRoomsInDatabase(existing);

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        var flag = Assert.Single(existing.Flags);
        Assert.Equal(flagId, flag.Id);
        Assert.Equal("Renamed", flag.Title);
        Assert.Equal("New hint.", flag.Hint);
        Assert.Equal(new RoomCatalogSyncResult(0, 1, 0), result);
    }

    [Fact]
    public async Task SyncAsync_RemovesFlag_WhenManifestNoLongerHasIt()
    {
        // Arrange
        var existing = RoomFrom(Manifest("test-room") with { Flags = ThreeFlags });
        GivenManifests(Manifest("test-room") with { Flags = [ThreeFlags[0], ThreeFlags[2]] });
        GivenRoomsInDatabase(existing);

        // Act
        var result = await _sut.SyncAsync(CancellationToken.None);

        // Assert
        Assert.Equal(["history", "premium"], existing.Flags.Select(f => f.Key));
        Assert.Equal(1, existing.Flags.Single(f => f.Key == "premium").Order);
        Assert.Equal(new RoomCatalogSyncResult(0, 1, 0), result);
    }

    [Fact]
    public async Task SyncAsync_Throws_WhenRoomHasNoFlags()
    {
        // Arrange
        GivenManifests(Manifest("test-room") with { Flags = [] });
        GivenRoomsInDatabase();

        // Act + Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.SyncAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SyncAsync_Throws_WhenTwoFlagsShareAKey()
    {
        // Arrange
        GivenManifests(Manifest("test-room") with
        {
            Flags = [new("main", "One", "Hint."), new("main", "Two", "Hint.")]
        });
        GivenRoomsInDatabase();

        // Act
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.SyncAsync(CancellationToken.None));

        // Assert
        Assert.Contains("main", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Main")]
    [InlineData("has space")]
    [InlineData("1st")]
    [InlineData("with-dash")]
    [InlineData("a_key_that_is_much_longer_than_32_chars")]
    public async Task SyncAsync_Throws_WhenFlagKeyIsInvalid(string key)
    {
        // Arrange
        GivenManifests(Manifest("test-room") with { Flags = [new(key, "Title", "Hint.")] });
        GivenRoomsInDatabase();

        // Act + Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.SyncAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SyncAsync_Throws_WhenFlagHasNoTitle()
    {
        // Arrange
        GivenManifests(Manifest("test-room") with { Flags = [new("main", " ", "Hint.")] });
        GivenRoomsInDatabase();

        // Act + Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.SyncAsync(CancellationToken.None));
    }

    // ---------- Companions ----------

    [Fact]
    public async Task SyncAsync_StoresCompanions_FromManifest()
    {
        var manifest = Manifest() with { Companions = [new("target", "pwnlabs/code-runner:latest")] };
        GivenManifests(manifest);
        GivenRoomsInDatabase(RoomFrom(manifest));

        var result = await _sut.SyncAsync(CancellationToken.None);

        Assert.Equal(1, result.Updated);
    }

    [Fact]
    public async Task SyncAsync_StoresAChainOfMachines_WithTheirFlags()
    {
        var plain = Manifest() with { Companions = [new("web", "i"), new("db", "i")] };
        var manifest = plain with { Companions = [new("web", "i"), new("db", "i", "web", [plain.Flags[0].Key])] };
        var room = RoomFrom(plain);
        GivenManifests(manifest);
        GivenRoomsInDatabase(room);

        Assert.Equal(1, (await _sut.SyncAsync(CancellationToken.None)).Updated);
        Assert.Equal("web", room.Companions[1].Behind);
        Assert.Equal([plain.Flags[0].Key], room.Companions[1].Flags);
        Assert.Equal(0, (await _sut.SyncAsync(CancellationToken.None)).Updated);
    }

    [Theory]
    [InlineData("nobody", null)]
    [InlineData("db", null)]
    [InlineData(null, "no_such_flag")]
    public async Task SyncAsync_Throws_WhenAMachineIsOutOfReachOrItsFlagIsUnknown(string? behind, string? flag)
    {
        GivenManifests(Manifest() with { Companions = [new("db", "i", behind, flag is null ? null : [flag])] });
        GivenRoomsInDatabase();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SyncAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("Not A Host", "pwnlabs/code-runner:latest")]
    [InlineData("target", "")]
    public async Task SyncAsync_Throws_WhenCompanionIsInvalid(string name, string image)
    {
        GivenManifests(Manifest() with { Companions = [new(name, image)] });
        GivenRoomsInDatabase();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SyncAsync(CancellationToken.None));
    }
}
