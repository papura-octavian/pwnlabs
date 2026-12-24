namespace Pwnlabs.Application.Server;

public class ServerOptions
{
    // Until the owner chooses, the labs may use all the memory without this share, and without less than this much.
    // The rest is for the computer itself, the database and pwnlabs.
    public double KeptMemoryShare { get; set; } = 0.125;
    public int MinKeptMemoryMb { get; set; } = 2048;

    // No room is installed when the disk has less free space than this.
    public int MinFreeDiskMb { get; set; } = 5120;

    // How long an invitation of a teacher works.
    public int InvitationDays { get; set; } = 7;

    // Where the users open pwnlabs. Only for the link that creates the owner, which is shown before anybody opened a page.
    public string PublicUrl { get; set; } = "https://localhost:4200";
}
