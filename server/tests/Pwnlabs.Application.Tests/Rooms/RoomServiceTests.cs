using Microsoft.Extensions.Options;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Dtos;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Domain.Entities;
using NSubstitute;
using Pwnlabs.Application.Rooms;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Rooms;

public class RoomServiceTests
{
    private readonly IRoomRepository _roomRepository = Substitute.For<IRoomRepository>();
    private readonly RoomService _sut;

    public RoomServiceTests()
    {
        _sut = new RoomService(_roomRepository,
            Options.Create(new LabOptions { MemoryLimitMb = 128, CpuLimit = 0.5 }));
    }

    // ---------- What a lab takes from the server ----------

    [Fact]
    public async Task GetAllAsync_TellsWhatALabUsedAndWhatItMayUse()
    {
        var room = new Room
        {
            Slug = "guestbook", Title = "Guestbook", Description = "d", Image = "i", ContainerPort = 80, UsualMemoryMb = 160,
            Companions = [new RoomCompanion { Name = "reader", Image = "r", MemoryMb = 384 }, new RoomCompanion { Name = "other", Image = "o" }]
        };
        _roomRepository.GetPublishedAsync().Returns([room]);

        var resources = (await _sut.GetAllAsync()).Single().Resources;

        Assert.Equal(new RoomResourcesResponse(160, 128 + 384 + 128, 1.5), resources);
    }

    [Fact]
    public async Task GetAllAsync_TellsWhenTheTeacherGotTheRoom()
    {
        var teacher = Guid.NewGuid();
        var (installed, made) = (new DateTime(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc));
        var store = new Room { Slug = "shop-v2", StoreSlug = "shop", Title = "Shop", Description = "d", Image = "i", Version = 2 };
        var own = new Room { Slug = "mine", Title = "Mine", Description = "d", Image = "i", OwnerId = teacher, CreatedAt = made };
        _roomRepository.GetPublishedAsync(teacher).Returns([store, own]);
        _roomRepository.GetInstalledAsync(teacher).Returns([new InstalledRoom { TeacherId = teacher, RoomId = store.Id, InstalledAt = installed }]);

        var rooms = await _sut.GetAllAsync(teacher);

        Assert.Equal([(installed, 2), (made, 1)], rooms.Select(r => (r.Added!.Value, r.Version!.Value)));
    }

    [Fact]
    public void ToResponse_ForAStudent_SaysNothingAboutTheServer()
    {
        var room = new Room { Slug = "a", Title = "A", Description = "d", Image = "i", ContainerPort = 80, UsualMemoryMb = 30 };

        var response = RoomService.ToResponse(room);
        Assert.Null(response.Resources);
        Assert.Null(response.Version);
    }

    // ---------- GetAllAsync ----------

    [Fact]
    public async Task GetAllAsync_ReturnsMappedRoomsInRepositoryOrder()
    {
        // Arrange
        var room1 = new Room
        {
            Slug = "get-pwned",
            Title = "Room101",
            Description = "reverse connection tcp exploit to get a shell",
            Category = RoomCategory.Pwn,
            Difficulty = RoomDifficulty.Easy,
            Points = 18,
            Image = "pwnlabs/get-pwned:latest",
            ContainerPort = 54322,
            IsPublished = true
        };

        var room2 = new Room
        {
            Slug = "basic-crypto",
            Title = "Room30",
            Description = "Use cryptographic tools to decrypt the message and get the flag",
            Category = RoomCategory.Crypto,
            Difficulty = RoomDifficulty.Easy,
            Points = 12,
            Image = "pwnlabs/basic-crypto:latest",
            ContainerPort = 54301,
            IsPublished = true
        };

        _roomRepository.GetPublishedAsync().Returns(new List<Room> { room1, room2 });

        // Act
        var result = await _sut.GetAllAsync();

        // Assert
        Assert.Equal(2, result.Count());
        Assert.Equal("get-pwned", result[0].Slug);
        Assert.Equal("basic-crypto", result[1].Slug);
    }

    // ---------- SetStarAsync ----------

