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
        IsPublished: true
    );

    private static Room RoomFrom(RoomManifest m) => new()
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

    private void GivenManifests(params RoomManifest[] manifests)
    {
        _manifestSource.LoadAsync(Arg.Any<CancellationToken>()).Returns(manifests);
    }

    private void GivenRoomsInDatabase(params Room[] rooms)
    {
        _roomRepository.GetAllAsync().Returns(rooms.ToList());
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
}
