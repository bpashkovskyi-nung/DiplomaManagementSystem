using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;
using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Tests.Departments;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Infrastructure.Persistence.Queries;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Admin;

public sealed class EmployeeWorkloadLimitAdminServiceTests : IDisposable
{
    private readonly ApplicationDbContext _dbContext;
    private readonly TestDepartmentContext _departmentContext;
    private readonly EmployeeWorkloadLimitAdminService _service;
    private readonly Guid _departmentId;
    private readonly Guid _specialtyId;

    public EmployeeWorkloadLimitAdminServiceTests()
    {
        DbContextOptions<ApplicationDbContext> options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _dbContext = new ApplicationDbContext(options);
        _departmentContext = new TestDepartmentContext();
        (_departmentId, _specialtyId) = OrganizationTestData.SeedDepartmentWithSpecialtyAsync(_dbContext)
            .GetAwaiter()
            .GetResult();
        _departmentContext.CurrentDepartmentId = _departmentId;

        UserDisplayQueries userDisplayQueries = new(_dbContext);
        TestDepartmentAuthorizationService departmentAuthorization = new(_dbContext);
        CurrentDepartmentResolver resolver = new(_departmentContext, departmentAuthorization, _dbContext);
        _service = new EmployeeWorkloadLimitAdminService(
            _dbContext,
            userDisplayQueries,
            resolver,
            departmentAuthorization);
    }

    [Fact]
    public async Task GetPageAsync_WhenSessionMissing_ReturnsNull()
    {
        EmployeeWorkloadLimitsPageDto? page = await _service.GetPageAsync(Guid.NewGuid());

        Assert.Null(page);
    }

    [Fact]
    public async Task GetPageAsync_ReturnsEmployeesWithCountsAndLimitsPerGroup()
    {
        (Guid sessionId, Guid groupId) = await SeedSessionWithGroupAsync();
        Guid employeeId = await SeedEmployeeAsync("Петро Петренко");
        await SeedDiplomaAsync(sessionId, groupId, employeeId, supervisorConfirmed: true, reviewerId: employeeId);

        await _service.SetLimitAsync(new SetEmployeeWorkloadLimitDto(sessionId, groupId, employeeId, 5, 3));

        EmployeeWorkloadLimitsPageDto? page = await _service.GetPageAsync(sessionId);

        Assert.NotNull(page);
        Assert.Contains(page.Groups, group => group.StudyGroupId == groupId);
        EmployeeWorkloadLimitRowDto row = Assert.Single(page.Rows, item => item.EmployeeId == employeeId);
        EmployeeWorkloadLimitCellDto cell = Assert.Single(row.Cells, item => item.StudyGroupId == groupId);
        Assert.Equal(5, cell.MaxSupervisorStudents);
        Assert.Equal(3, cell.MaxReviewerStudents);
        Assert.Equal(1, cell.ConfirmedSupervisorCount);
        Assert.Equal(1, cell.ReviewerAssignmentCount);
    }

    [Fact]
    public async Task GetPageAsync_ExcludesEmployeesFromOtherDepartment()
    {
        (Guid sessionId, _) = await SeedSessionWithGroupAsync();
        Guid localEmployeeId = await SeedEmployeeAsync("Локальний");
        Guid otherDepartmentId = await OrganizationTestData.SeedDepartmentAsync(_dbContext, "Ф2", "К2");
        await SeedEmployeeAsync("Чужий", otherDepartmentId);

        EmployeeWorkloadLimitsPageDto? page = await _service.GetPageAsync(sessionId);

        Assert.NotNull(page);
        Assert.Contains(page.Rows, row => row.EmployeeId == localEmployeeId);
        Assert.DoesNotContain(page.Rows, row => row.FullName == "Чужий");
    }

    [Fact]
    public async Task SetLimitAsync_CreatesAndUpdatesRow()
    {
        (Guid sessionId, Guid groupId) = await SeedSessionWithGroupAsync();
        Guid employeeId = await SeedEmployeeAsync("Олена Коваленко");

        await _service.SetLimitAsync(new SetEmployeeWorkloadLimitDto(sessionId, groupId, employeeId, 2, 1));
        await _service.SetLimitAsync(new SetEmployeeWorkloadLimitDto(sessionId, groupId, employeeId, 4, 2));

        EmployeeGroupWorkloadLimit? limit = await _dbContext.EmployeeGroupWorkloadLimits.SingleOrDefaultAsync(
            row => row.StudyGroupId == groupId && row.EmployeeId == employeeId);

        Assert.NotNull(limit);
        Assert.Equal(4, limit.MaxSupervisorStudents);
        Assert.Equal(2, limit.MaxReviewerStudents);
    }

