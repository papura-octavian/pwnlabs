namespace Pwnlabs.Application.Desktops;

public class DesktopOptions
{
    // The most desktops at the same time that pwnlabs chooses by itself; 0 turns them off. How many really fit comes
    // from the memory of the server, and the owner can set another number on the Server page.
    public int Max { get; set; } = 100;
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
