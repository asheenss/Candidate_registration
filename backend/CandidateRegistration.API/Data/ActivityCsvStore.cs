using System.Globalization;
using CandidateRegistration.API.Configuration;
using CandidateRegistration.API.Models;
using Microsoft.Extensions.Options;

namespace CandidateRegistration.API.Data;

/// <summary>Persistent storage for the activity log. Entries can be added, but not changed or removed.</summary>
public interface IActivityStore
{
    /// <exception cref="StorageUnavailableException">The file could not be written.</exception>
    Task AddAsync(ActivityEntry entry);

    /// <summary>All entries, oldest first.</summary>
    /// <exception cref="StorageUnavailableException">The file could not be read.</exception>
    Task<IReadOnlyList<ActivityEntry>> GetAllAsync(CancellationToken cancellationToken);
}

/// <summary>Stores the log in App_Data/activity.csv. Registered as a singleton: one semaphore serializes all access.</summary>
public sealed class ActivityCsvStore(
    IOptions<StorageOptions> options, IHostEnvironment environment, ILogger<ActivityCsvStore> logger)
    : IActivityStore, IDisposable
{
    private const string TimestampFormat = "yyyy-MM-ddTHH:mm:ssZ";
    private static readonly string[] Columns = ["Time", "Actor", "Action", "CandidateId", "Details"];

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _filePath =
        Path.Combine(environment.ContentRootPath, options.Value.DataDirectory, "activity.csv");

    public async Task AddAsync(ActivityEntry entry)
    {
        await _gate.WaitAsync();
        try
        {
            if (new FileInfo(_filePath) is not { Exists: true, Length: > 0 })
            {
                await CsvFile.CreateAsync(_filePath, CsvFormat.FormatRecord(Columns));
            }

            await CsvFile.AppendAsync(_filePath, CsvFormat.FormatRecord(
            [
                entry.Time.UtcDateTime.ToString(TimestampFormat, CultureInfo.InvariantCulture),
                entry.Actor,
                entry.Action,
                entry.CandidateId ?? string.Empty,
                entry.Details ?? string.Empty,
            ]));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageUnavailableException("The activity log could not be updated.", ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<ActivityEntry>> GetAllAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return File.Exists(_filePath) ? Parse(await CsvFile.ReadAsync(_filePath, cancellationToken)) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageUnavailableException("The activity log could not be read.", ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    /// <summary>Reads line by line, because no value contains a line break. One damaged line then affects only itself.</summary>
    private List<ActivityEntry> Parse(string text)
    {
        var entries = new List<ActivityEntry>();
        var damaged = 0;
        foreach (var line in text.Split('\n').Skip(1).Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0))
        {
            var position = 0;
            if (CsvFormat.TryReadRecord(line, ref position, out var fields) &&
                fields.Count == Columns.Length &&
                DateTimeOffset.TryParse(
                    fields[0], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time))
            {
                entries.Add(new ActivityEntry(time, fields[1], fields[2], NullIfEmpty(fields[3]), NullIfEmpty(fields[4])));
            }
            else
            {
                damaged++;
            }
        }

        if (damaged > 0)
        {
            logger.LogWarning("Skipped {DamagedLines} damaged line(s) in the activity log", damaged);
        }

        return entries;
    }

    private static string? NullIfEmpty(string value) => value.Length > 0 ? value : null;
}
