using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SessionSetupAndReportsTests : IDisposable
{
    private readonly ApplicationDbContext _db;
    private readonly SessionSetupService _setup;
    private readonly AdmittedReportService _report;
    private readonly DefenceDatePreferenceQueueService _queue;

    public SessionSetupAndReportsTests()
    {
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new ApplicationDbContext(options);
        _setup = new SessionSetupService(_db, new ArchiveGuard(), new DefenceSessionMilestoneService(), new DefenceDatePreferenceService());
        _report = new AdmittedReportService(new DefenceSessionQueries(_db), new DiplomaQueries(_db),
            new UserDisplayQueries(_db), new TopicVersionQueries(_db));
        _queue = new DefenceDatePreferenceQueueService(_db, new UserDisplayQueries(_db));
    }

    [Fact]
    public async Task MissingSession_ReturnsNoPagesOrExport()
    {
        Guid id = Guid.NewGuid();
        Assert.Null(await _setup.GetPageAsync(id));
        Assert.Null(await _report.GetReportAsync(id));
        Assert.Empty(await _report.ExportCsvAsync(id));
        Assert.Null(await _queue.GetQueueAsync(id));
        await Assert.ThrowsAsync<DomainException>(() => _setup.SaveDefenceDatesAsync(id, new([])));
    }

    [Fact]
    public async Task SaveMilestones_UpdatesExistingAndAddsMissingSlots()
    {
        DefenceSession session = await SeedSessionAsync();
        DefenceSessionMilestone existing = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = session.Id,
            Ordinal = 2,
            DueDate = new DateOnly(2026, 5, 1),
            ExpectedPercent = 40,
        };
        _db.DefenceSessionMilestones.Add(existing);
        await _db.SaveChangesAsync();
        SessionSetupPageDto? before = await _setup.GetPageAsync(session.Id);
        Assert.NotNull(before);
        Assert.Null(before.Milestones[0].Id);
        Assert.Equal(existing.Id, before.Milestones[1].Id);
        await _setup.SaveMilestonesAsync(session.Id, new([
            new(new DateOnly(2026, 5, 2), 20),
            new(new DateOnly(2026, 5, 3), 60),
            new(new DateOnly(2026, 5, 4), 100),
        ]));
        SessionSetupPageDto? after = await _setup.GetPageAsync(session.Id);
        Assert.NotNull(after);
        Assert.All(after.Milestones, item => Assert.NotNull(item.Id));
        Assert.Equal(existing.Id, after.Milestones[1].Id);
        Assert.Equal(60, after.Milestones[1].ExpectedPercent);
        Assert.Equal(new DateOnly(2026, 5, 3), existing.DueDate);
    }

    [Fact]
    public async Task InvalidOrArchivedMilestones_DoNotChangeStoredData()
    {
        DefenceSession session = await SeedSessionAsync();
        await Assert.ThrowsAsync<DomainException>(() => _setup.SaveMilestonesAsync(session.Id, new([])));
        session.Status = DefenceSessionStatus.Archived;
        await _db.SaveChangesAsync();
        await Assert.ThrowsAsync<DomainException>(() => _setup.SaveMilestonesAsync(session.Id, new([])));
        Assert.Empty(_db.DefenceSessionMilestones);
    }

    [Fact]
    public async Task SaveDates_PreservesUsedDatesAndReplacesUnusedDates()
    {
        DefenceSession session = await SeedSessionAsync();
        DefenceDateOption preferred = new() { Id = Guid.NewGuid(), DefenceSessionId = session.Id, Date = new(2026, 6, 1) };
        DefenceDateOption unused = new() { Id = Guid.NewGuid(), DefenceSessionId = session.Id, Date = new(2026, 6, 2) };
        Diploma diploma = new() { Id = Guid.NewGuid(), DefenceSessionId = session.Id, StudentId = Guid.NewGuid(), DefenceDate = new(2026, 6, 3) };
        DefenceDateOption confirmed = new() { Id = Guid.NewGuid(), DefenceSessionId = session.Id, Date = new(2026, 6, 3) };
        _db.DefenceDateOptions.AddRange(preferred, unused, confirmed);
        _db.Diplomas.Add(diploma);
        _db.DefenceDatePreferences.Add(new()
        {
            Id = Guid.NewGuid(),
            DiplomaId = diploma.Id,
            DefenceDateOptionId = preferred.Id,
            RequesterUserId = diploma.StudentId,
            RequesterType = DefenceDateRequesterType.Student,
        });
        await _db.SaveChangesAsync();
        SessionSetupPageDto? page = await _setup.GetPageAsync(session.Id);
        Assert.NotNull(page);
        Assert.True(page.AvailableDates.Single(item => item.Id == preferred.Id).IsProtected);
        Assert.True(page.AvailableDates.Single(item => item.Id == confirmed.Id).IsProtected);
        Assert.False(page.AvailableDates.Single(item => item.Id == unused.Id).IsProtected);
        await Assert.ThrowsAsync<DomainException>(() => _setup.SaveDefenceDatesAsync(session.Id, new([unused.Date])));
        await Assert.ThrowsAsync<DomainException>(() => _setup.SaveDefenceDatesAsync(session.Id, new([preferred.Date, unused.Date])));
        await Assert.ThrowsAsync<DomainException>(() => _setup.SaveDefenceDatesAsync(session.Id, new([preferred.Date, preferred.Date])));
        await _setup.SaveDefenceDatesAsync(session.Id, new([preferred.Date, confirmed.Date, new(2026, 6, 4)]));
        page = await _setup.GetPageAsync(session.Id);
        Assert.NotNull(page);
        Assert.Equal(3, page.AvailableDates.Count);
        Assert.DoesNotContain(page.AvailableDates, item => item.Id == unused.Id);
        Assert.Contains(page.AvailableDates, item => item.Date == new DateOnly(2026, 6, 4));
    }

    [Fact]
    public async Task EmptySession_ReturnsEmptyReportAndQueue()
    {
        DefenceSession session = await SeedSessionAsync();
        _db.DefenceDateOptions.Add(new() { Id = Guid.NewGuid(), DefenceSessionId = session.Id, Date = new(2026, 6, 1) });
        await _db.SaveChangesAsync();
        Assert.Empty((await _report.GetReportAsync(session.Id))!.Items);
        DefenceDatePreferenceQueueDto? queue = await _queue.GetQueueAsync(session.Id);
        Assert.NotNull(queue);
        Assert.Empty(queue.Items);
        Assert.Single(queue.AvailableDates);
    }

    [Fact]
    public async Task Report_MapsAdmittedDiplomasAndEscapesCsv()
    {
        DefenceSession session = await SeedSessionAsync();
        Guid groupId = Guid.NewGuid();
        Guid studentId = Guid.NewGuid();
        Guid supervisorId = Guid.NewGuid();
        Guid reviewerId = Guid.NewGuid();
        _db.StudyGroups.Add(new() { Id = groupId, DefenceSessionId = session.Id, Name = "КІ-1" });
        _db.Users.AddRange(
            new ApplicationUser { Id = studentId, FullName = "Іван, Петро", StudyGroupId = groupId },
            new ApplicationUser { Id = supervisorId, FullName = "Керівник" },
            new ApplicationUser { Id = reviewerId, FullName = "Рецензент" });
        Diploma admitted = new()
        {
            Id = Guid.NewGuid(),
            DefenceSessionId = session.Id,
            StudentId = studentId,
            SupervisorId = supervisorId,
            ReviewerId = reviewerId,
            AdmissionStatus = DiplomaAdmissionStatus.Admitted,
            DefenceDate = new(2026, 6, 1),
        };
        _db.Diplomas.AddRange(admitted,
            new Diploma { Id = Guid.NewGuid(), DefenceSessionId = session.Id, StudentId = Guid.NewGuid(), AdmissionStatus = DiplomaAdmissionStatus.Admitted },
            new Diploma { Id = Guid.NewGuid(), DefenceSessionId = session.Id, StudentId = Guid.NewGuid() });
        _db.DiplomaTopicVersions.Add(new()
        {
            Id = Guid.NewGuid(),
            DiplomaId = admitted.Id,
            VersionNumber = 1,
            Title = "Тема \"А\"",
            Status = TopicVersionStatus.Approved,
        });
        await _db.SaveChangesAsync();
        AdmittedReportDto? report = await _report.GetReportAsync(session.Id);
        Assert.NotNull(report);
        Assert.Equal(2, report.Items.Count);
        AdmittedReportItemDto item = Assert.Single(report.Items, row => row.StudentFullName == "Іван, Петро");
        Assert.Equal("КІ-1", item.StudyGroupName);
        Assert.Equal("Керівник", item.SupervisorName);
        Assert.Equal("Рецензент", item.ReviewerName);
        Assert.Equal("Тема \"А\"", item.TopicTitle);
        Assert.Contains(report.Items, row => row.StudentFullName == "—" && row.SupervisorName == "—" && row.ReviewerName == null);
        byte[] bytes = await _report.ExportCsvAsync(session.Id);
        string csv = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("\"Іван, Петро\"", csv, StringComparison.Ordinal);
        Assert.Contains("\"Тема \"\"А\"\"\"", csv, StringComparison.Ordinal);
        Assert.Contains("2026-06-01", csv, StringComparison.Ordinal);
        Assert.Equal(System.Text.Encoding.UTF8.GetPreamble(), bytes.Take(3));
    }

    [Fact]
    public async Task Queue_MapsRequestersAndConfirmedDatesWithinSession()
    {
        DefenceSession session = await SeedSessionAsync();
        Guid studentId = Guid.NewGuid();
        Guid supervisorId = Guid.NewGuid();
        _db.Users.AddRange(new ApplicationUser { Id = studentId, FullName = "Студент" },
            new ApplicationUser { Id = supervisorId, FullName = "Керівник" });
        DefenceDateOption option = new() { Id = Guid.NewGuid(), DefenceSessionId = session.Id, Date = new(2026, 6, 1) };
        Diploma diploma = new() { Id = Guid.NewGuid(), DefenceSessionId = session.Id, StudentId = studentId, DefenceDate = new(2026, 6, 2) };
        _db.DefenceDateOptions.Add(option);
        _db.Diplomas.Add(diploma);
        _db.DefenceDatePreferences.Add(new()
        {
            Id = Guid.NewGuid(),
            DiplomaId = diploma.Id,
            DefenceDateOptionId = option.Id,
            RequesterUserId = supervisorId,
            RequesterType = DefenceDateRequesterType.Supervisor,
            RequestedAt = DateTimeOffset.UtcNow,
        });
        await _db.SaveChangesAsync();
        DefenceDatePreferenceQueueDto? queue = await _queue.GetQueueAsync(session.Id);
        Assert.NotNull(queue);
        DefenceDatePreferenceItemDto item = Assert.Single(queue.Items);
        Assert.Equal("Студент", item.StudentFullName);
        Assert.Equal("Керівник", item.RequesterName);
        Assert.Equal("Керівник", item.RequesterTypeLabel);
        Assert.Equal(diploma.DefenceDate, item.ConfirmedDefenceDate);
        Assert.Equal(option.Date, item.PreferredDate);
    }

    public void Dispose() => _db.Dispose();

    private async Task<DefenceSession> SeedSessionAsync()
    {
        DefenceSession session = new()
        {
            Id = Guid.NewGuid(),
            Year = 2026,
            Type = DefenceSessionType.Master,
            Status = DefenceSessionStatus.Active,
            DepartmentId = Guid.NewGuid(),
        };
        _db.DefenceSessions.Add(session);
        await _db.SaveChangesAsync();
        return session;
    }
}
