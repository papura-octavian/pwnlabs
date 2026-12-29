using Pwnlabs.Application.Rooms.Catalog;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Rooms;

public class RoomManifestsTests
{
    private static readonly RoomManifest Manifest = new("test-room", "Test Room", "A room used by the tests.", RoomCategory.Web,
        RoomDifficulty.Easy, 20, "pwnlabs/test-room:latest", 8080, true, [new RoomFlagManifest("main", "Main flag", "Look around.")]);

    private static readonly IReadOnlyList<RoomFlagManifest> ThreeFlags =
    [
        new("history", "Old history", "Check the past."),
        new("server", "Behind the counter", "Plain text."),
        new("premium", "Members only", "Become one.")
    ];

    [Fact]
    public void CreateRoom_CopiesEverything()
    {
        var room = RoomManifests.CreateRoom(Manifest with
        {
            NeedsKali = true, UsesAi = true, Players = 2, Topic = "SQL injection", UsualMemoryMb = 29, Version = 3, AiModel = "qwen3.5:9b", Ports = [22, 8080], NeedsRoot = true,
            StartingAccount = new RoomAccount("player", "secret123")
        });

        Assert.Equal(("test-room", "Test Room", "pwnlabs/test-room:latest", 8080, true), (room.Slug, room.Title, room.Image, room.ContainerPort, room.IsPublished));
        Assert.Equal((RoomCategory.Web, RoomDifficulty.Easy, 20, "SQL injection"), (room.Category, room.Difficulty, room.Points, room.Topic));
        Assert.Equal((true, true, 2, 29, 3), (room.NeedsKali, room.UsesAi, room.Players, room.UsualMemoryMb, room.Version));
        Assert.Equal("qwen3.5:9b", room.AiModel);
        Assert.Equal([22, 8080], room.Ports);
        Assert.True(room.NeedsRoot);
        Assert.Equal(("player", "secret123"), (room.StartingUsername, room.StartingPassword));
    }

    [Theory]
    [InlineData(false, "Look around.", true)]
    [InlineData(false, "", false)]
    [InlineData(true, "", true)]
    [InlineData(true, null, true)]
    [InlineData(true, "Look around.", false)] // a room that hides its flags gives no hints
    public void Validate_HiddenFlags_HaveATitleAndNoHint(bool hidden, string? hint, bool valid)
    {
        var manifest = Manifest with { HiddenFlags = hidden, Flags = [new("main", "Main flag", hint!)] };
        Assert.Equal(valid, Record.Exception(() => RoomManifests.Validate(manifest)) is null);
        Assert.NotNull(Record.Exception(() => RoomManifests.Validate(manifest with { Flags = [new("main", "", hint!)] })));
    }

    [Fact]
    public void CreateRoom_HiddenFlags_StoresAnEmptyHint()
    {
        var room = RoomManifests.CreateRoom(Manifest with { HiddenFlags = true, Flags = [new("main", "Main flag", null!)] });
        Assert.True(room.HiddenFlags);
        Assert.Equal("", room.Flags[0].Hint);
    }

    [Theory]
    [InlineData(new[] { 21, 22, 8080 }, 1, true)]
    [InlineData(new[] { 21, 22 }, 1, false)] // not the port the room answers on
    [InlineData(new[] { 22, 22, 8080 }, 1, false)]
    [InlineData(new[] { 0, 8080 }, 1, false)]
    [InlineData(new[] { 22, 8080 }, 2, false)]
    public void Validate_ChecksThePorts(int[] ports, int players, bool valid)
    {
        var error = Record.Exception(() => RoomManifests.Validate(Manifest with { Ports = ports, Players = players, NeedsKali = true }));
        Assert.Equal(valid, error is null);
    }

    [Fact]
    public void CreateRoom_KeepsTheOrderOfTheFlags()
    {
        var room = RoomManifests.CreateRoom(Manifest with { Flags = ThreeFlags });
        Assert.Equal([("history", 0), ("server", 1), ("premium", 2)], room.Flags.Select(f => (f.Key, f.Order)));
        Assert.All(room.Flags, f => Assert.Equal(room.Id, f.RoomId));
    }

