using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Auth;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Server;

public interface IServerService
{
    Task<ServerDetails> GetAsync(Guid teacherId, CancellationToken ct);
    Task SaveAsync(Guid teacherId, ServerSettingsRequest request);
    Task RemoveModelAsync(Guid teacherId, string name, CancellationToken ct);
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
            limits.LabsEach, heaviest, labOptions.Value.MaxActiveLabsServer, desktopOptions.Value.Max, chosen.LabLimit, chosen.DesktopLimit, use, ToAi(await installed, modelUse));
    }

    public async Task SaveAsync(Guid teacherId, ServerSettingsRequest request)
    {
        await users.RequireOwnerAsync(teacherId);

        var total = (await orchestrator.GetMachineAsync()).MemoryMb;
        if (request.MemoryMb > total) throw new ConflictException($"Docker has only {total} MB of memory for the labs.");

        await settings.SaveAsync(new ServerSettings
        {
            MemoryMb = request.MemoryMb,
            LabLimit = request.LabLimit,
            DesktopLimit = request.DesktopLimit,
            LabsEach = request.LabsEach
        });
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
