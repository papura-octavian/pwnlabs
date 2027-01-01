using Pwnlabs.Domain.Entities;

namespace Pwnlabs.Application.Labs;

/// <summary>How much longer a lab may run. It never outlives the session of its student.</summary>
public static class LabTime
{
    // The database keeps microseconds, so two equal moments may differ by less than that.
    private static readonly TimeSpan Rounding = TimeSpan.FromSeconds(1);

    /// <summary>When the lab stops if nothing cuts it short: its own time or the end of the session, whichever is first.</summary>
    public static DateTime FullEnd(LabInstance lab, DateTime? sessionEnd) =>
        sessionEnd < lab.LifetimeEndsAt ? sessionEnd.Value : lab.LifetimeEndsAt;

    /// <summary>The last flag was found, so the lab stops soon and frees its place.</summary>
    public static bool StopsEarly(LabInstance lab, DateTime? sessionEnd) => lab.ExpiresAt < FullEnd(lab, sessionEnd) - Rounding;

    /// <summary>The whole minutes the lab would really get. 0: it already runs until the session ends.</summary>
    public static int MinutesToGet(LabInstance lab, DateTime? sessionEnd, int minutes) => sessionEnd is { } end
        ? Math.Clamp((int)(end - lab.ExpiresAt + Rounding).TotalMinutes, 0, minutes)
        : minutes;

    public static void Add(LabInstance lab, DateTime? sessionEnd, int minutes)
    {
        // The full time is kept also when the session ends sooner: if the session gets longer, the lab does too.
        var longer = lab.ExpiresAt.AddMinutes(minutes);
        if (longer > lab.LifetimeEndsAt) lab.LifetimeEndsAt = longer;
        lab.ExpiresAt = sessionEnd < longer ? sessionEnd.Value : longer;
    }
}
