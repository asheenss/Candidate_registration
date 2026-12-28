using CandidateRegistration.API.Configuration;
using Microsoft.Extensions.Options;

namespace CandidateRegistration.API.Data;

/// <summary>Stores uploaded files outside the web root, under names that do not come from the user.</summary>
public interface IUploadStorage
{
    /// <summary>Saves a file in one of the <see cref="UploadFolders"/>.</summary>
    /// <returns>The path to store in the candidate record, relative to the data directory.</returns>
    Task<string> SaveAsync(IFormFile file, string folder, CancellationToken cancellationToken);

    /// <returns>Null when the file no longer exists.</returns>
    Stream? OpenRead(string relativePath);

    void Delete(string relativePath);
}

public static class UploadFolders
{
    public const string Resumes = "resumes";
    public const string Photos = "photos";
}

public sealed class UploadStorageService(IOptions<StorageOptions> options, IHostEnvironment environment) : IUploadStorage
{
    private readonly string _dataDirectory =
        Path.Combine(environment.ContentRootPath, options.Value.DataDirectory);

    public async Task<string> SaveAsync(IFormFile file, string folder, CancellationToken cancellationToken)
    {
        var fileName = Guid.NewGuid().ToString("N") + Path.GetExtension(file.FileName).ToLowerInvariant();
        var relativePath = $"{folder}/{fileName}";

        try
        {
            var path = Resolve(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var stream = new FileStream(
                path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await file.CopyToAsync(stream, cancellationToken);
            return relativePath;
        }
        catch (Exception ex)
        {
            Delete(relativePath);
            if (ex is IOException or UnauthorizedAccessException)
            {
                throw new StorageUnavailableException("The uploaded file could not be saved.", ex);
            }

            throw;
        }
    }

    public Stream? OpenRead(string relativePath)
    {
        var path = Resolve(relativePath);
        return File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null;
    }

    public void Delete(string relativePath)
    {
        var path = Resolve(relativePath);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    // Uses only a known folder and the file name, so an edited CSV cannot point outside the upload folders.
    private string Resolve(string relativePath) => Path.Combine(
        _dataDirectory,
        relativePath.StartsWith($"{UploadFolders.Photos}/", StringComparison.Ordinal)
            ? UploadFolders.Photos
            : UploadFolders.Resumes,
        Path.GetFileName(relativePath));
}
