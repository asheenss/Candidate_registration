using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CandidateRegistration.API.Models;

namespace CandidateRegistration.API.Data;

/// <summary>Converts between candidates and CSV text.</summary>
internal static partial class CandidateCsvMapper
{
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";
    private const string DateFormat = "yyyy-MM-dd";
    private const char ListSeparator = ';';
    private const string ResumePathColumn = "ResumePath";
    private const string IdColumn = "CandidateId";
    private const string StatusColumn = "Status";
    private const string PhotoPathColumn = "PhotoPath";
    private const string SponsorshipColumn = "SponsorshipRequired";
    private const string Yes = "Yes";
    private const string No = "No";

    /// <summary>
    /// Marks a row whose details were erased. The row stays, with only its ID, so that the ID is never given to
    /// someone else.
    /// </summary>
    private const string DeletedStatus = "Deleted";

    /// <param name="Name">Header text.</param>
    /// <param name="Read">Gets the column's value as text.</param>
    /// <param name="IsUserText">True when the value was typed by a candidate, so exports must neutralize it.</param>
    private sealed record Column(string Name, Func<Candidate, string?> Read, bool IsUserText = false);

    // CandidateId must stay first: damaged-row recovery looks for lines that start with an ID.
    private static readonly Column[] Columns =
    [
        new(IdColumn, c => c.Id),
        new("FirstName", c => c.FirstName, true),
        new("LastName", c => c.LastName, true),
        new("DOB", c => c.DateOfBirth.ToString(DateFormat, CultureInfo.InvariantCulture)),
        new("Gender", c => c.Gender),
        new("Nationality", c => c.Nationality, true),
        new("Email", c => c.Email, true),
        new("Mobile", c => c.MobileNumber, true),
        new("Location", c => c.CurrentLocation, true),
        new("Address", c => c.Address, true),
        new("CurrentJob", c => c.CurrentJobTitle, true),
        new("Company", c => c.CurrentCompany, true),
        new("Experience", c => FormatNumber(c.TotalExperience)),
        new("RelevantExperience", c => FormatNumber(c.RelevantExperience)),
        new("CurrentSalary", c => FormatNumber(c.CurrentSalary)),
        new("ExpectedSalary", c => FormatNumber(c.ExpectedSalary)),
        new("NoticePeriod", c => c.NoticePeriod),
        new("EmploymentStatus", c => c.EmploymentStatus),
        new("VisaStatus", c => c.VisaStatus),
        new("PreferredLocations", c => string.Join(ListSeparator, c.PreferredJobLocations)),
        new("Qualification", c => c.HighestQualification),
        new("TechnicalSkills", c => c.TechnicalSkills, true),
        new("Certifications", c => c.Certifications, true),
        new("LinkedIn", c => c.LinkedInProfile, true),
        new("GitHub", c => c.GitHubProfile, true),
        new("Comments", c => c.AdditionalComments, true),
        new("ResumeFileName", c => c.ResumeFileName, true),
        new(ResumePathColumn, c => c.ResumePath),
        new("RegistrationDate", c => c.RegisteredAt.UtcDateTime.ToString(TimestampFormat, CultureInfo.InvariantCulture)),
        new(StatusColumn, c => c.Status),
        new(PhotoPathColumn, c => c.PhotoPath),
        new(SponsorshipColumn, c => c.SponsorshipRequired switch { true => Yes, false => No, null => null }),
    ];

    /// <summary>Columns that files from earlier versions may lack.</summary>
    private static readonly string[] LaterColumns = [StatusColumn, PhotoPathColumn, SponsorshipColumn];

    private static readonly Column[] ExportColumns =
        [.. Columns.Where(c => c.Name is not (ResumePathColumn or PhotoPathColumn))];

    public static IReadOnlyList<string> ColumnNames { get; } = [.. Columns.Select(c => c.Name)];

    public static string FormatId(int sequence) => $"CAND-{sequence.ToString("D4", CultureInfo.InvariantCulture)}";

    /// <summary>Follows the file's own header, because its columns can be in another order.</summary>
    public static string ToRecord(Candidate candidate, IReadOnlyList<string> header) =>
        CsvFormat.FormatRecord(header.Select(
            name => Array.Find(Columns, c => c.Name == name)?.Read(candidate) ?? string.Empty));

    /// <summary>Returns the file's text with one candidate's status changed. Every other row keeps its values.</summary>
    public static string SetStatus(CsvReadResult file, CandidateRow row, string status) =>
        Rewrite(file, row, (column, value) => column == StatusColumn ? status : value);

