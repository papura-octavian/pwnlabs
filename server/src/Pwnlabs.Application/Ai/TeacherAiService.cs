using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Labs;
using Pwnlabs.Application.Rooms.Models;
using Pwnlabs.Application.Rooms.Teacher;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Ai;

/// <param name="LargestClass">Students in the largest group of this teacher, to show what a limit means.</param>
/// <param name="Key">Null while this teacher has none.</param>
public record TeacherAi(int LargestClass, SavedAiKey? Key, List<TeacherAiRoom> Rooms);

/// <param name="Works">False when the key cannot be read any more and has to be put in again.</param>
/// <param name="Ending">The last characters of the key.</param>
/// <param name="AnswersLately">In the last 30 days, the ones of tests too.</param>
public record SavedAiKey(string Address, string Host, string Ending, bool Works, string Model, int AnswersEach, int AnswersLately);

/// <param name="Model">The one new labs use.</param>
/// <param name="Test">When another model is tried in this room, or could not solve it.</param>
public record TeacherAiRoom(string Slug, string Title, string Model, bool WithKey, bool? Passed, ModelTest? Test);

public record AiKeyRequest
{
    [Required, StringLength(300)]
    public string Address { get; init; } = "";

    // Empty for the saved one, which is only ever sent to the address it was saved with.
    [StringLength(500)]
    public string? Key { get; init; }
}

public record SaveAiKeyRequest : AiKeyRequest
{
    public const int FewestAnswers = 1;
    public const int MostAnswers = 10_000;

    [Required, StringLength(100)]
    public string Model { get; init; } = "";

    [Range(FewestAnswers, MostAnswers)]
    public int AnswersEach { get; init; } = TeacherAiKey.UsualAnswers;

    // Try the model in the rooms that do not use it yet.
    public bool TestRooms { get; init; }
}

public record AiKeyModels(List<string> Models);

public interface ITeacherAiService
{
    Task<TeacherAi> GetAsync(Guid teacherId);

    /// <summary>The models a key can use. Saves nothing.</summary>
    Task<AiKeyModels> CheckAsync(Guid teacherId, AiKeyRequest request, CancellationToken ct);

    /// <summary>Saves the key. Each room of the store changes to its model only after it was solved with it.</summary>
    Task SaveAsync(Guid teacherId, SaveAiKeyRequest request, CancellationToken ct);

    /// <summary>Forgets the key. The rooms go back to the models of the server.</summary>
    Task RemoveAsync(Guid teacherId);

    /// <summary>All rooms go back to the models of the server, and the key stays.</summary>
    Task UseServerAsync(Guid teacherId);
}

