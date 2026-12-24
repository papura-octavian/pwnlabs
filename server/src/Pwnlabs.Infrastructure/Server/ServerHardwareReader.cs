using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Pwnlabs.Application.Server;

namespace Pwnlabs.Infrastructure.Server;

public class ServerHardwareReader(ILogger<ServerHardwareReader> logger) : IServerHardware
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    // Nobody changes the card of a computer that is on.
    private readonly Lazy<Task<GraphicsCard?>> _card = new(() => ReadCardAsync(logger));

    public async Task<ServerHardware> GetAsync() =>
        new(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024), await _card.Value);

    public long? GetFreeDiskMb(string dockerFolder)
    {
        try
        {
            var folder = OperatingSystem.IsWindows() ? DockerDesktopFolder() : dockerFolder;
            if (OperatingSystem.IsWindows()) folder = Path.GetPathRoot(folder);

            // Not there when Docker runs in a virtual machine (macOS): its own disk says nothing about the computer.
            if (string.IsNullOrEmpty(folder) || !OperatingSystem.IsWindows() && !Directory.Exists(folder)) return null;
            return new DriveInfo(folder).AvailableFreeSpace / (1024 * 1024);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            logger.LogWarning("The free disk space cannot be read: {Reason}", ex.Message);
            return null;
        }
    }

    // Docker Desktop keeps everything in one big file, which can be moved to another disk in its settings.
    private static string DockerDesktopFolder()
    {
        var settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Docker", "settings-store.json");
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(settings));
            if (json.RootElement.TryGetProperty("CustomWslDistroDir", out var moved) && moved.GetString() is { Length: > 0 } folder) return folder;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            // The usual place.
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }

    // The program comes with the NVIDIA driver, so without it there is no card a model could use.
    private static async Task<GraphicsCard?> ReadCardAsync(ILogger logger)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=name,memory.total --format=csv,noheader,nounits")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (process is null) return null;

            using var limit = new CancellationTokenSource(Patience);
            try
            {
                var output = await process.StandardOutput.ReadToEndAsync(limit.Token);
                await process.WaitForExitAsync(limit.Token);
                return process.ExitCode == 0 ? Parse(output) : null;
            }
            catch (OperationCanceledException)
            {
                process.Kill();
                return null;
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            logger.LogInformation("No NVIDIA card was found");
            return null;
        }
    }

    // One line for each card: "NVIDIA GeForce RTX 3060 Ti, 8192"
    public static GraphicsCard? Parse(string output)
    {
        var cards = new List<GraphicsCard>();
        foreach (var line in output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var comma = line.LastIndexOf(',');
            if (comma > 0 && long.TryParse(line[(comma + 1)..].Trim(), out var memory)) cards.Add(new GraphicsCard(line[..comma].Trim(), memory));
        }

        return cards.Count == 0 ? null : new GraphicsCard(string.Join(" and ", cards.Select(c => c.Name)), cards.Sum(c => c.MemoryMb));
    }
}
