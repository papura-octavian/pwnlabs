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
    // A model takes its own size in the graphics memory, and some more for the conversation it reads.
    private const double ConversationShare = 1.15;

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
        var aiRooms = await rooms.CountAiRoomsAsync();
        var (memory, card) = await computer;

        return new ServerDetails(owner?.Id == teacherId, owner?.DisplayName, machine.MemoryMb, Math.Max(memory, machine.MemoryMb), machine.Processors, card,
            hardware.GetFreeDiskMb(machine.DataFolder), options.Value.MinFreeDiskMb, limits.MemoryMb, limits.StudentMb, desktopOptions.Value.UsualMemoryMb,
            labOptions.Value.MaxActiveLabsServer, desktopOptions.Value.Max, chosen.LabLimit, chosen.DesktopLimit, use, ToAi(await installed, aiRooms));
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
            DesktopLimit = request.DesktopLimit
        });
    }

    public async Task RemoveModelAsync(Guid teacherId, string name, CancellationToken ct)
    {
        await users.RequireOwnerAsync(teacherId);

        var installed = await models.GetAsync(ct) ?? throw new ConflictException("Ollama does not answer.");
        var model = installed.FirstOrDefault(m => m.Name == name) ?? throw new NotFoundException("This model is not on the server.");
        if (IsUsed(model)) throw new ConflictException("The rooms with an AI in them use this model.");
        await models.RemoveAsync(model.Name, ct);
    }

    private ServerAi? ToAi(List<InstalledModel>? installed, int aiRooms) => installed is null ? null : new ServerAi(labOptions.Value.AiModel, aiRooms,
        installed.OrderByDescending(IsUsed).ThenBy(m => m.Name)
            .Select(m => new ServerModel(m.Name, m.SizeMb, (long)(m.SizeMb * ConversationShare), IsUsed(m))).ToList());

    // For Ollama, "name" and "name:latest" are the same model.
    private bool IsUsed(InstalledModel model) => model.Name == labOptions.Value.AiModel || model.Name == labOptions.Value.AiModel + ":latest";
}
