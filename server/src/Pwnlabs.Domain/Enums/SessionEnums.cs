namespace Pwnlabs.Domain.Enums;

public enum SessionStatus
{
    Draft = 0,
    Open = 1,
    Paused = 2,
    Closed = 3
}

public enum SessionEventType
{
    LabStarted = 0,
    LabStopped = 1,
    WrongFlag = 2,
    FlagFound = 3,
    RoomCompleted = 4,

    // The student sent a flag that belongs to another student's lab.
    ForeignFlag = 5,
    DesktopStarted = 6,

    // The teacher opened the student's screen.
    ScreenWatched = 7,

    // In an exam, the student signed in while another device was signed in.
    OtherDevice = 8,

    // The student added time to the lab.
    TimeAdded = 9
}