    [Fact]
    public async Task SetLimitAsync_WhenBothNull_RemovesRow()
    {
        (Guid sessionId, Guid groupId) = await SeedSessionWithGroupAsync();
        Guid employeeId = await SeedEmployeeAsync("Іван Коваль");

        await _service.SetLimitAsync(new SetEmployeeWorkloadLimitDto(sessionId, groupId, employeeId, 1, 1));
        await _service.SetLimitAsync(new SetEmployeeWorkloadLimitDto(sessionId, groupId, employeeId, null, null));

        Assert.False(await _dbContext.EmployeeGroupWorkloadLimits.AnyAsync(
            row => row.StudyGroupId == groupId && row.EmployeeId == employeeId));
    }

    [Fact]
    public async Task SetLimitAsync_WhenSessionMissing_Throws()
    {
        Guid employeeId = await SeedEmployeeAsync("Петро Петренко");

        await Assert.ThrowsAsync<DomainException>(() =>
            _service.SetLimitAsync(new SetEmployeeWorkloadLimitDto(Guid.NewGuid(), Guid.NewGuid(), employeeId, 1, null)));
    }

    [Fact]
    public async Task SetLimitAsync_WhenEmployeeFromOtherDepartment_Throws()
    {
        (Guid sessionId, Guid groupId) = await SeedSessionWithGroupAsync();
        Guid otherDepartmentId = await OrganizationTestData.SeedDepartmentAsync(_dbContext, "Ф2", "К2");
        Guid otherEmployeeId = await SeedEmployeeAsync("Чужий", otherDepartmentId);

        await Assert.ThrowsAsync<DomainException>(() =>
            _service.SetLimitAsync(new SetEmployeeWorkloadLimitDto(sessionId, groupId, otherEmployeeId, 1, null)));
    }

    [Fact]
    public async Task SetLimitAsync_WhenEmployeeMissing_Throws()
    {
        (Guid sessionId, Guid groupId) = await SeedSessionWithGroupAsync();

        await Assert.ThrowsAsync<DomainException>(() =>
            _service.SetLimitAsync(new SetEmployeeWorkloadLimitDto(sessionId, groupId, Guid.NewGuid(), 1, null)));
    }

