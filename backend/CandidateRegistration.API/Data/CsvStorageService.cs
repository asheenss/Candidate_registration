using System.Globalization;
using System.Text;
using CandidateRegistration.API.Configuration;
using CandidateRegistration.API.Models;
using Microsoft.Extensions.Options;

namespace CandidateRegistration.API.Data;

/// <summary>
/// Stores candidates in App_Data/candidates.csv. Registered as a singleton: one semaphore serializes all access, so
/// concurrent registrations can neither corrupt the file nor receive the same ID.
/// </summary>
public sealed class CsvStorageService : ICandidateStore, IDisposable
{
    private const string UpdateFailed = "The candidate file could not be updated.";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _filePath;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CsvStorageService> _logger;

    /// <summary>Carries the last used number over when an unreadable file is set aside.</summary>
    private int _sequenceFloor;

    public CsvStorageService(
        IOptions<StorageOptions> options,
        IHostEnvironment environment,
        TimeProvider timeProvider,
        ILogger<CsvStorageService> logger)
    {
        _filePath = Path.Combine(environment.ContentRootPath, options.Value.DataDirectory, "candidates.csv");
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task<IReadOnlyList<Candidate>> GetAllAsync(CancellationToken cancellationToken) =>
        WithLockAsync<IReadOnlyList<Candidate>>("The candidate file could not be read.", async () =>
            [.. (await LoadAsync(cancellationToken)).Rows.Select(row => row.Candidate)], cancellationToken);

    public Task<Candidate> AddAsync(Candidate candidate, CancellationToken cancellationToken) =>
        WithLockAsync(UpdateFailed, async () =>
        {
            var current = await LoadForWritingAsync(cancellationToken);

            // Checked here, inside the lock, so that simultaneous registrations cannot both pass.
            var sameEmail = current.Rows.Any(
                row => row.Candidate.Email.Equals(candidate.Email, StringComparison.OrdinalIgnoreCase));
            var mobileNumber = ComparableMobileNumber(candidate);
            var sameMobileNumber = current.Rows.Any(row => ComparableMobileNumber(row.Candidate) == mobileNumber);
            if (sameEmail || sameMobileNumber)
            {
                throw new DuplicateCandidateException(sameEmail, sameMobileNumber);
            }

            var sequence = Math.Max(current.HighestSequence, _sequenceFloor) + 1;
            var saved = candidate with { Id = CandidateCsvMapper.FormatId(sequence) };
            await CsvFile.AppendAsync(_filePath, CandidateCsvMapper.ToRecord(saved, current.Header));
            return saved;
        }, cancellationToken);

    public Task<Candidate?> SetStatusAsync(string id, string status, CancellationToken cancellationToken) =>
        ChangeAsync(id, (file, row) => CandidateCsvMapper.SetStatus(file, row, status), cancellationToken);

    public Task<Candidate?> DeleteAsync(string id, CancellationToken cancellationToken) =>
        ChangeAsync(id, CandidateCsvMapper.Erase, cancellationToken);

    public void Dispose() => _gate.Dispose();

    /// <returns>The candidate before the change.</returns>
    private Task<Candidate?> ChangeAsync(
        string id,
        Func<CsvReadResult, CandidateRow, string> newText,
        CancellationToken cancellationToken) =>
        WithLockAsync(UpdateFailed, async () =>
        {
            var file = await LoadForWritingAsync(cancellationToken);
            var row = file.Rows.FirstOrDefault(r => r.Candidate.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                return null;
            }

            await ReplaceAsync(newText(file, row));
            return row.Candidate;
        }, cancellationToken);

    private async Task<T> WithLockAsync<T>(
        string failureMessage, Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new StorageUnavailableException(failureMessage, ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Matches numbers however they are written, because the file can also be edited by hand.</summary>
    private static string ComparableMobileNumber(Candidate candidate) =>
        UaeMobileNumber.Normalize(candidate.MobileNumber) ?? candidate.MobileNumber;

    private async Task<CsvReadResult> LoadForWritingAsync(CancellationToken cancellationToken)
    {
        var file = await LoadAsync(cancellationToken);
        if (CandidateCsvMapper.HasEveryColumn(file))
        {
            return file;
        }

        var text = CandidateCsvMapper.AddMissingColumns(file);
        await ReplaceAsync(text);
        _logger.LogInformation("Added the columns of this version to the candidate file.");
        return CandidateCsvMapper.Parse(text);
    }

    private async Task<CsvReadResult> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return await CreateFileAsync();
        }

        var text = await CsvFile.ReadAsync(_filePath, cancellationToken);
        var result = CandidateCsvMapper.Parse(text);
        if (!result.HeaderIsValid)
        {
            _sequenceFloor = Math.Max(_sequenceFloor, result.HighestSequence);
            return await ReplaceUnreadableFileAsync(isEmpty: string.IsNullOrWhiteSpace(text));
        }

        if (result.DamagedRows > 0)
        {
            _logger.LogWarning(
                "Skipped {DamagedRows} damaged row(s) in the candidate file. They were left in place.", result.DamagedRows);
        }

        return result;
    }

    private async Task<CsvReadResult> CreateFileAsync()
    {
        var header = CsvFormat.FormatRecord(CandidateCsvMapper.ColumnNames);
        await CsvFile.CreateAsync(_filePath, header);
        _logger.LogInformation("Created a new candidate file.");
        return CandidateCsvMapper.Parse(header);
    }

    private async Task<CsvReadResult> ReplaceUnreadableFileAsync(bool isEmpty)
    {
        if (!isEmpty)
        {
            var timestamp = _timeProvider.GetUtcNow().ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            var backupPath = Path.Combine(Path.GetDirectoryName(_filePath)!, $"candidates.corrupt-{timestamp}.csv");
            File.Move(_filePath, backupPath);
            _logger.LogError(
                "The candidate file has no valid header. It was kept as {BackupFile} and a new file was started.",
                Path.GetFileName(backupPath));
        }

        return await CreateFileAsync();
    }

    /// <summary>
    /// Writes a complete new file and then swaps it in, so a failure part-way leaves the original untouched. Not
    /// cancellable, for the same reason.
    /// </summary>
    private async Task ReplaceAsync(string text)
    {
        var temporaryPath = _filePath + ".tmp";
        try
        {
            await using (var stream = new FileStream(
                temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 16384, useAsync: true))
            {
                await stream.WriteAsync(CsvFile.Utf8WithBom.GetPreamble());
                await stream.WriteAsync(Encoding.UTF8.GetBytes(text));
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, _filePath, overwrite: true);
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }
}
