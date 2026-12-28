using Microsoft.Extensions.Options;
using NSubstitute;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Application.Server;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Tests.Ai;

public class TeacherAiServiceTests
{
    private const string Company = "https://company.example/v1";
    private const string Typed = "sk-1234567890-4f2a";

    private readonly IAiRepository _repository = Substitute.For<IAiRepository>();
    private readonly IRoomRepository _rooms = Substitute.For<IRoomRepository>();
    private readonly IGroupRepository _groups = Substitute.For<IGroupRepository>();
    private readonly IAiProvider _provider = Substitute.For<IAiProvider>();
    private readonly IRoomJobQueue _queue = Substitute.For<IRoomJobQueue>();
    private readonly Guid _teacher = Guid.NewGuid();
    private readonly InstalledRoom _locks;
    private readonly InstalledRoom _honey;
    private readonly TeacherAiService _sut;
    private TeacherAiKey? _saved;

    public TeacherAiServiceTests()
    {
        (_locks, _honey) = (Installed("Locks"), Installed("Honey"));
        var web = Installed("Web");
        web.Room!.UsesAi = false;
        _rooms.GetInstalledAsync(_teacher).Returns([_locks, _honey, web]);
        _groups.GetByTeacherAsync(_teacher).Returns([]);
        _repository.GetKeyAsync(_teacher).Returns(_ => _saved);
        _repository.SaveKeyAsync(Arg.Do<TeacherAiKey>(key => _saved = key));
        _provider.GetModelsAsync(Arg.Any<AiSource>(), Arg.Any<CancellationToken>())
            .Returns([new InstalledModel("small", 0), new("big", 0), new("embed", 0, CanChat: false)]);
        _sut = new TeacherAiService(_repository, _rooms, _groups, _provider, AiParts.Box, _queue, Options.Create(new LabOptions { AiModel = "usual:9b" }));
    }

    [Fact]
    public async Task Check_ShowsTheModelsThatCanTalk_AndSavesNothing()
    {
        Assert.Equal(["big", "small"], (await _sut.CheckAsync(_teacher, new AiKeyRequest { Address = Company + "/", Key = $" {Typed}\n" }, default)).Models);
        await _provider.Received(1).GetModelsAsync(new AiSource(AiFormat.OpenAi, Company, Typed, OnInternet: true), Arg.Any<CancellationToken>());
        Assert.Null(_saved);
    }

    [Fact]
    public async Task Save_KeepsTheKeyLocked_AndTestsEveryAiRoom()
    {
        await SaveAsync();
        Assert.DoesNotContain("4f2a", _saved!.LockedKey);
        Assert.Equal((Company, "4f2a", "small", 40), (_saved.Address, _saved.KeyEnding, _saved.Model, _saved.AnswersEach));
        _queue.Received(1).Add(new ModelJob(_locks.Id));
        _queue.Received(1).Add(new ModelJob(_honey.Id));
        Assert.Equal((null, false, "small", true, ModelTestStatus.Running), (_locks.AiModel, _locks.AiWithKey, _locks.NextAiModel, _locks.NextAiWithKey, _locks.AiTest));

        var page = await _sut.GetAsync(_teacher);
        Assert.Equal(("company.example", "4f2a", true), (page.Key!.Host, page.Key.Ending, page.Key.Works));
        Assert.Equal([("Honey", "usual:9b", false, "Running"), ("Locks", "usual:9b", false, "Running")], page.Rooms.Select(r => (r.Title, r.Model, r.WithKey, r.Test!.Status)));
    }

    [Fact]
    public async Task Save_WhileRoomsAreTested_ChangesOnlyTheLimit()
    {
        await SaveAsync();
        await Assert.ThrowsAsync<ConflictException>(() => SaveAsync(model: "big"));
        await SaveAsync(key: null, answers: 60, test: false);
        Assert.Equal((60, "4f2a", ModelTestStatus.Running), (_saved!.AnswersEach, _saved.KeyEnding, _locks.AiTest));
    }

    [Fact]
    public async Task Save_AnotherModel_LeavesTheOldOneUntilItIsSolved()
    {
        await SaveAsync(test: false);
        Use(_locks, "small");
        Use(_honey, "big");
        await SaveAsync(key: null, model: "big");
        Assert.Equal(("small", true, "big"), (_locks.AiModel, _locks.AiWithKey, _locks.NextAiModel));
        Assert.Equal(ModelTestStatus.None, _honey.AiTest);
    }

    [Fact]
    public async Task Save_AnotherAddress_NeedsItsOwnKey_AndTheRoomsLeaveTheOldModel()
    {
        await SaveAsync(test: false);
        Use(_locks, "small");
        _provider.ClearReceivedCalls();
        await Assert.ThrowsAsync<ConflictException>(() => SaveAsync(address: "https://other.example/v1", key: null));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CheckAsync(_teacher, new AiKeyRequest { Address = "https://other.example/v1" }, default));
        await _provider.DidNotReceiveWithAnyArgs().GetModelsAsync(default!, default);

        await SaveAsync(address: "https://other.example/v1");
        Assert.Equal((null, false, "small", true), (_locks.AiModel, _locks.AiWithKey, _locks.NextAiModel, _locks.NextAiWithKey));
    }

    [Fact]
    public async Task Save_WhatDoesNotWork_IsRefused()
    {
        await Assert.ThrowsAsync<ConflictException>(() => SaveAsync(model: "embed"));
        await Assert.ThrowsAsync<ConflictException>(() => SaveAsync(key: "with a space"));
        await Assert.ThrowsAsync<ConflictException>(() => SaveAsync(address: "http://company.example"));
        Assert.Null(_saved);
    }

    [Fact]
    public async Task Remove_BringsTheRoomsBackToTheServer_AlsoDuringATest()
    {
        await SaveAsync();
        Use(_locks, "small");
        (_honey.AiModel, _honey.AiModelPassed) = ("other:4b", true);
        await _sut.RemoveAsync(_teacher);
        await _repository.Received(1).DeleteKeyAsync(_teacher);
        Assert.Equal((null, false, ModelTestStatus.None), (_locks.AiModel, _locks.AiWithKey, _locks.AiTest));
        Assert.Equal(("other:4b", null, ModelTestStatus.None), (_honey.AiModel, _honey.NextAiModel, _honey.AiTest));
    }

    [Fact]
    public async Task KeyOfAnotherInstallation_SaysThatItDoesNotWork()
    {
        _saved = new TeacherAiKey { TeacherId = _teacher, Address = Company, LockedKey = "x", KeyEnding = "4f2a", Model = "small" };
        Assert.False((await _sut.GetAsync(_teacher)).Key!.Works);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CheckAsync(_teacher, new AiKeyRequest { Address = Company }, default));
    }

    private Task SaveAsync(string address = Company, string? key = Typed, string model = "small", int answers = 40, bool test = true) =>
        _sut.SaveAsync(_teacher, new SaveAiKeyRequest { Address = address, Key = key, Model = model, AnswersEach = answers, TestRooms = test }, default);

    private static void Use(InstalledRoom room, string model) =>
        (room.AiModel, room.AiWithKey, room.AiModelPassed, room.NextAiModel, room.NextAiWithKey, room.AiTest) = (model, true, true, null, false, ModelTestStatus.None);

    private InstalledRoom Installed(string title)
    {
        var room = new Room { Slug = title.ToLowerInvariant(), Title = title, Description = "d", Image = "i", UsesAi = true };
        return new InstalledRoom { TeacherId = _teacher, RoomId = room.Id, Room = room };
    }
}
