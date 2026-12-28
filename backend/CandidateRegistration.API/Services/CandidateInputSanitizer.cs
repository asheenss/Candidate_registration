using System.Text;
using CandidateRegistration.API.DTOs;

namespace CandidateRegistration.API.Services;

/// <summary>
/// Trims input, turns blank values into null and removes control characters. HTML is not stripped, because the UI
/// always renders these values as text.
/// </summary>
internal static class CandidateInputSanitizer
{
    public static CandidateCreateDto Sanitize(CandidateCreateDto dto) => dto with
    {
        FirstName = SingleLine(dto.FirstName),
        LastName = SingleLine(dto.LastName),
        Gender = SingleLine(dto.Gender),
        Nationality = SingleLine(dto.Nationality),
        MobileNumber = SingleLine(dto.MobileNumber),
        Email = SingleLine(dto.Email),
        CurrentLocation = SingleLine(dto.CurrentLocation),
        Address = MultiLine(dto.Address),
        CurrentJobTitle = SingleLine(dto.CurrentJobTitle),
        CurrentCompany = SingleLine(dto.CurrentCompany),
        NoticePeriod = SingleLine(dto.NoticePeriod),
        EmploymentStatus = SingleLine(dto.EmploymentStatus),
        VisaStatus = SingleLine(dto.VisaStatus),
        PreferredJobLocations = dto.PreferredJobLocations?.Select(SingleLine).OfType<string>().Distinct().ToList(),
        HighestQualification = SingleLine(dto.HighestQualification),
        TechnicalSkills = MultiLine(dto.TechnicalSkills),
        Certifications = MultiLine(dto.Certifications),
        LinkedInProfile = SingleLine(dto.LinkedInProfile),
        GitHubProfile = SingleLine(dto.GitHubProfile),
        AdditionalComments = MultiLine(dto.AdditionalComments),
    };

    public static string? SingleLine(string? value) => Clean(value, keepLineBreaks: false);

    private static string? MultiLine(string? value) => Clean(value?.ReplaceLineEndings("\n"), keepLineBreaks: true);

    private static string? Clean(string? value, bool keepLineBreaks)
    {
        if (value is null)
        {
            return null;
        }

        var result = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (!char.IsControl(c) || (keepLineBreaks && c == '\n'))
            {
                result.Append(c);
            }
            else if (c is '\n' or '\r' or '\t')
            {
                result.Append(' ');
            }
        }

        var cleaned = result.ToString().Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }
}
