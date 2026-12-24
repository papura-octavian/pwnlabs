namespace Pwnlabs.Application.Desktops;

public class DesktopOptions
{
    // Desktops at the same time on this server; 0 turns them off. Count 1 to 2 GB of memory for each.
    public int Max { get; set; } = 6;
    public int MemoryMb { get; set; } = 2048;
    // For the estimate a teacher sees: measured with Firefox, a terminal and VS Code open. Without VS Code it is about 400.
    public int UsualMemoryMb { get; set; } = 1300;
    public double CpuLimit { get; set; } = 2;

    // Space for the student's files. It is part of the memory above.
    public int HomeMb { get; set; } = 768;

    // A desktop nobody looks at stops after this long, so another student can have the place.
    public int IdleMinutes { get; set; } = 15;
    public string Image { get; set; } = "pwnlabs/kali-desktop:latest";
}
