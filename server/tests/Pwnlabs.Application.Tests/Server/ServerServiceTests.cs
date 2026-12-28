using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Server;
using Pwnlabs.Application.Tests.Ai;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Server;

public class ServerServiceTests
{
    private readonly IServerSettingsRepository _settings = Substitute.For<IServerSettingsRepository>();
    private readonly IServerHardware _hardware = Substitute.For<IServerHardware>();
    private readonly IAiModels _models = Substitute.For<IAiModels>();
    private readonly ILabOrchestrator _orchestrator = Substitute.For<ILabOrchestrator>();
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly IAiProvider _provider = Substitute.For<IAiProvider>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly User _owner = new() { Username = "maria", NormalizedUsername = "maria", PasswordHash = "h", FullName = "Maria Ionescu", IsOwner = true };
    private readonly ServerService _sut;

    public ServerServiceTests()
    {
        _users.GetOwnerAsync().Returns(_owner);
        _settings.GetAsync().Returns(new ServerSettings());
        _orchestrator.GetMachineAsync().Returns(new LabMachine(16_000, 24, "/var/lib/docker"));
        _hardware.GetAsync().Returns(new ServerHardware(32_000, new GraphicsCard("NVIDIA GeForce RTX 3060 Ti", 8192)));
        _models.GetAsync(Arg.Any<CancellationToken>()).Returns([new InstalledModel("other:27b", 17_000), new InstalledModel("used:9b", 6000)]);
        _rooms.GetHeaviestRoomsAsync(Arg.Any<int>()).Returns([]);
        _rooms.GetModelUseAsync().Returns([new RoomModelUse("locks", null), new RoomModelUse("tower", "used:9b"), new RoomModelUse("harbour", "missing:4b")]);
        _sut = new ServerService(Capacity.Of(), _settings, _hardware, _models, _orchestrator, _rooms, _users, _provider, AiParts.Box, Options.Create(new ServerOptions()),
            Options.Create(new LabOptions { AiModel = "used:9b" }), Options.Create(new DesktopOptions()));
    }

    [Fact]
    public async Task Get_AnotherTeacher_SeesWhoTheOwnerIs()
    {
        var page = await _sut.GetAsync(Guid.NewGuid(), default);
        Assert.Equal((false, "Maria Ionescu"), (page.IsOwner, page.OwnerName));
        Assert.True((await _sut.GetAsync(_owner.Id, default)).IsOwner);
    }

    [Fact]
    public async Task Get_OllamaDoesNotAnswer_StillShowsTheRest()
    {
        _models.GetAsync(Arg.Any<CancellationToken>()).Returns((List<InstalledModel>?)null);
        var page = await _sut.GetAsync(_owner.Id, default);
        Assert.Null(page.Ai);
        Assert.Equal((16_000, 32_000), (page.TotalMemoryMb, page.ComputerMemoryMb));
    }

    [Fact]
    public async Task Get_SaysHowManyRoomsUseAModel_AndWhichIsMissing()
    {
        var ai = (await _sut.GetAsync(_owner.Id, default)).Ai!;
        Assert.Equal([("used:9b", 2), ("other:27b", 0)], ai.Models.Select(m => (m.Name, m.Rooms)));
        Assert.Equal(["missing:4b"], ai.Missing);
    }

