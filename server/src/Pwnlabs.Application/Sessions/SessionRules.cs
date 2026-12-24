using Pwnlabs.Application.Common.Exceptions;
using Pwnlabs.Domain.Entities;
using Pwnlabs.Domain.Enums;

namespace Pwnlabs.Application.Sessions;

public static class SessionRules
{
    /// <summary>When the session ends for this student, with the time given to them or taken from them.</summary>
    public static DateTime? EndFor(Session session, Guid studentId) =>
        session.EndsAt?.AddMinutes(session.Extensions.FirstOrDefault(e => e.StudentId == studentId)?.Minutes ?? 0);

    /// <summary>When the last student's time is over. Time taken from one student does not end it for the others.</summary>
    public static DateTime? LastEnd(Session session) =>
        session.EndsAt?.AddMinutes(session.Extensions.Select(e => e.Minutes).Append(0).Max());

    /// <summary>Refuses to start a lab or take a flag outside the time of the session.</summary>
    public static void EnsureCanWork(Session session, Guid studentId, DateTime now)
    {
        if (session.Status == SessionStatus.Paused)
        {
            throw new ConflictException("The session is paused. Wait for your teacher to continue it.");
        }

        if (session.Status != SessionStatus.Open || EndFor(session, studentId) <= now)
        {
            throw new ConflictException("The session is over.");
        }
    }
}
