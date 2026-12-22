using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Pwnlabs.Application.Groups;

/// <summary>Generates what a student signs in with: class code, username and first password.</summary>
public static class StudentAccounts
{
    // No 0/O, 1/I/L: these are read from paper and typed by hand.
    private const string CodeLetters = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    private const string PasswordLetters = "23456789abcdefghjkmnpqrstuvwxyz";

    public static string NewClassCode() =>
        $"{RandomNumberGenerator.GetString(CodeLetters, 3)}-{RandomNumberGenerator.GetString(CodeLetters, 3)}";

    public static string NewPassword() => RandomNumberGenerator.GetString(PasswordLetters, 10);

    /// <summary>"Popescu Ion Andrei" becomes popescu.ion, or popescu.ion2 when that one is taken.</summary>
    public static string NewUsername(string fullName, ISet<string> taken)
    {
        var words = Letters(fullName).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2)
            .Select(word => word.Length > 16 ? word[..16] : word);
        var username = string.Join('.', words);
        if (username.Length == 0) username = "student";

        var candidate = username;
        for (var number = 2; taken.Contains(candidate); number++)
        {
            candidate = username + number;
        }

        return candidate;
    }

    // Lower case without accents; everything that is not a letter or a digit separates words.
    private static string Letters(string text)
    {
        var result = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c == '-') continue;
            result.Append(char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }

        return result.ToString();
    }
}
