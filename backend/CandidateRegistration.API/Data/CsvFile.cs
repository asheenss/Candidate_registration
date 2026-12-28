using System.Text;

namespace CandidateRegistration.API.Data;

/// <summary>Reads and extends CSV files on disk. Callers must make sure that only one of them uses a file at a time.</summary>
internal static class CsvFile
{
    // The byte order mark lets Excel recognize the file as UTF-8.
    public static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);

    public static Task CreateAsync(string path, string header)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return File.WriteAllTextAsync(path, header, Utf8WithBom);
    }

    public static async Task<string> ReadAsync(string path, CancellationToken cancellationToken)
    {
        // Sharing read and write access lets the file load while it is open in another program.
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize: 16384, useAsync: true);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false);

        // Without detection the reader keeps the byte order mark, so remove it here.
        return (await reader.ReadToEndAsync(cancellationToken)).TrimStart('\uFEFF');
    }

    /// <summary>Appends one record. Not cancellable, and undone on failure, so a partial row is never left behind.</summary>
    public static async Task AppendAsync(string path, string record)
    {
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read, bufferSize: 4096, useAsync: true);
        var originalLength = stream.Length;

        try
        {
            if (originalLength > 0)
            {
                stream.Seek(-1, SeekOrigin.End);
                var lastByte = new byte[1];
                await stream.ReadExactlyAsync(lastByte);
                if (lastByte[0] != '\n')
                {
                    record = CsvFormat.NewLine + record;
                }
            }

            stream.Seek(0, SeekOrigin.End);
            await stream.WriteAsync(Encoding.UTF8.GetBytes(record));
            await stream.FlushAsync();
        }
        catch
        {
            stream.SetLength(originalLength);
            throw;
        }
    }
}
