namespace Pwnlabs.Domain.Enums;

public enum RoomBuildStatus
{
    Ready = 0,
    Building = 1,
    Failed = 2
}

/// <summary>What proves that a teacher's room can be solved.</summary>
public enum RoomVerification
{
    NotTested = 0,

    // The teacher found every flag of a running copy.
    Manual = 1,

    // solve.py found the flags of two copies, each with its own flags.
    Automatic = 2
}

/// <summary>The test of an AI model a teacher chose for a room.</summary>
public enum ModelTestStatus
{
    None = 0,
    Running = 1,
    Failed = 2
}