/// <summary>The page "AI for your rooms": where the answers of the rooms of one teacher come from.</summary>
public class TeacherAiService(
    IAiRepository repository,
    IRoomRepository rooms,
    IGroupRepository groups,
    IAiProvider provider,
    ISecretBox box,
    IRoomJobQueue queue,
    IOptions<LabOptions> options) : ITeacherAiService
{
    private const int Lately = 30;

    public async Task<TeacherAi> GetAsync(Guid teacherId)
    {
        var key = await repository.GetKeyAsync(teacherId);
        var mine = await GetRoomsAsync(teacherId);
        var largest = (await groups.GetByTeacherAsync(teacherId)).Select(g => g.Students.Count).DefaultIfEmpty(0).Max();

        return new TeacherAi(largest, key is null ? null : new SavedAiKey(key.Address, AiAddress.HostOf(key.Address), key.KeyEnding,
                box.Open(key.LockedKey, AiSecrets.Key) is not null, key.Model, key.AnswersEach,
                await repository.CountSinceAsync(teacherId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1 - Lately))),
            mine.Select(i => new TeacherAiRoom(i.Room!.Slug, i.Room.Title, i.AiModel ?? options.Value.AiModelOf(i.Room), i.AiWithKey,
                i.AiModel is null ? null : i.AiModelPassed, ModelTest.Of(i))).ToList());
    }

    public async Task<AiKeyModels> CheckAsync(Guid teacherId, AiKeyRequest request, CancellationToken ct)
    {
        var address = AiAddress.ForCompany(request.Address);
        return new AiKeyModels(await GetModelsAsync(address, KeyFor(await repository.GetKeyAsync(teacherId), address, request.Key), ct));
    }

    public async Task SaveAsync(Guid teacherId, SaveAiKeyRequest request, CancellationToken ct)
    {
        var address = AiAddress.ForCompany(request.Address);
        var old = await repository.GetKeyAsync(teacherId);
        var key = KeyFor(old, address, request.Key);
        var mine = await GetRoomsAsync(teacherId);

        var isElsewhere = old is not null && old.Address != address;
        if ((isElsewhere || request.TestRooms) && mine.Any(i => i.AiTest == ModelTestStatus.Running)) throw new ConflictException("Wait until the rooms are tested.");

        if ((old?.Address != address || old.Model != request.Model || request.Key is { Length: > 0 }) && !(await GetModelsAsync(address, key, ct)).Contains(request.Model))
        {
            throw new ConflictException("This key cannot use that model. Check the key again.");
        }

        await repository.SaveKeyAsync(new TeacherAiKey
        {
            TeacherId = teacherId,
            Address = address,
            LockedKey = box.Lock(key, AiSecrets.Key),
            KeyEnding = key.Length >= 12 ? key[^4..] : "",
            Model = request.Model,
            AnswersEach = request.AnswersEach
        });

        // The models of the old address do not exist at the new one.
        foreach (var room in mine.Where(i => isElsewhere && i.AiWithKey)) RoomModelService.Use(room, null, passed: true);

        var untested = mine.Where(i => request.TestRooms && !(i.AiWithKey && i.AiModel == request.Model)).ToList();
        foreach (var room in untested) RoomModelService.StartTest(room, new ChosenModel(request.Model, WithKey: true));
        await rooms.SaveChangesAsync();
        foreach (var room in untested) queue.Add(new ModelJob(room.Id));
    }

    public async Task RemoveAsync(Guid teacherId)
    {
        await repository.DeleteKeyAsync(teacherId);
        await UseServerAsync(teacherId);
    }

    public async Task UseServerAsync(Guid teacherId)
    {
        foreach (var room in await GetRoomsAsync(teacherId))
        {
            // The worker looks again before it uses the model it tests, so a test that runs now changes nothing.
            if (room.AiWithKey) RoomModelService.Use(room, null, passed: true);
            else if (room.NextAiWithKey) RoomModelService.Forget(room);
        }

        await rooms.SaveChangesAsync();
    }

    private async Task<List<string>> GetModelsAsync(string address, string key, CancellationToken ct)
    {
        var models = (await provider.GetModelsAsync(new AiSource(AiFormat.OpenAi, address, key, OnInternet: true), ct))
            .Where(m => m is { CanChat: true, Name.Length: <= 100 }).Select(m => m.Name).Distinct().Order().ToList();
        return models.Count > 0 ? models : throw new ConflictException("The key works, but it cannot use any model there.");
    }

    private string KeyFor(TeacherAiKey? saved, string address, string? typed)
    {
        if (typed?.Trim() is { Length: > 0 } key)
        {
            return key.All(c => c is > ' ' and < (char)127) ? key : throw new ConflictException("This is not a key. Copy it again from your account there.");
        }

        if (saved?.Address != address) throw new ConflictException("Put the key of this address in too.");
        return box.Open(saved.LockedKey, AiSecrets.Key) ?? throw new ConflictException("pwnlabs cannot read this key any more. Put it in again.");
    }

    private async Task<List<InstalledRoom>> GetRoomsAsync(Guid teacherId) =>
        (await rooms.GetInstalledAsync(teacherId)).Where(i => i.Room is { UsesAi: true, Image: not "" }).OrderBy(i => i.Room!.Title).ToList();
}