    [Fact]
    public void Apply_ChangesTheRoomButNotItsIdAndSlug()
    {
        var room = RoomManifests.CreateRoom(Manifest);
        var id = room.Id;
        RoomManifests.Apply(room, Manifest with { Slug = "other", Title = "New Title", Points = 50 });
        Assert.Equal((id, "test-room", "New Title", 50), (room.Id, room.Slug, room.Title, room.Points));
    }

    [Fact]
    public void Apply_ARenamedFlag_KeepsItsRow()
    {
        var room = RoomManifests.CreateRoom(Manifest);
        var id = room.Flags[0].Id;
        RoomManifests.Apply(room, Manifest with { Flags = [new("extra", "Extra", "More."), new("main", "Renamed", "New hint.")] });

        Assert.Equal(["extra", "main"], room.Flags.Select(f => f.Key));
        Assert.Equal((id, "Renamed", "New hint.", 1), (room.Flags[1].Id, room.Flags[1].Title, room.Flags[1].Hint, room.Flags[1].Order));
    }

    [Fact]
    public void Apply_RemovesTheFlagsTheRoomNoLongerHas()
    {
        var room = RoomManifests.CreateRoom(Manifest with { Flags = ThreeFlags });
        RoomManifests.Apply(room, Manifest with { Flags = [ThreeFlags[0], ThreeFlags[2]] });
        Assert.Equal([("history", 0), ("premium", 1)], room.Flags.Select(f => (f.Key, f.Order)));
    }

    [Fact]
    public void CreateRoom_CopiesAChainOfMachinesWithTheirFlags()
    {
        var manifest = Manifest with { Companions = [new("web", "i"), new("db", "i", "web", ["main"], 256)] };
        RoomManifests.Validate(manifest);
        var db = RoomManifests.CreateRoom(manifest).Companions[1];
        Assert.Equal(("db", "web", 256), (db.Name, db.Behind, db.MemoryMb));
        Assert.Equal(["main"], db.Flags);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("SQL injection, XSS")]
    [InlineData("A topic that goes on and on, far past forty letters")]
    public void Validate_TopicThatIsNotAShortName(string topic) => Refused(Manifest with { Topic = topic });

    [Theory]
    [InlineData(0)]
    [InlineData(70000)]
    public void Validate_PortOutOfRange(int port) => Refused(Manifest with { ContainerPort = port });

    [Fact]
    public void Validate_ValuesThatMakeNoSense()
    {
        Refused(Manifest with { Image = " " });
        Refused(Manifest with { UsualMemoryMb = 0 });
        Refused(Manifest with { Version = 0 });
        Refused(Manifest with { Players = 3 });
        Refused(Manifest with { AiModel = "qwen3.5:9b" }); // a room without an AI
        Refused(Manifest with { UsesAi = true, AiModel = "two words" });
        Refused(Manifest with { StartingAccount = new RoomAccount("player", "") });
    }

    [Theory]
    [InlineData("")]
    [InlineData("Main")]
    [InlineData("has space")]
    [InlineData("1st")]
    [InlineData("with-dash")]
    [InlineData("a_key_that_is_much_longer_than_32_chars")]
    public void Validate_FlagKeyThatCannotBeAVariable(string key) => Refused(Manifest with { Flags = [new(key, "Title", "Hint.")] });

    [Fact]
    public void Validate_FlagsThatAreMissingOrDouble()
    {
        Refused(Manifest with { Flags = [] });
        Refused(Manifest with { Flags = [new("main", " ", "Hint.")] });
        Assert.Contains("main", Refused(Manifest with { Flags = [new("main", "One", "Hint."), new("main", "Two", "Hint.")] }));
    }

    [Theory]
    [InlineData("nobody", null)]
    [InlineData("db", null)]
    [InlineData(null, "no_such_flag")]
    public void Validate_MachineOutOfReachOrWithAnUnknownFlag(string? behind, string? flag) =>
        Refused(Manifest with { Companions = [new("db", "i", behind, flag is null ? null : [flag])] });

    [Theory]
    [InlineData("Not A Host", "pwnlabs/code-runner:latest")]
    [InlineData("target", "")]
    public void Validate_CompanionWithoutANameOrImage(string name, string image) => Refused(Manifest with { Companions = [new(name, image)] });

    private static string Refused(RoomManifest manifest) => Assert.Throws<InvalidOperationException>(() => RoomManifests.Validate(manifest)).Message;
}
