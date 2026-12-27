namespace Pwnlabs.Domain.Entities;

/// <summary>The API key of one teacher: the AI rooms they choose then answer through it.</summary>
public class TeacherAiKey
{
    public const int UsualAnswers = 100;

    public required Guid TeacherId { get; set; }

    // Of an API that is compatible with OpenAI, for example "https://api.company.example/v1".
    public required string Address { get; set; }

    // Encrypted. The page shows only the ending.
    public required string LockedKey { get; set; }
    public required string KeyEnding { get; set; }
    public required string Model { get; set; }

    // The most answers one student gets in a session, unless the session has a number of its own.
    public int AnswersEach { get; set; } = UsualAnswers;
}

/// <summary>How many answers somebody got through the key of a teacher on one day.</summary>
public class AiUse
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required Guid TeacherId { get; set; }

    // The student, or the teacher who tries a room.
    public required Guid UserId { get; set; }

    // Null outside a session.
    public Guid? SessionId { get; set; }
    public required DateOnly Day { get; set; }
    public int Answers { get; set; }
}
