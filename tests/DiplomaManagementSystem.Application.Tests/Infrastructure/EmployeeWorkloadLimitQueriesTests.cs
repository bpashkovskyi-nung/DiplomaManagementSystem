using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Infrastructure;

public sealed class EmployeeWorkloadLimitQueriesTests : IDisposable
{
    private readonly ApplicationDbContext _dbContext;
    private readonly EmployeeWorkloadLimitQueries _queries;

    public EmployeeWorkloadLimitQueriesTests()
    {
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _queries = new EmployeeWorkloadLimitQueries(_dbContext);
    }

    [Fact]
    public async Task GetSupervisorLimitAsync_WhenMissing_ReturnsNull()
    {
        Guid groupId = await SeedGroupAsync();
        var employeeId = Guid.NewGuid();

        int? limit = await _queries.GetSupervisorLimitAsync(groupId, employeeId);

        Assert.Null(limit);
    }

    [Fact]
    public async Task CountConfirmedSupervisorStudentsAsync_CountsOnlyConfirmedInGroup()
    {
        (Guid sessionId, Guid groupId, Guid otherGroupId) = await SeedSessionWithGroupsAsync();
        var supervisorId = Guid.NewGuid();
        await SeedDiplomaAsync(sessionId, groupId, supervisorId, SupervisorAssignmentStatus.Confirmed);
        await SeedDiplomaAsync(sessionId, groupId, supervisorId, SupervisorAssignmentStatus.Pending);
        await SeedDiplomaAsync(sessionId, otherGroupId, supervisorId, SupervisorAssignmentStatus.Confirmed);

        int count = await _queries.CountConfirmedSupervisorStudentsAsync(groupId, supervisorId);

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task CountConfirmedSupervisorStudentsAsync_ExcludesDiploma()
    {
        (Guid sessionId, Guid groupId, _) = await SeedSessionWithGroupsAsync();
        var supervisorId = Guid.NewGuid();
        Guid excludedDiplomaId = await SeedDiplomaAsync(sessionId, groupId, supervisorId, SupervisorAssignmentStatus.Confirmed);
        await SeedDiplomaAsync(sessionId, groupId, supervisorId, SupervisorAssignmentStatus.Confirmed);

        int count = await _queries.CountConfirmedSupervisorStudentsAsync(
            groupId,
            supervisorId,
            excludedDiplomaId);

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task CountReviewerAssignmentsAsync_CountsAllAssignedReviewersInGroup()
    {
        (Guid sessionId, Guid groupId, Guid otherGroupId) = await SeedSessionWithGroupsAsync();
        var reviewerId = Guid.NewGuid();
        await SeedDiplomaWithReviewerAsync(sessionId, groupId, reviewerId, ReviewAssignmentStatus.Assigned);
        await SeedDiplomaWithReviewerAsync(sessionId, groupId, reviewerId, ReviewAssignmentStatus.Completed);
        await SeedDiplomaWithReviewerAsync(sessionId, otherGroupId, reviewerId, ReviewAssignmentStatus.Assigned);

        int count = await _queries.CountReviewerAssignmentsAsync(groupId, reviewerId);

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task CountReviewerAssignmentsAsync_ExcludesDiploma()
    {
        (Guid sessionId, Guid groupId, _) = await SeedSessionWithGroupsAsync();
        var reviewerId = Guid.NewGuid();
        Guid excludedDiplomaId = await SeedDiplomaWithReviewerAsync(
            sessionId,
            groupId,
            reviewerId,
            ReviewAssignmentStatus.Assigned);
        await SeedDiplomaWithReviewerAsync(sessionId, groupId, reviewerId, ReviewAssignmentStatus.Assigned);

        int count = await _queries.CountReviewerAssignmentsAsync(groupId, reviewerId, excludedDiplomaId);

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task GetStudyGroupIdForDiplomaAsync_ReturnsStudentGroup()
    {
        (Guid sessionId, Guid groupId, _) = await SeedSessionWithGroupsAsync();
        Guid diplomaId = await SeedDiplomaAsync(sessionId, groupId, Guid.NewGuid(), SupervisorAssignmentStatus.Pending);

        Guid? result = await _queries.GetStudyGroupIdForDiplomaAsync(diplomaId);

        Assert.Equal(groupId, result);
    }

    private async Task<Guid> SeedGroupAsync()
    {
        (_, Guid groupId, _) = await SeedSessionWithGroupsAsync();
        return groupId;
    }

    private async Task<(Guid SessionId, Guid GroupId, Guid OtherGroupId)> SeedSessionWithGroupsAsync()
    {
        var sessionId = Guid.NewGuid();
        _dbContext.DefenceSessions.Add(new DefenceSession
        {
            Id = sessionId,
            Year = 2026,
            Type = DefenceSessionType.Bachelor,
            Semester = 1,
            Status = DefenceSessionStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow,
        });

        var specialtyId = Guid.NewGuid();
        _dbContext.Specialties.Add(new Specialty
        {
            Id = specialtyId,
            DepartmentId = Guid.NewGuid(),
            Code = "123",
            Name = "Спеціальність",
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
        });

        var groupId = Guid.NewGuid();
        var otherGroupId = Guid.NewGuid();
        _dbContext.StudyGroups.AddRange(
            new StudyGroup
            {
                Id = groupId,
                Name = "КН-41",
                DefenceSessionId = sessionId,
                SpecialtyId = specialtyId,
                StudyForm = "очної форми навчання",
                CreatedAt = DateTimeOffset.UtcNow,
            },
            new StudyGroup
            {
                Id = otherGroupId,
                Name = "КН-42",
                DefenceSessionId = sessionId,
                SpecialtyId = specialtyId,
                StudyForm = "очної форми навчання",
                CreatedAt = DateTimeOffset.UtcNow,
            });

        await _dbContext.SaveChangesAsync();
        return (sessionId, groupId, otherGroupId);
    }

    private async Task<Guid> SeedDiplomaAsync(
        Guid sessionId,
        Guid groupId,
        Guid supervisorId,
        SupervisorAssignmentStatus status)
    {
        var studentId = Guid.NewGuid();
        string email = $"{Guid.NewGuid():N}@student.test";
        _dbContext.Users.Add(new ApplicationUser
        {
            Id = studentId,
            Email = email,
            UserName = email,
            FullName = "Student",
            UserKind = UserKind.Student,
            DefenceSessionId = sessionId,
            StudyGroupId = groupId,
            CreatedAt = DateTimeOffset.UtcNow,
        });

        var diplomaId = Guid.NewGuid();
        _dbContext.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            DefenceSessionId = sessionId,
            StudentId = studentId,
            SupervisorId = supervisorId,
            SupervisorAssignmentStatus = status,
            LifecycleStatus = DiplomaLifecycleStatus.AwaitingSupervisor,
            AdmissionStatus = DiplomaAdmissionStatus.NotAdmitted,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await _dbContext.SaveChangesAsync();
        return diplomaId;
    }

    private async Task<Guid> SeedDiplomaWithReviewerAsync(
        Guid sessionId,
        Guid groupId,
        Guid reviewerId,
        ReviewAssignmentStatus status)
    {
        var studentId = Guid.NewGuid();
        string email = $"{Guid.NewGuid():N}@student.test";
        _dbContext.Users.Add(new ApplicationUser
        {
            Id = studentId,
            Email = email,
            UserName = email,
            FullName = "Student",
            UserKind = UserKind.Student,
            DefenceSessionId = sessionId,
            StudyGroupId = groupId,
            CreatedAt = DateTimeOffset.UtcNow,
        });

        var diplomaId = Guid.NewGuid();
        _dbContext.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            DefenceSessionId = sessionId,
            StudentId = studentId,
            ReviewerId = reviewerId,
            ReviewAssignmentStatus = status,
            LifecycleStatus = DiplomaLifecycleStatus.TopicApproved,
            AdmissionStatus = DiplomaAdmissionStatus.NotAdmitted,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await _dbContext.SaveChangesAsync();
        return diplomaId;
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }
}