    [Fact]
    public async Task Change_AnotherTeacher_IsRefused()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.SaveAsync(Guid.NewGuid(), new ServerSettingsRequest { MemoryMb = 2048 }));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.RemoveModelAsync(Guid.NewGuid(), "other:27b", default));
        await _settings.DidNotReceive().SaveAsync(Arg.Any<ServerSettings>());
        await _models.DidNotReceive().RemoveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Save_MoreThanDockerHas_IsRefused()
    {
        await _sut.SaveAsync(_owner.Id, new ServerSettingsRequest { MemoryMb = 16_000 });
        await Assert.ThrowsAsync<ConflictException>(() => _sut.SaveAsync(_owner.Id, new ServerSettingsRequest { MemoryMb = 16_001 }));
        await _settings.Received(1).SaveAsync(Arg.Is<ServerSettings>(s => s.MemoryMb == 16_000 && s.LabLimit == null));
    }

    [Fact]
    public async Task Save_KeepsHowManyLabsAStudentMayOpen()
    {
        await _sut.SaveAsync(_owner.Id, new ServerSettingsRequest { MemoryMb = 2048, LabsEach = 3 });
        await _settings.Received(1).SaveAsync(Arg.Is<ServerSettings>(s => s.LabsEach == 3));
    }

    [Fact]
    public async Task Get_NamesTheHeaviestRooms_ButNotTheOnesOfAnotherTeacher()
    {
        _rooms.GetHeaviestRoomsAsync(Arg.Any<int>()).Returns([new HeavyRoom("Exam", 200, Guid.NewGuid()), new HeavyRoom("Guestbook", 171, null), new HeavyRoom("Mine", 90, _owner.Id)]);
        var page = await _sut.GetAsync(_owner.Id, default);
        Assert.Equal([(null, 200), ("Guestbook", 171), ("Mine", 90)], page.HeaviestRooms.Select(r => (r.Title, r.MemoryMb)));
    }

    [Fact]
    public async Task Save_KeepsTheComputerOfTheModels()
    {
        _settings.GetAsync().Returns(new ServerSettings { AiAddress = "http://big-pc:11434", AiLockedKey = "x" });
        await _sut.SaveAsync(_owner.Id, new ServerSettingsRequest { MemoryMb = 2048 });
        await _settings.Received(1).SaveAsync(Arg.Is<ServerSettings>(s => s.AiAddress == "http://big-pc:11434" && s.AiLockedKey == "x" && s.MemoryMb == 2048));
        Assert.Equal(new AiComputer("http://big-pc:11434", "big-pc"), (await _sut.GetAsync(_owner.Id, default)).AiComputer);
    }

    [Fact]
    public async Task Computer_IsRecognizedByWhatItAnswers()
    {
        GivenComputer(new AiSource(AiFormat.OpenAi, "http://big-pc:1234/v1", "k", false), "b", "a");
        var typed = new AiComputerRequest { Address = "http://big-pc:1234/", Key = " k " };
        var found = await _sut.TryComputerAsync(_owner.Id, typed, default);
        Assert.Equal("OpenAi", found.Program);
        Assert.Equal(["a", "b"], found.Models);
        await _settings.DidNotReceive().SaveAsync(Arg.Any<ServerSettings>());

        ServerSettings? saved = null;
        await _settings.SaveAsync(Arg.Do<ServerSettings>(s => saved = s));
        await _sut.UseComputerAsync(_owner.Id, typed, default);
        Assert.Equal(("http://big-pc:1234/v1", AiFormat.OpenAi, "k"), (saved!.AiAddress, saved.AiFormat, AiParts.Box.Open(saved.AiLockedKey!, AiSecrets.Key)));

        await _sut.UseThisServerAsync(_owner.Id);
        Assert.Equal((null, null), (saved.AiAddress, saved.AiLockedKey));
    }

    [Fact]
    public async Task Computer_ThatDoesNotAnswer_IsNotSaved()
    {
        GivenComputer(new AiSource(AiFormat.Ollama, "nowhere", null, false));
        var typed = new AiComputerRequest { Address = "http://big-pc:11434" };
        Assert.Contains("firewall", (await Assert.ThrowsAsync<ConflictException>(() => _sut.UseComputerAsync(_owner.Id, typed, default))).Message);

        _provider.GetModelsAsync(Arg.Is<AiSource>(s => s.Address.EndsWith("/v1")), Arg.Any<CancellationToken>()).ThrowsAsync(new AiKeyRefusedException("no"));
        Assert.Contains("asks for a key", (await Assert.ThrowsAsync<ConflictException>(() => _sut.TryComputerAsync(_owner.Id, typed, default))).Message);
        await _settings.DidNotReceive().SaveAsync(Arg.Any<ServerSettings>());
    }

    [Fact]
    public async Task Computer_IsTheChoiceOfTheOwner()
    {
        var typed = new AiComputerRequest { Address = "http://big-pc:11434" };
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.TryComputerAsync(Guid.NewGuid(), typed, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.UseComputerAsync(Guid.NewGuid(), typed, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.UseThisServerAsync(Guid.NewGuid()));
        await _provider.DidNotReceiveWithAnyArgs().GetModelsAsync(default!, default);
    }

    // Only this one answers; everything else at the address does not.
    private void GivenComputer(AiSource answers, params string[] models)
    {
        _provider.GetModelsAsync(Arg.Is<AiSource>(s => s != answers), Arg.Any<CancellationToken>()).ThrowsAsync(new ConflictException("Nothing answers"));
        _provider.GetModelsAsync(answers, Arg.Any<CancellationToken>()).Returns(models.Select(m => new InstalledModel(m, 0)).ToList());
    }

    [Fact]
    public async Task RemoveModel_OnlyOneThatNoRoomUses()
    {
        await Assert.ThrowsAsync<ConflictException>(() => _sut.RemoveModelAsync(_owner.Id, "used:9b", default));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.RemoveModelAsync(_owner.Id, "nowhere", default));
        await _sut.RemoveModelAsync(_owner.Id, "other:27b", default);
        await _models.Received(1).RemoveAsync("other:27b", Arg.Any<CancellationToken>());
    }
}
