using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Models;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Tests.Rooms;

public class RoomModelsTests
{
    private readonly IAiModels _ollama = Substitute.For<IAiModels>();
    private readonly IServerCapacity _capacity = Substitute.For<IServerCapacity>();
    private readonly LabOptions _options = new() { AiBaseUrl = "http://ollama:11434", AiModel = "usual:9b", AiModels = [new() { Name = "small:4b", SizeMb = 3000 }] };

    [Fact]
    public async Task Bring_ModelOnTheServer_DownloadsNothing()
    {
        GivenOnTheServer("usual:9b", "other:latest");
        Assert.Contains("usual:9b is on the server", await BringAsync(RoomWith(null)));
        Assert.Contains("other is on the server", await BringAsync(RoomWith("other")));
        await _ollama.DidNotReceive().PullAsync(Arg.Any<string>(), Arg.Any<Func<long, long, Task>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bring_ModelThatIsMissing_IsDownloaded()
    {
        GivenOnTheServer("usual:9b");
        Assert.Equal("Downloaded the AI model big:27b.", await BringAsync(RoomWith("big:27b")));
        await _ollama.Received(1).PullAsync("big:27b", Arg.Any<Func<long, long, Task>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bring_NoOllama_LetsTheRoomBeInstalled()
    {
        _ollama.GetAsync(Arg.Any<CancellationToken>()).Returns((List<InstalledModel>?)null);
        Assert.Contains("Ollama does not answer", await BringAsync(RoomWith("big:27b")));

        _options.AiBaseUrl = "";
        Assert.Contains("no AI model configured", await BringAsync(RoomWith("big:27b")));
    }

    [Fact]
    public async Task Bring_FromAnotherComputer_DownloadsNothing()
    {
        GivenOnTheServer("usual:9b");
        _ollama.AreElsewhereAsync().Returns(true);
        _options.AiBaseUrl = "";
        Assert.Contains("usual:9b is on the server", await BringAsync(RoomWith(null)));
        Assert.Contains("does not have big:27b", await BringAsync(RoomWith("big:27b")));
        await _ollama.DidNotReceiveWithAnyArgs().PullAsync(default!, default!, default);
    }

    [Fact]
    public async Task Bring_UploadedRoom_GetsOnlyTheModelsOfTheSettings()
    {
        GivenOnTheServer("usual:9b");
        await Assert.ThrowsAsync<ConflictException>(() => BringAsync(RoomWith("huge:400b", uploaded: true)));
        Assert.Contains("usual:9b is on the server", await BringAsync(RoomWith("usual:9b", uploaded: true)));
        Assert.Contains("Downloaded", await BringAsync(RoomWith("small:4b", uploaded: true)));
    }

    [Fact]
    public async Task Download_ModelLargerThanTheDisk_StopsWhenItsSizeIsKnown()
    {
        _capacity.CheckDiskAsync(17_000).Returns(Task.FromException(new ConflictException("The disk is almost full.")));
        _ollama.PullAsync("big:27b", Arg.Any<Func<long, long, Task>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<long, long, Task>>()(0, 17_000));

        await Assert.ThrowsAsync<ConflictException>(() => Create().DownloadAsync("big:27b", _ => Task.CompletedTask, default));
        await Create().DownloadAsync("small:4b", _ => Task.CompletedTask, default);
        await _capacity.Received(1).CheckDiskAsync(3000);
    }

    private RoomModels Create() => new(_ollama, _capacity, Options.Create(_options));


    private Task<string> BringAsync(Room room) => Create().BringAsync(room, _ => Task.CompletedTask, default);

    private void GivenOnTheServer(params string[] names) =>
        _ollama.GetAsync(Arg.Any<CancellationToken>()).Returns(names.Select(name => new InstalledModel(name, 1)).ToList());

    private static Room RoomWith(string? model, bool uploaded = false) => new()
    {
        Slug = "r", Title = "R", Description = "d", Image = "i", UsesAi = true, AiModel = model, OwnerId = uploaded ? Guid.NewGuid() : null
    };
}
