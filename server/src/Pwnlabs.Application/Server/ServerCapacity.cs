using Microsoft.Extensions.Options;
using Pwnlabs.Application.Abstractions;
using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Application.Desktops;
using Pwnlabs.Application.Labs;
using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Server;

/// <param name="TotalMb">All the memory (RAM) Docker can give.</param>
/// <param name="MemoryMb">The part of it the labs and the desktops may use together.</param>
/// <param name="StudentMb">What one student needs in the heaviest room of this server.</param>
/// <param name="LabLimit">Labs at the same time.</param>
/// <param name="DesktopLimit">Kali desktops at the same time.</param>
public record ServerLimits(long TotalMb, long MemoryMb, int StudentMb, int LabLimit, int DesktopLimit);

/// <param name="MemoryMb">What the running labs and desktops usually take, not a measurement.</param>
public record ServerUse(int Labs, int Desktops, long MemoryMb);

public interface IServerSettingsRepository
{
    Task<ServerSettings> GetAsync();
    Task SaveAsync(ServerSettings settings);
}

public interface IServerCapacity
{
    Task<ServerLimits> GetLimitsAsync();
    Task<ServerUse> GetUseAsync();

    /// <summary>Refuses something new when the disk is almost full: Docker, the database and the labs all stop on a full disk.</summary>
    /// <param name="comingMb">How much the new thing takes, when that is known.</param>
    Task CheckDiskAsync(long comingMb = 0);
}

/// <summary>How much this server can carry: the limits come from its memory, unless the owner set them.</summary>
public class ServerCapacity(
    IServerSettingsRepository settings,
    ILabOrchestrator orchestrator,
    IServerHardware hardware,
    IRoomRepository rooms,
    ILabRepository labs,
    IDesktopRepository desktops,
    IOptions<ServerOptions> options,
    IOptions<LabOptions> labOptions,
    IOptions<DesktopOptions> desktopOptions) : IServerCapacity
{
    public async Task<ServerLimits> GetLimitsAsync()
    {
        var chosen = await settings.GetAsync();
        var total = (await orchestrator.GetMachineAsync()).MemoryMb;
        var student = Math.Max(1, await rooms.GetHeaviestMemoryMbAsync() ?? labOptions.Value.MemoryLimitMb);

        // The memory of the machine can get smaller after the owner chose.
        var memory = Math.Min(total, chosen.MemoryMb ?? Suggest(total));
        var labLimit = chosen.LabLimit ?? (int)Math.Clamp(memory / student, 1, Math.Max(1, labOptions.Value.MaxActiveLabsServer));

        var most = desktopOptions.Value.Max;
        var fit = memory / (student + desktopOptions.Value.UsualMemoryMb);
        var desktopLimit = most == 0 ? 0 : chosen.DesktopLimit ?? (int)Math.Min(fit, Math.Min(labLimit, most));

        return new ServerLimits(total, memory, student, labLimit, desktopLimit);
    }

    public async Task<ServerUse> GetUseAsync()
    {
        var running = await labs.GetRunningRoomsAsync();
        var screens = await desktops.CountAsync();
        return new ServerUse(running.Count, screens,
            running.Sum(r => (long)labOptions.Value.UsualStudentMemoryMb(r)) + (long)screens * desktopOptions.Value.UsualMemoryMb);
    }

    public async Task CheckDiskAsync(long comingMb = 0)
    {
        if (hardware.GetFreeDiskMb((await orchestrator.GetMachineAsync()).DataFolder) is not { } free) return;
        if (comingMb > 0 && free - comingMb < options.Value.MinFreeDiskMb)
        {
            throw new ConflictException($"The disk of the server has only {free / 1024.0:0.0} GB free. This needs {comingMb / 1024.0:0.0} GB, and {options.Value.MinFreeDiskMb / 1024.0:0.#} GB must stay free.");
        }

        if (free < options.Value.MinFreeDiskMb)
        {
            throw new ConflictException($"The disk of the server has only {free / 1024.0:0.0} GB free. A new room needs at least {options.Value.MinFreeDiskMb / 1024.0:0.#} GB.");
        }
    }

    // In whole GB, because that is how the owner sees and moves it.
    private long Suggest(long total)
    {
        var kept = Math.Max(options.Value.MinKeptMemoryMb, (long)(total * options.Value.KeptMemoryShare));
        var left = Math.Max(total - kept, total / 2);
        return left < 1024 ? left : left / 1024 * 1024;
    }
}
