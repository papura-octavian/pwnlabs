namespace Pwnlabs.Application.Auth;

/// <summary>What this installation offers. The code is the same everywhere; these settings differ.</summary>
public class FeatureOptions
{
    // Anyone may create a teacher account. When false, only the first account of a new
    // installation can be created this way.
    public bool PublicRegistration { get; set; } = true;
}