    [Fact]
    public async Task SetLimitsBatchAsync_UpsertsLimitsForEachGroup()
    {
        (Guid sessionId, Guid firstGroupId) = await SeedSessionWithGroupAsync();
        var secondGroupId = Guid.NewGuid();
        _dbContext.StudyGroups.Add(new StudyGroup
        {
            Id = secondGroupId,
            Name = "КН-42",
            DefenceSessionId = sessionId,
            SpecialtyId = _specialtyId,
            StudyForm = "очної форми навчання",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await _dbContext.SaveChangesAsync();
        Guid employeeId = await SeedEmployeeAsync("Марія Коваль");

        await _service.SetLimitsBatchAsync(new SetEmployeeWorkloadLimitsBatchDto(
            sessionId,
            [
                new SetEmployeeWorkloadLimitItemDto(firstGroupId, employeeId, 2, 1),
                new SetEmployeeWorkloadLimitItemDto(secondGroupId, employeeId, 4, 3),
            ]));

        List<EmployeeGroupWorkloadLimit> limits = await _dbContext.EmployeeGroupWorkloadLimits
            .Where(limit => limit.EmployeeId == employeeId)
            .ToListAsync();
        Assert.Equal(2, limits.Count);
        EmployeeGroupWorkloadLimit first = Assert.Single(limits, limit => limit.StudyGroupId == firstGroupId);
        EmployeeGroupWorkloadLimit second = Assert.Single(limits, limit => limit.StudyGroupId == secondGroupId);
        Assert.Equal(2, first.MaxSupervisorStudents);
        Assert.Equal(1, first.MaxReviewerStudents);
        Assert.Equal(4, second.MaxSupervisorStudents);
        Assert.Equal(3, second.MaxReviewerStudents);
    }

    [Fact]
    public async Task SetLimitsBatchAsync_WhenGroupBelongsToAnotherSession_Throws()
    {
        (Guid sessionId, _) = await SeedSessionWithGroupAsync();
        (Guid otherSessionId, Guid otherGroupId) = await SeedSessionWithGroupAsync();
        Guid employeeId = await SeedEmployeeAsync("Марія Коваль");

        await Assert.ThrowsAsync<DomainException>(() =>
            _service.SetLimitsBatchAsync(new SetEmployeeWorkloadLimitsBatchDto(
                sessionId,
                [new SetEmployeeWorkloadLimitItemDto(otherGroupId, employeeId, 2, 0)])));

        Assert.Equal(otherSessionId, (await _dbContext.StudyGroups.FindAsync(otherGroupId))!.DefenceSessionId);
        Assert.False(await _dbContext.EmployeeGroupWorkloadLimits.AnyAsync());
    }

    private async Task<(Guid SessionId, Guid GroupId)> SeedSessionWithGroupAsync()
    {
        var sessionId = Guid.NewGuid();
        _dbContext.DefenceSessions.Add(new DefenceSession
        {
            Id = sessionId,
            Year = 2026,
            Type = DefenceSessionType.Bachelor,
            Semester = 1,
            Status = DefenceSessionStatus.Active,
            DepartmentId = _departmentId,
            CreatedAt = DateTimeOffset.UtcNow,
        });

        var groupId = Guid.NewGuid();
        _dbContext.StudyGroups.Add(new StudyGroup
        {
            Id = groupId,
            Name = "КН-41",
            DefenceSessionId = sessionId,
            SpecialtyId = _specialtyId,
            StudyForm = "очної форми навчання",
            CreatedAt = DateTimeOffset.UtcNow,
        });

        await _dbContext.SaveChangesAsync();
        return (sessionId, groupId);
    }

    private async Task<Guid> SeedEmployeeAsync(string fullName, Guid? departmentId = null)
    {
        var employeeId = Guid.NewGuid();
        string email = $"{employeeId:N}@test.local";
        Guid targetDepartmentId = departmentId ?? _departmentId;
        _dbContext.Users.Add(new ApplicationUser
        {
            Id = employeeId,
            Email = email,
            UserName = email,
            FullName = fullName,
            UserKind = UserKind.Employee,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        _dbContext.DepartmentEmployees.Add(new DepartmentEmployee
        {
            Id = Guid.NewGuid(),
            DepartmentId = targetDepartmentId,
            UserId = employeeId,
            FullName = fullName,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await _dbContext.SaveChangesAsync();
        return employeeId;
    }

    private async Task<Guid> SeedDiplomaAsync(
        Guid sessionId,
        Guid groupId,
        Guid employeeId,
        bool supervisorConfirmed,
        Guid? reviewerId)
    {
        var studentId = Guid.NewGuid();
        string email = $"{studentId:N}@student.test";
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
            SupervisorId = employeeId,
            SupervisorAssignmentStatus = supervisorConfirmed
                ? SupervisorAssignmentStatus.Confirmed
                : SupervisorAssignmentStatus.Pending,
            ReviewerId = reviewerId,
            ReviewAssignmentStatus = reviewerId.HasValue
                ? ReviewAssignmentStatus.Assigned
                : ReviewAssignmentStatus.NotAssigned,
            LifecycleStatus = DiplomaLifecycleStatus.TopicApproved,
            AdmissionStatus = DiplomaAdmissionStatus.NotAdmitted,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await _dbContext.SaveChangesAsync();
        return diplomaId;
    }

    public void Dispose() => _dbContext.Dispose();

    private sealed class TestDepartmentAuthorizationService(ApplicationDbContext dbContext)
        : IDepartmentAuthorizationService
    {
        public Task<bool> IsSuperAdminAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<Guid>> GetAdminDepartmentIdsAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetEmployeeDepartmentIdsAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task EnsureDepartmentAdminAccessAsync(
            Guid userId,
            Guid departmentId,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task EnsureDepartmentEmployeeAccessAsync(
            Guid userId,
            Guid departmentId,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public async Task EnsureSessionInDepartmentAsync(
            Guid sessionId,
            Guid departmentId,
            CancellationToken cancellationToken = default)
        {
            bool belongs = await dbContext.DefenceSessions
                .AsNoTracking()
                .AnyAsync(
                    session => session.Id == sessionId && session.DepartmentId == departmentId,
                    cancellationToken);

            if (!belongs)
            {
                throw new DomainException(DepartmentMessages.SessionNotInDepartment);
            }
        }
    }
}
