namespace Pwnlabs.Application.Rooms.Teacher;

public class TeacherRoomOptions
{
    // Building a room runs its Dockerfile on this server, with internet access. Turn this off
    // where teachers are not trusted with that.
    public bool Enabled { get; set; } = true;
    public int MaxRoomsPerTeacher { get; set; } = 20;
    public int MaxUploadMb { get; set; } = 50;
    public int MaxUnpackedMb { get; set; } = 200;
    public int BuildTimeoutMinutes { get; set; } = 10;
    public int BuildMemoryMb { get; set; } = 1024;

    // How long a room may take to answer its first request, and solve.py to finish.
    public int StartTimeoutSeconds { get; set; } = 30;
    public int SolverTimeoutSeconds { get; set; } = 300;

    // The same with an AI model that a teacher wants to try: a large one answers slowly.
    public int ModelTestTimeoutSeconds { get; set; } = 900;

    // Image that solve.py runs in.
    public string SolverBaseImage { get; set; } = "pwnlabs/solver-base:latest";
    public string TemplatePath { get; set; } = "";
}

public class RoomStoreOptions
{
    // The list of rooms ready to install: a file on this server or an https address. The packages
    // are next to it. Empty: this server has no store.
    public string Index { get; set; } = "";

    // How old a list from the web may be before it is read again.
    public int RefreshMinutes { get; set; } = 60;
}
