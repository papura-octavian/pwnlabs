namespace Pwnlabs.Application.Auth;

/// <summary>What this installation offers. The code is the same everywhere; these settings differ.</summary>
public class FeatureOptions
{
    // Anyone may create a teacher account. When false, teachers join with an invitation from the owner.
    public bool PublicRegistration { get; set; }
}
