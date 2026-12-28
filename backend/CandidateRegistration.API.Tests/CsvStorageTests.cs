using System.Text;
using CandidateRegistration.API.Configuration;
using CandidateRegistration.API.Data;
using CandidateRegistration.API.Models;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CandidateRegistration.API.Tests;

public sealed class CsvStorageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("candidate-csv-tests-").FullName;
    private readonly CsvStorageService _store;
    private readonly string _csvPath;

    public CsvStorageTests()
    {
        _csvPath = Path.Combine(_root, "App_Data", "candidates.csv");
        _store = CreateStore();
    }

    public void Dispose()
    {
        _store.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Missing_file_is_created_with_headers()
    {
        Assert.Empty(await _store.GetAllAsync(default));

        var line = Assert.Single(await File.ReadAllLinesAsync(_csvPath));
        Assert.StartsWith("CandidateId,FirstName,LastName,DOB,", line);
    }

    [Fact]
    public async Task New_records_are_appended_and_existing_ones_preserved()
    {
        await _store.AddAsync(NewCandidate("a@example.com"), default);
        var before = await File.ReadAllBytesAsync(_csvPath);

        await _store.AddAsync(NewCandidate("b@example.com"), default);

        var after = await File.ReadAllBytesAsync(_csvPath);
        Assert.Equal(before, after[..before.Length]);
        Assert.Equal(["CAND-0001", "CAND-0002"], await IdsAsync());
    }

    [Fact]
    public async Task Special_characters_survive_a_round_trip_and_a_restart()
    {
        var original = NewCandidate("a@example.com") with
        {
            FirstName = "Anne, \"Annie\"",
            LastName = "علي 李 🎉",
            Address = "Line 1\nLine 2, \"B\"\n\nCAND-9999,fake",
            AdditionalComments = "\"",
            TotalExperience = 7.5m,
            PreferredJobLocations = ["Dubai", "Remote"],
        };
        var saved = await _store.AddAsync(original, default);
        await _store.AddAsync(NewCandidate("b@example.com"), default);

        using var reopened = CreateStore();
        var loaded = await reopened.GetAllAsync(default);

        Assert.Equal(2, loaded.Count);
        Assert.Equal(["Dubai", "Remote"], loaded[0].PreferredJobLocations);
        Assert.Equal(saved with { PreferredJobLocations = [] }, loaded[0] with { PreferredJobLocations = [] });
        Assert.Equal("CAND-0002", loaded[1].Id);
    }

    [Theory]
    [InlineData("CAND-0002,Jo")] // Cut off in an unquoted field.
    [InlineData("CAND-0002,\"Jo")] // Cut off inside quotes, which would otherwise swallow the rows below.
    [InlineData("random garbage")]
    [InlineData("\"\"\"broken\"quotes\"")]
    public async Task Damaged_row_is_skipped_kept_in_the_file_and_does_not_affect_others(string damaged)
    {
        await _store.AddAsync(NewCandidate("a@example.com"), default);
        await File.AppendAllTextAsync(_csvPath, damaged);

        var next = await _store.AddAsync(NewCandidate("b@example.com") with { Address = "Has, \"quotes\"" }, default);
        await _store.AddAsync(NewCandidate("c@example.com"), default);

        Assert.Equal(damaged.StartsWith("CAND-0002") ? "CAND-0003" : "CAND-0002", next.Id); // IDs are never reused.
        Assert.Equal(3, (await IdsAsync()).Length);
        Assert.Contains(damaged, await File.ReadAllTextAsync(_csvPath));
    }

    [Fact]
    public async Task Unreadable_file_is_set_aside_and_numbering_continues()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_csvPath)!);
        await File.WriteAllTextAsync(_csvPath, "no header here\nCAND-0041,John,Doe\n");

        var saved = await _store.AddAsync(NewCandidate("a@example.com"), default);

        Assert.Equal("CAND-0042", saved.Id);
        Assert.Equal(["CAND-0042"], await IdsAsync());
        var backup = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(_csvPath)!, "candidates.corrupt-*.csv"));
        Assert.Contains("CAND-0041", await File.ReadAllTextAsync(backup));
    }

    [Fact]
    public async Task Empty_file_gets_headers_without_a_backup()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_csvPath)!);
        await File.WriteAllTextAsync(_csvPath, "");

        await _store.AddAsync(NewCandidate("a@example.com"), default);

        Assert.Equal(["CAND-0001"], await IdsAsync());
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(_csvPath)!));
    }

    [Fact]
    public async Task Mobile_number_written_another_way_in_the_file_is_still_a_duplicate()
    {
        await _store.AddAsync(NewCandidate("a@example.com") with { MobileNumber = "050 123 4567" }, default);

        var duplicate = await Assert.ThrowsAsync<DuplicateCandidateException>(
            () => _store.AddAsync(NewCandidate("b@example.com") with { MobileNumber = "+971501234567" }, default));

        Assert.True(duplicate.SameMobileNumber);
        Assert.False(duplicate.SameEmail);
        Assert.Equal(["CAND-0001"], await IdsAsync());
    }

    [Fact]
    public async Task File_without_a_final_line_break_is_handled()
    {
        await _store.AddAsync(NewCandidate("a@example.com"), default);
        await File.WriteAllTextAsync(_csvPath, (await File.ReadAllTextAsync(_csvPath)).TrimEnd(), Encoding.UTF8);

        await _store.AddAsync(NewCandidate("b@example.com"), default);

        Assert.Equal(["CAND-0001", "CAND-0002"], await IdsAsync());
    }

    [Fact]
    public async Task Locked_file_reports_storage_as_unavailable_and_recovers()
    {
        await _store.AddAsync(NewCandidate("a@example.com"), default);

        await using (new FileStream(_csvPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAsync<StorageUnavailableException>(
                () => _store.AddAsync(NewCandidate("b@example.com"), default));
        }

        await _store.AddAsync(NewCandidate("b@example.com"), default);
        Assert.Equal(["CAND-0001", "CAND-0002"], await IdsAsync());
    }

    [Theory]
    [InlineData("", "", ",New,,")] // Before statuses.
    [InlineData(",Status", ",Rejected", ",Rejected,,")] // Before photos.
    [InlineData(",Status,PhotoPath", ",Rejected,", ",Rejected,,")] // Before sponsorship.
    public async Task File_from_an_earlier_version_keeps_its_data_and_gains_the_new_columns(
        string oldColumns, string oldValues, string newValues)
    {
        const string newColumns = ",Status,PhotoPath,SponsorshipRequired";
        const string header =
            "CandidateId,FirstName,LastName,DOB,Gender,Nationality,Email,Mobile,Location,Address,CurrentJob,Company," +
            "Experience,RelevantExperience,CurrentSalary,ExpectedSalary,NoticePeriod,EmploymentStatus,VisaStatus," +
            "PreferredLocations,Qualification,TechnicalSkills,Certifications,LinkedIn,GitHub,Comments,ResumeFileName," +
            "ResumePath,RegistrationDate";
        const string row =
            "CAND-0001,Sara,\"Ahmed, Jr\",1990-05-10,,,sara@example.com,+971501234567,Dubai,,Analyst,Bank,8,,,,30 Days," +
            "Freelance,,Dubai;Remote,,,,,,,,,2026-12-25T08:30:00Z";
        var original = $"{header}{oldColumns}\r\n{row}{oldValues}\r\nCAND-0002,damaged\r\n";
        Directory.CreateDirectory(Path.GetDirectoryName(_csvPath)!);
        await File.WriteAllTextAsync(_csvPath, original);

        Assert.Equal(["CAND-0001"], await IdsAsync());
        Assert.Equal(original, await File.ReadAllTextAsync(_csvPath)); // Reading changes nothing.

        await _store.AddAsync(NewCandidate("b@example.com") with { PhotoPath = "photos/b.jpg" }, default);

        Assert.StartsWith(
            $"{header}{newColumns}\r\n{row}{newValues}\r\nCAND-0002,damaged\r\nCAND-0003,",
            await File.ReadAllTextAsync(_csvPath));
        Assert.Equal([null, "photos/b.jpg"], (await _store.GetAllAsync(default)).Select(c => c.PhotoPath));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(_csvPath)!)); // Nothing was set aside or left behind.
    }

    [Fact]
    public async Task Deleted_row_from_before_photos_is_not_taken_for_a_damaged_one()
    {
        await _store.AddAsync(NewCandidate("a@example.com"), default);
        await _store.AddAsync(NewCandidate("b@example.com"), default);
        await _store.DeleteAsync("CAND-0002", default);
        var text = await File.ReadAllTextAsync(_csvPath);
        var older = string.Join("\r\n", text.Split("\r\n").Select(l => l.StartsWith("CandidateId") ? l.Replace(",PhotoPath,SponsorshipRequired", "") : l.TrimEnd(',')));
        await File.WriteAllTextAsync(_csvPath, older);

        Assert.Equal("CAND-0003", (await _store.AddAsync(NewCandidate("c@example.com"), default)).Id);

        Assert.StartsWith(text, await File.ReadAllTextAsync(_csvPath));
    }

    [Fact]
    public async Task Changing_one_row_leaves_the_others_exactly_as_they_were_and_ids_are_not_reused()
    {
        await _store.AddAsync(NewCandidate("a@example.com") with { Address = "Line 1\nCAND-9999,\"x\"" }, default);
        var first = await File.ReadAllTextAsync(_csvPath);
        await _store.AddAsync(NewCandidate("b@example.com") with { LastName = "علي" }, default);

        Assert.Equal("علي", (await _store.SetStatusAsync("CAND-0002", "Rejected", default))!.LastName);
        Assert.StartsWith(first, await File.ReadAllTextAsync(_csvPath));
        Assert.NotNull(await _store.DeleteAsync("CAND-0002", default));

        var text = await File.ReadAllTextAsync(_csvPath);
        Assert.StartsWith(first, text);
        Assert.DoesNotContain("علي", text);
        using var reopened = CreateStore();
        Assert.Null(await reopened.DeleteAsync("CAND-0002", default));
        Assert.Equal("CAND-0003", (await reopened.AddAsync(NewCandidate("b@example.com"), default)).Id);
        Assert.Equal(["CAND-0001", "CAND-0003"], await IdsAsync());
    }

    [Fact]
    public async Task Failed_change_leaves_the_file_untouched()
    {
        await _store.AddAsync(NewCandidate("a@example.com"), default);
        var before = await File.ReadAllBytesAsync(_csvPath);

        await using (new FileStream(_csvPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAsync<StorageUnavailableException>(() => _store.DeleteAsync("CAND-0001", default));
        }

        Assert.Equal(before, await File.ReadAllBytesAsync(_csvPath));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(_csvPath)!));
    }

    [Fact]
    public async Task Simultaneous_changes_are_all_kept()
    {
        for (var i = 0; i < 8; i++)
        {
            await _store.AddAsync(NewCandidate($"{i}@example.com"), default);
        }

        await Task.WhenAll((await IdsAsync()).Select(id => _store.SetStatusAsync(id, "Shortlisted", default)));

        Assert.All(await _store.GetAllAsync(default), c => Assert.Equal("Shortlisted", c.Status));
    }

    private CsvStorageService CreateStore() => new(
        Options.Create(new StorageOptions()), new TestEnvironment(_root), TimeProvider.System,
        NullLogger<CsvStorageService>.Instance);

    private async Task<string[]> IdsAsync() => [.. (await _store.GetAllAsync(default)).Select(c => c.Id)];

    private static Candidate NewCandidate(string email) => new()
    {
        FirstName = "John",
        LastName = "Doe",
        DateOfBirth = new DateOnly(1990, 5, 10),
        MobileNumber = PortalApi.NextMobileNumber(),
        Email = email,
        CurrentLocation = "Abu Dhabi",
        CurrentJobTitle = "Software Developer",
        CurrentCompany = "ABC Technologies",
        TotalExperience = 8,
        NoticePeriod = "30 Days",
        EmploymentStatus = "Currently Employed",
        RegisteredAt = new DateTimeOffset(2026, 12, 25, 8, 30, 0, TimeSpan.Zero),
    };

    private sealed class TestEnvironment(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
