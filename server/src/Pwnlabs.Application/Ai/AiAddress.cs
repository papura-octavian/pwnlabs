using Pwnlabs.Application.Common.Exceptions;

namespace Pwnlabs.Application.Ai;

/// <summary>The address of an API, as somebody typed or copied it.</summary>
public static class AiAddress
{
    private const string Chat = "/chat/completions";

    /// <summary>For a teacher: a company on the internet, over https.</summary>
    public static string ForCompany(string typed) => Clean(typed, "https")
        ?? throw new ConflictException("The address has to start with https, for example https://api.company.example/v1.");

    /// <summary>For the owner: a computer of the same network can also be asked without https.</summary>
    public static string ForComputer(string typed) => Clean(typed, "https", "http")
        ?? throw new ConflictException("Write the whole address, for example http://name-of-the-computer:11434.");

    public static string HostOf(string address) => new Uri(address).Host;

    private static string? Clean(string typed, params string[] schemes)
    {
        if (!Uri.TryCreate(typed.Trim(), UriKind.Absolute, out var uri) || !schemes.Contains(uri.Scheme) || uri.UserInfo != "") return null;

        // Documentation often shows the whole address of a question.
        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.EndsWith(Chat, StringComparison.OrdinalIgnoreCase)) path = path[..^Chat.Length];
        return uri.GetLeftPart(UriPartial.Authority) + path;
    }
}