    /// <summary>Returns the file's text with one candidate's details erased.</summary>
    public static string Erase(CsvReadResult file, CandidateRow row) =>
        Rewrite(file, row, (column, value) => column switch
        {
            IdColumn => value,
            StatusColumn => DeletedStatus,
            _ => string.Empty,
        });

    /// <summary>Changes one row and copies everything else as it is, damaged rows included.</summary>
    private static string Rewrite(CsvReadResult file, CsvRow changed, Func<string, string, string> newValue) =>
        file.Text[..changed.Start] +
        CsvFormat.FormatRecord(changed.Fields.Select((value, i) => newValue(file.Header[i], value))) +
        file.Text[changed.End..];

    public static bool HasEveryColumn(CsvReadResult file) => ColumnNames.All(file.Header.Contains);

    /// <summary>Returns the file's text with the columns that were introduced after it was created.</summary>
    public static string AddMissingColumns(CsvReadResult file)
    {
        var missing = Columns.Where(c => !file.Header.Contains(c.Name)).ToList();
        var output = new StringBuilder(file.Text.Length + 1024);
        output.Append(CsvFormat.FormatRecord(file.Header.Concat(missing.Select(c => c.Name))));

        var position = file.HeaderEnd;
        foreach (var row in file.Rows.Concat(file.ErasedRows).OrderBy(r => r.Start))
        {
            var candidate = (row as CandidateRow)?.Candidate;
            var added = missing.Select(c => candidate is null ? string.Empty : c.Read(candidate) ?? string.Empty);
            output.Append(file.Text, position, row.Start - position); // Damaged rows stay as they are.
            output.Append(CsvFormat.FormatRecord(row.Fields.Concat(added)));
            position = row.End;
        }

        return output.Append(file.Text, position, file.Text.Length - position).ToString();
    }

    /// <summary>Builds the downloadable file: no internal paths, and safe to open in a spreadsheet.</summary>
    public static string ToExport(IEnumerable<Candidate> candidates) =>
        CsvFormat.FormatRecord(ExportColumns.Select(c => c.Name)) +
        string.Concat(candidates.Select(candidate => CsvFormat.FormatRecord(ExportColumns.Select(column =>
        {
            var value = column.Read(candidate) ?? string.Empty;
            return column.IsUserText ? CsvFormat.NeutralizeFormula(value) : value;
        }))));

    /// <summary>
    /// Parses the whole file. Damaged rows are skipped and counted, and reading resumes at the next line that starts
    /// with a candidate ID.
    /// </summary>
    public static CsvReadResult Parse(string text)
    {
        var position = 0;
        if (!CsvFormat.TryReadRecord(text, ref position, out var header) || !HasAllColumns(header))
        {
            return new CsvReadResult(text, header, position, [], [], 0, HighestSequenceIn(text), HeaderIsValid: false);
        }

        var headerEnd = position;
        var statusIndex = header.IndexOf(StatusColumn);
        var rows = new List<CandidateRow>();
        var erasedRows = new List<CsvRow>();
        var damagedRows = 0;
        var highestSequence = 0;

        while (position < text.Length)
        {
            var start = position;
            var wellFormed = CsvFormat.TryReadRecord(text, ref position, out var fields);

            if (wellFormed && fields is [""])
            {
                continue; // Blank line.
            }

            highestSequence = Math.Max(highestSequence, SequenceAt(text, start));

            if (wellFormed && fields.Count == header.Count)
            {
                if (statusIndex >= 0 && fields[statusIndex] == DeletedStatus)
                {
                    erasedRows.Add(new CsvRow(fields, start, position));
                    continue;
                }

                if (TryMap(header, fields, out var candidate))
                {
                    rows.Add(new CandidateRow(candidate, fields, start, position));
                    continue;
                }
            }

            damagedRows++;
            var next = RecordStart().Match(text, Math.Min(start + 1, text.Length));
            position = next.Success ? next.Index : text.Length;
        }

        return new CsvReadResult(text, header, headerEnd, rows, erasedRows, damagedRows, highestSequence, HeaderIsValid: true);
    }

    private static bool HasAllColumns(List<string> header) =>
        header.Count > 0 && header[0] == IdColumn &&
        Columns.All(c => LaterColumns.Contains(c.Name) || header.Contains(c.Name));

