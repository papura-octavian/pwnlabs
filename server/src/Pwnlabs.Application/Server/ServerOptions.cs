namespace Pwnlabs.Application.Server;

public class ServerOptions
{
    // Until the owner chooses, the labs may use all the memory without this share, and without less than this much.
    // The rest is for the computer itself, the database and pwnlabs.
    public double KeptMemoryShare { get; set; } = 0.125;
    public int MinKeptMemoryMb { get; set; } = 2048;
}