    [Fact]
    public async Task SetStarAsync_GivesAndTakesTheStarOfThisTeacher()
    {
        var teacherId = Guid.NewGuid();
        var room = new Room { Slug = "shop", Title = "Shop", Description = "d", Image = "i" };
        _roomRepository.GetPublishedBySlugAsync("shop", teacherId).Returns(room);

        await _sut.SetStarAsync("shop", teacherId, starred: true);
        await _roomRepository.Received(1).StarAsync(teacherId, room.Id);

        await _sut.SetStarAsync("shop", teacherId, starred: false);
        await _roomRepository.Received(1).UnstarAsync(teacherId, room.Id);
    }

    [Fact]
    public async Task SetStarAsync_RoomTheTeacherCannotSee_IsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.SetStarAsync("room-of-a-colleague", Guid.NewGuid(), starred: true));
        await _roomRepository.DidNotReceive().StarAsync(Arg.Any<Guid>(), Arg.Any<Guid>());
    }

    // ---------- GetBySlugAsync ----------

    [Fact]
    public async Task GetBySlugAsync_ExistingRoom_ReturnsMappedResponse()
    {
        // Arrange
        var room = new Room
        {
            Slug = "get-pwned",
            Title = "Room101",
            Description = "reverse connection tcp exploit to get a shell",
            Category = RoomCategory.Pwn,
            Difficulty = RoomDifficulty.Easy,
            Points = 18,
            Image = "pwnlabs/get-pwned:latest",
            ContainerPort = 54322,
            IsPublished = true
        };

        _roomRepository.GetPublishedBySlugAsync("get-pwned").Returns(room);

        // Act
        var result = await _sut.GetBySlugAsync("get-pwned");

        // Assert
        Assert.Equal("get-pwned", result.Slug);
        Assert.Equal("Room101", result.Title);
        Assert.Equal("reverse connection tcp exploit to get a shell", result.Description);
        Assert.Equal("Pwn", result.Category);
        Assert.Equal("Easy", result.Difficulty);
        Assert.Equal(18, result.Points);
    }

    [Fact]
    public async Task GetBySlugAsync_UnknownSlug_ThrowsNotFoundException()
    {
        // Arrange
        _roomRepository.GetPublishedBySlugAsync("does-not-exist").Returns((Room?)null);

        // Act + Assert
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.GetBySlugAsync("does-not-exist"));
    }

    [Fact]
    public async Task GetBySlugAsync_RoomWithStartingAccount_ReturnsTheAccount()
    {
        // Arrange
        var room = new Room
        {
            Slug = "shop",
            Title = "Shop",
            Description = "A shop",
            Image = "pwnlabs/shop:latest",
            ContainerPort = 8080,
            IsPublished = true,
            StartingUsername = "player",
            StartingPassword = "secret123"
        };
        _roomRepository.GetPublishedBySlugAsync("shop").Returns(room);

        // Act
        var result = await _sut.GetBySlugAsync("shop");

        // Assert
        Assert.Equal(new RoomAccountResponse("player", "secret123"), result.StartingAccount);
    }

    [Fact]
    public async Task GetBySlugAsync_ReturnsFlagTitlesAndHints_InOrder()
    {
        // Arrange
        var room = new Room
        {
            Slug = "shop",
            Title = "Shop",
            Description = "A shop",
            Image = "pwnlabs/shop:latest",
            ContainerPort = 8080,
            IsPublished = true
        };
        room.Flags =
        [
            new RoomFlag { RoomId = room.Id, Key = "server", Title = "Behind the counter", Hint = "Plain text.", Order = 1 },
            new RoomFlag { RoomId = room.Id, Key = "history", Title = "Old history", Hint = "The past.", Order = 0 }
        ];
        _roomRepository.GetPublishedBySlugAsync("shop").Returns(room);

        // Act
        var result = await _sut.GetBySlugAsync("shop");

        // Assert
        Assert.Equal(
            [new RoomFlagResponse("history", "Old history", "The past."), new RoomFlagResponse("server", "Behind the counter", "Plain text.")],
            result.Flags);
    }
}