    private static bool TryMap(List<string> header, List<string> fields, out Candidate candidate)
    {
        var row = new Dictionary<string, string>(header.Count);
        for (var i = 0; i < header.Count; i++)
        {
            row[header[i]] = fields[i];
        }

        string? Optional(string column) => row[column].Length == 0 ? null : row[column];

        candidate = null!;
        if (!CandidateId().IsMatch(row[IdColumn]) ||
            !DateOnly.TryParseExact(row["DOB"], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob) ||
            !DateTimeOffset.TryParse(row["RegistrationDate"], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var registeredAt) ||
            !TryParseNumber(row["Experience"], out var experience) || experience is null ||
            !TryParseNumber(row["RelevantExperience"], out var relevantExperience) ||
            !TryParseNumber(row["CurrentSalary"], out var currentSalary) ||
            !TryParseNumber(row["ExpectedSalary"], out var expectedSalary))
        {
            return false;
        }

        candidate = new Candidate
        {
            Id = row[IdColumn],
            FirstName = row["FirstName"],
            LastName = row["LastName"],
            DateOfBirth = dob,
            Gender = Optional("Gender"),
            Nationality = Optional("Nationality"),
            Email = row["Email"],
            MobileNumber = row["Mobile"],
            CurrentLocation = row["Location"],
            Address = Optional("Address"),
            CurrentJobTitle = row["CurrentJob"],
            CurrentCompany = row["Company"],
            TotalExperience = experience.Value,
            RelevantExperience = relevantExperience,
            CurrentSalary = currentSalary,
            ExpectedSalary = expectedSalary,
            NoticePeriod = row["NoticePeriod"],
            EmploymentStatus = row["EmploymentStatus"],
            VisaStatus = Optional("VisaStatus"),
            PreferredJobLocations = row["PreferredLocations"].Split(ListSeparator, StringSplitOptions.RemoveEmptyEntries),
            HighestQualification = Optional("Qualification"),
            TechnicalSkills = Optional("TechnicalSkills"),
            Certifications = Optional("Certifications"),
            LinkedInProfile = Optional("LinkedIn"),
            GitHubProfile = Optional("GitHub"),
            AdditionalComments = Optional("Comments"),
            ResumeFileName = Optional("ResumeFileName"),
            ResumePath = Optional(ResumePathColumn),
            RegisteredAt = registeredAt,
            Status = CandidateOptions.Statuses.FirstOrDefault(
                s => s.Equals(row.GetValueOrDefault(StatusColumn), StringComparison.OrdinalIgnoreCase))
                ?? CandidateOptions.NewStatus,
            PhotoPath = row.GetValueOrDefault(PhotoPathColumn) is { Length: > 0 } photoPath ? photoPath : null,
            SponsorshipRequired = row.GetValueOrDefault(SponsorshipColumn) switch { Yes => true, No => false, _ => null },
        };
        return true;
    }

    private static string? FormatNumber(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static bool TryParseNumber(string text, out decimal? value)
    {
        value = null;
        if (text.Length == 0)
        {
            return true;
        }

        var parsed = decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number);
        value = parsed ? number : null;
        return parsed;
    }

    private static int SequenceAt(string text, int start)
    {
        var match = RecordStart().Match(text, start);
        return match.Success && match.Index == start ? ParseSequence(match) : 0;
    }

    private static int HighestSequenceIn(string text) =>
        RecordStart().Matches(text).Select(ParseSequence).DefaultIfEmpty(0).Max();

    private static int ParseSequence(Match match) => int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^CAND-([0-9]{4,8})\z")]
    private static partial Regex CandidateId();

    /// <summary>A line that begins with a candidate ID.</summary>
    [GeneratedRegex(@"(?<=\A|\n)""?CAND-([0-9]{4,8})""?,")]
    private static partial Regex RecordStart();
}

/// <summary>A row, and where it is in the file's text.</summary>
internal record CsvRow(IReadOnlyList<string> Fields, int Start, int End);

internal sealed record CandidateRow(Candidate Candidate, IReadOnlyList<string> Fields, int Start, int End)
    : CsvRow(Fields, Start, End);

/// <param name="Text">The whole file.</param>
/// <param name="Header">The column names, in the file's order.</param>
/// <param name="HeaderEnd">Where the rows begin.</param>
/// <param name="Rows">The candidates that could be read.</param>
/// <param name="ErasedRows">What is left of deleted candidates.</param>
/// <param name="DamagedRows">How many rows were skipped.</param>
/// <param name="HighestSequence">Highest ID number seen, damaged rows included, so that IDs are never reused.</param>
/// <param name="HeaderIsValid">False when the file as a whole cannot be understood.</param>
internal sealed record CsvReadResult(
    string Text,
    IReadOnlyList<string> Header,
    int HeaderEnd,
    IReadOnlyList<CandidateRow> Rows,
    IReadOnlyList<CsvRow> ErasedRows,
    int DamagedRows,
    int HighestSequence,
    bool HeaderIsValid);
