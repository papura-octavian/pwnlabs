using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Ai;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Server;

public interface IServerService
{
    Task<ServerDetails> GetAsync(Guid teacherId, CancellationToken ct);
    Task SaveAsync(Guid teacherId, ServerSettingsRequest request);
    Task RemoveModelAsync(Guid teacherId, string name, CancellationToken ct);

    /// <summary>Asks another computer which AI models it has. Saves nothing.</summary>
    Task<AiComputerFound> TryComputerAsync(Guid teacherId, AiComputerRequest request, CancellationToken ct);

    /// <summary>The AI rooms of all teachers get their answers from that computer.</summary>
    Task UseComputerAsync(Guid teacherId, AiComputerRequest request, CancellationToken ct);

    /// <summary>The models of this server answer again.</summary>
    Task UseThisServerAsync(Guid teacherId);
}

/// <summary>The Server page. Every teacher sees it; only the owner changes something, because it changes for everybody.</summary>
public class ServerService(
    IServerCapacity capacity,
    IServerSettingsRepository settings,
    IServerHardware hardware,
    IAiModels models,
    ILabOrchestrator orchestrator,
    IRoomRepository rooms,
    IUserRepository users,
    IAiProvider provider,
    ISecretBox box,
    IOptions<ServerOptions> options,
    IOptions<LabOptions> labOptions,
    IOptions<DesktopOptions> desktopOptions) : IServerService
{
    public async Task<ServerDetails> GetAsync(Guid teacherId, CancellationToken ct)
    {
        // Slow and independent of the database, so they run together.
        var computer = hardware.GetAsync();
        var installed = models.GetAsync(ct);

        var machine = await orchestrator.GetMachineAsync();
        var limits = await capacity.GetLimitsAsync();
        var chosen = await settings.GetAsync();
        var owner = await users.GetOwnerAsync();
        var use = await capacity.GetUseAsync();
        var modelUse = await GetModelUseAsync();
        var heaviest = (await rooms.GetHeaviestRoomsAsync(ServerSettingsRequest.MostLabsEach))
            .Select(r => new HeaviestRoom(r.OwnerId is null || r.OwnerId == teacherId ? r.Title : null, r.MemoryMb)).ToList();
        var (memory, card) = await computer;

        return new ServerDetails(owner?.Id == teacherId, owner?.DisplayName, machine.MemoryMb, Math.Max(memory, machine.MemoryMb), machine.Processors, card,
            hardware.GetFreeDiskMb(machine.DataFolder), options.Value.MinFreeDiskMb, limits.MemoryMb, limits.StudentMb, desktopOptions.Value.UsualMemoryMb,
            limits.LabsEach, heaviest, labOptions.Value.MaxActiveLabsServer, desktopOptions.Value.Max, chosen.LabLimit, chosen.DesktopLimit, use, ToAi(await installed, modelUse),
            chosen.AiAddress is { } address ? new AiComputer(address, AiAddress.HostOf(address)) : null);
    }

    public async Task SaveAsync(Guid teacherId, ServerSettingsRequest request)
    {
        await users.RequireOwnerAsync(teacherId);

        var total = (await orchestrator.GetMachineAsync()).MemoryMb;
        if (request.MemoryMb > total) throw new ConflictException($"Docker has only {total} MB of memory for the labs.");

        // The rest of the settings stays as it is.
        var saved = await settings.GetAsync();
        (saved.MemoryMb, saved.LabLimit, saved.DesktopLimit, saved.LabsEach) = (request.MemoryMb, request.LabLimit, request.DesktopLimit, request.LabsEach);
        await settings.SaveAsync(saved);
    }

    public async Task<AiComputerFound> TryComputerAsync(Guid teacherId, AiComputerRequest request, CancellationToken ct)
    {
        await users.RequireOwnerAsync(teacherId);
        var (source, models) = await FindAsync(request, ct);
        return new AiComputerFound(source.Format.ToString(), models);
    }

    public async Task UseComputerAsync(Guid teacherId, AiComputerRequest request, CancellationToken ct)
    {
        await users.RequireOwnerAsync(teacherId);
        var (source, _) = await FindAsync(request, ct);
        await SaveComputerAsync(source);
    }

    public async Task UseThisServerAsync(Guid teacherId)
    {
        await users.RequireOwnerAsync(teacherId);
        await SaveComputerAsync(null);
    }

    private async Task SaveComputerAsync(AiSource? source)
    {
        var saved = await settings.GetAsync();
        (saved.AiAddress, saved.AiFormat, saved.AiLockedKey) =
            (source?.Address, source?.Format ?? AiFormat.Ollama, source?.Key is { } key ? box.Lock(key, AiSecrets.Key) : null);
        await settings.SaveAsync(saved);
    }

    // The owner types only an address, so pwnlabs finds out which program answers there.
    private async Task<(AiSource Source, List<string> Models)> FindAsync(AiComputerRequest request, CancellationToken ct)
    {
        var address = AiAddress.ForComputer(request.Address);
        var key = string.IsNullOrWhiteSpace(request.Key) ? null : request.Key.Trim();
        AiSource[] possible = [new(AiFormat.Ollama, address, key, false), new(AiFormat.OpenAi, address, key, false), new(AiFormat.OpenAi, address + "/v1", key, false)];

        var keyWasRefused = false;
        var answers = await Task.WhenAll(possible.Select(async source =>
        {
            try
            {
                return (await provider.GetModelsAsync(source, ct)).Where(m => m.CanChat).Select(m => m.Name).Order().ToList();
            }
            catch (ConflictException ex)
            {
                keyWasRefused |= ex is AiKeyRefusedException;
                return null;
            }
        }));

        var found = Array.FindIndex(answers, a => a is not null);
        if (found >= 0) return (possible[found], answers[found]!);
        throw new ConflictException(keyWasRefused ? "This computer asks for a key, and does not accept this one."
            : "Nothing answers at this address. Check that Ollama runs there and accepts other computers, and that its firewall lets this server in.");
    }

    public async Task RemoveModelAsync(Guid teacherId, string name, CancellationToken ct)
    {
        await users.RequireOwnerAsync(teacherId);

        var installed = await models.GetAsync(ct) ?? throw new ConflictException("Ollama does not answer.");
        var model = installed.FirstOrDefault(m => m.Name == name) ?? throw new NotFoundException("This model is not on the server.");
        if ((await GetModelUseAsync()).Any(use => model.Is(use.Model!))) throw new ConflictException("A room uses this model.");
        await models.RemoveAsync(model.Name, ct);
    }

    // Every model by its name, also where the room leaves the choice to the configuration.
    private async Task<List<RoomModelUse>> GetModelUseAsync() => (await rooms.GetModelUseAsync())
        .Select(use => use with { Model = string.IsNullOrWhiteSpace(use.Model) ? labOptions.Value.AiModel : use.Model })
        .Where(use => use.Model != "").Distinct().ToList();

    private static ServerAi? ToAi(List<InstalledModel>? installed, List<RoomModelUse> used) => installed is null ? null : new ServerAi(
        installed.Select(m => new ServerModel(m.Name, m.SizeMb, InstalledModel.NeededMb(m.SizeMb), used.Count(use => m.Is(use.Model!))))
            .OrderByDescending(m => m.Rooms).ThenBy(m => m.Name).ToList(),
        used.Select(use => use.Model!).Distinct().Where(name => !installed.Any(m => m.Is(name))).Order().ToList());
}
