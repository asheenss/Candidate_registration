using System.Text.RegularExpressions;

namespace CandidateRegistration.API.Models;

/// <summary>Mobile numbers are stored in one form, +9715XXXXXXXX. Mirrored in the UI's contact-validators.ts.</summary>
public static partial class UaeMobileNumber
{
    /// <summary>Accepts 50..., 050..., 971 50..., +971 50... and 00971 50..., with spaces, hyphens or brackets.</summary>
    /// <returns>The number as +9715XXXXXXXX, or null when it is not a UAE mobile number.</returns>
    public static string? Normalize(string value)
    {
        var match = Pattern().Match(Separators().Replace(value, string.Empty));
        return match.Success ? "+971" + match.Groups[1].Value : null;
    }

    [GeneratedRegex(@"[\s()\-]")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^(?:(?:\+|00)?971|0)?(5[0-9]{8})\z")]
    private static partial Regex Pattern();
}
