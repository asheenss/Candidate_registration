using System.Text;

namespace CandidateRegistration.API.Data;

/// <summary>Reads and writes RFC 4180 CSV text.</summary>
internal static class CsvFormat
{
    public const string NewLine = "\r\n";

    private static readonly char[] CharactersNeedingQuotes = [',', '"', '\r', '\n'];

    public static string FormatRecord(IEnumerable<string> fields) => string.Join(',', fields.Select(Escape)) + NewLine;

    /// <summary>
    /// Stops spreadsheet programs from running a value as a formula, by prefixing it with an apostrophe.
    /// </summary>
    public static string NeutralizeFormula(string value) =>
        value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n' or '＝' or '＋' or '－' or '＠'
            ? "'" + value
            : value;

    /// <summary>Reads one record and moves <paramref name="position"/> past it.</summary>
    /// <returns>False when the quoting is broken, in which case the position is not meaningful.</returns>
    public static bool TryReadRecord(string text, ref int position, out List<string> fields)
    {
        fields = [];
        var field = new StringBuilder();

        while (true)
        {
            field.Clear();

            if (position < text.Length && text[position] == '"')
            {
                if (!TryReadQuoted(text, ref position, field))
                {
                    return false;
                }
            }
            else
            {
                while (position < text.Length && text[position] is not (',' or '\r' or '\n'))
                {
                    field.Append(text[position++]);
                }
            }

            fields.Add(field.ToString());

            if (position >= text.Length)
            {
                return true;
            }

            var separator = text[position++];
            if (separator == ',')
            {
                continue;
            }

            if (separator == '\r' && position < text.Length && text[position] == '\n')
            {
                position++;
            }

            return true;
        }
    }

    private static bool TryReadQuoted(string text, ref int position, StringBuilder field)
    {
        position++; // Opening quote.

        while (position < text.Length)
        {
            var c = text[position++];
            if (c != '"')
            {
                field.Append(c);
            }
            else if (position < text.Length && text[position] == '"')
            {
                field.Append('"');
                position++;
            }
            else
            {
                // Closing quote: only a separator or the end of the text may follow.
                return position >= text.Length || text[position] is ',' or '\r' or '\n';
            }
        }

        return false;
    }

    private static string Escape(string value) =>
        value.IndexOfAny(CharactersNeedingQuotes) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
