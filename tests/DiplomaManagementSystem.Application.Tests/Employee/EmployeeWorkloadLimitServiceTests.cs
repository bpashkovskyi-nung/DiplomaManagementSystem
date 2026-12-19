using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class EmployeeWorkloadLimitServiceTests
{
    [Fact]
    public async Task EnsureCanAssignSupervisorAsync_WhenLimitReached_Throws()
    {
        var studyGroupId = Guid.NewGuid();
        var supervisorId = Guid.NewGuid();
        var diplomaId = Guid.NewGuid();

        FakeWorkloadLimitQueries queries = new()
        {
            StudyGroupId = studyGroupId,
            SupervisorLimit = 1,
            ConfirmedSupervisorCount = 1,
        };

        EmployeeWorkloadLimitService service = new(queries);

        DomainException exception = await Assert.ThrowsAsync<DomainException>(() =>
            service.EnsureCanAssignSupervisorAsync(supervisorId, diplomaId, CancellationToken.None));

        Assert.Equal(EmployeeWorkloadLimitMessages.SupervisorLimitReached, exception.Message);
        Assert.Equal(diplomaId, queries.LastExcludedSupervisorDiplomaId);
    }

    [Fact]
    public async Task EnsureCanAssignSupervisorAsync_WhenBelowLimit_DoesNotThrow()
    {
        FakeWorkloadLimitQueries queries = new()
        {
            StudyGroupId = Guid.NewGuid(),
            SupervisorLimit = 2,
            ConfirmedSupervisorCount = 1,
        };

        EmployeeWorkloadLimitService service = new(queries);

        await service.EnsureCanAssignSupervisorAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);
    }

    [Fact]
    public async Task EnsureCanAssignSupervisorAsync_WhenNoLimit_DoesNotThrow()
    {
        FakeWorkloadLimitQueries queries = new() { StudyGroupId = Guid.NewGuid() };
        EmployeeWorkloadLimitService service = new(queries);

        await service.EnsureCanAssignSupervisorAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);
    }

    [Fact]
    public async Task EnsureCanAssignSupervisorAsync_WhenStudentHasNoGroup_Throws()
    {
        FakeWorkloadLimitQueries queries = new();
        EmployeeWorkloadLimitService service = new(queries);

        DomainException exception = await Assert.ThrowsAsync<DomainException>(() =>
            service.EnsureCanAssignSupervisorAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(EmployeeWorkloadLimitMessages.StudentStudyGroupRequired, exception.Message);
    }

    [Fact]
    public async Task EnsureCanAssignReviewerAsync_WhenLimitReached_Throws()
    {
        FakeWorkloadLimitQueries queries = new()
        {
            StudyGroupId = Guid.NewGuid(),
            ReviewerLimit = 1,
            ReviewerAssignmentCount = 1,
        };

        EmployeeWorkloadLimitService service = new(queries);

        DomainException exception = await Assert.ThrowsAsync<DomainException>(() =>
            service.EnsureCanAssignReviewerAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(EmployeeWorkloadLimitMessages.ReviewerLimitReached, exception.Message);
    }

    [Fact]
    public async Task EnsureCanAssignReviewerAsync_WhenNoLimit_Throws()
    {
        FakeWorkloadLimitQueries queries = new() { StudyGroupId = Guid.NewGuid() };
        EmployeeWorkloadLimitService service = new(queries);

        DomainException exception = await Assert.ThrowsAsync<DomainException>(() =>
            service.EnsureCanAssignReviewerAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(EmployeeWorkloadLimitMessages.ReviewerLimitNotSet, exception.Message);
    }

    [Fact]
    public async Task CanStudentRequestSupervisorAsync_WhenNoLimit_ReturnsFalse()
    {
        EmployeeWorkloadLimitService service = new(new FakeWorkloadLimitQueries());

        bool canRequest = await service.CanStudentRequestSupervisorAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken: CancellationToken.None);

        Assert.False(canRequest);
    }

    [Fact]
    public async Task CanStudentRequestSupervisorAsync_WhenLimitHasCapacity_ReturnsTrue()
    {
        EmployeeWorkloadLimitService service = new(new FakeWorkloadLimitQueries
        {
            SupervisorLimit = 2,
            ConfirmedSupervisorCount = 1,
        });

        bool canRequest = await service.CanStudentRequestSupervisorAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken: CancellationToken.None);

        Assert.True(canRequest);
    }

    [Fact]
    public async Task IsSupervisorLimitFullAsync_WhenNoLimitConfigured_ReturnsFalse()
    {
        EmployeeWorkloadLimitService service = new(new FakeWorkloadLimitQueries());

        bool isFull = await service.IsSupervisorLimitFullAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            CancellationToken.None);

        Assert.False(isFull);
    }

    [Fact]
    public async Task IsSupervisorLimitFullAsync_WhenConfirmedReachedLimit_ReturnsTrue()
    {
        EmployeeWorkloadLimitService service = new(new FakeWorkloadLimitQueries
        {
            SupervisorLimit = 2,
            ConfirmedSupervisorCount = 2,
        });

        bool isFull = await service.IsSupervisorLimitFullAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            CancellationToken.None);

        Assert.True(isFull);
    }

    [Fact]
    public async Task IsSupervisorLimitFullAsync_WhenBelowLimit_ReturnsFalse()
    {
        EmployeeWorkloadLimitService service = new(new FakeWorkloadLimitQueries
        {
            SupervisorLimit = 2,
            ConfirmedSupervisorCount = 1,
        });

        bool isFull = await service.IsSupervisorLimitFullAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            CancellationToken.None);

        Assert.False(isFull);
    }

    [Fact]
    public async Task EnsureStudentCanRequestSupervisorAsync_WhenLimitZero_Throws()
    {
        EmployeeWorkloadLimitService service = new(new FakeWorkloadLimitQueries
        {
            StudyGroupId = Guid.NewGuid(),
            SupervisorLimit = 0,
        });

        DomainException exception = await Assert.ThrowsAsync<DomainException>(() =>
            service.EnsureStudentCanRequestSupervisorAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                CancellationToken.None));

        Assert.Equal(EmployeeWorkloadLimitMessages.SupervisorNotAvailableForStudent, exception.Message);
    }

    [Fact]
    public async Task ReviewerOptions_IncludeCurrentAndAvailableOnly()
    {
        Guid current = Guid.NewGuid();
        Guid available = Guid.NewGuid();
        Guid full = Guid.NewGuid();
        FakeWorkloadLimitQueries queries = new()
        {
            StudyGroupId = Guid.NewGuid(),
            ReviewerLoads = new Dictionary<Guid, ReviewerGroupLoad>
            {
                [current] = new(2, 2),
                [available] = new(1, 3),
                [full] = new(3, 3),
            },
        };
        EmployeeWorkloadLimitService service = new(queries);
        IReadOnlyList<ReviewerAssignmentOptionDto> options = await service.ListReviewerOptionsAsync(
            Guid.NewGuid(), current, [
                new(current, "А", "a@test.com"),
                new(available, "Б", "b@test.com"),
                new(full, "В", "c@test.com"),
                new(Guid.NewGuid(), "Г", "d@test.com"),
            ]);
        Assert.Equal(2, options.Count);
        Assert.Contains(options, option => option.EmployeeId == current);
        Assert.Contains(options, option => option.EmployeeId == available);
        Assert.DoesNotContain(options, option => option.EmployeeId == full);
        Assert.Equal((0, null), await service.GetSupervisorCapacityAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public async Task CapacityAndAssignments_ExcludeCurrentDiploma()
    {
        Guid diplomaId = Guid.NewGuid();
        FakeWorkloadLimitQueries queries = new()
        {
            StudyGroupId = Guid.NewGuid(),
            SupervisorLimit = 2,
            ReviewerLimit = 2,
            ConfirmedSupervisorCount = 1,
            ReviewerAssignmentCount = 1,
        };
        EmployeeWorkloadLimitService service = new(queries);
        await service.EnsureCanAssignSupervisorAsync(Guid.NewGuid(), diplomaId);
        await service.EnsureCanAssignReviewerAsync(Guid.NewGuid(), diplomaId);
        Assert.Equal(diplomaId, queries.LastExcludedSupervisorDiplomaId);
        Assert.Equal(diplomaId, queries.LastExcludedReviewerDiplomaId);
        Assert.Equal((1, 2), await service.GetSupervisorCapacityAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    private sealed class FakeWorkloadLimitQueries : IEmployeeWorkloadLimitQueries
    {
        public Guid? StudyGroupId { get; init; }

        public int? SupervisorLimit { get; init; }

        public int? ReviewerLimit { get; init; }

        public int ConfirmedSupervisorCount { get; init; }

        public int ReviewerAssignmentCount { get; init; }

        public IReadOnlyDictionary<Guid, ReviewerGroupLoad> ReviewerLoads { get; init; } =
            new Dictionary<Guid, ReviewerGroupLoad>();

        public Guid? LastExcludedSupervisorDiplomaId { get; private set; }

        public Guid? LastExcludedReviewerDiplomaId { get; private set; }

        public Task<Guid?> GetStudyGroupIdForDiplomaAsync(
            Guid diplomaId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(StudyGroupId);

        public Task<int?> GetSupervisorLimitAsync(
            Guid studyGroupId,
            Guid employeeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(SupervisorLimit);

        public Task<int?> GetReviewerLimitAsync(
            Guid studyGroupId,
            Guid employeeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ReviewerLimit);

        public Task<int> CountConfirmedSupervisorStudentsAsync(
            Guid studyGroupId,
            Guid employeeId,
            Guid? excludeDiplomaId = null,
            CancellationToken cancellationToken = default)
        {
            LastExcludedSupervisorDiplomaId = excludeDiplomaId;
            return Task.FromResult(ConfirmedSupervisorCount);
        }

        public Task<IReadOnlyDictionary<Guid, ReviewerGroupLoad>> GetReviewerLoadsForGroupAsync(
            Guid studyGroupId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ReviewerLoads);

        public Task<int> CountReviewerAssignmentsAsync(
            Guid studyGroupId,
            Guid employeeId,
            Guid? excludeDiplomaId = null,
            CancellationToken cancellationToken = default)
        {
            LastExcludedReviewerDiplomaId = excludeDiplomaId;
            return Task.FromResult(ReviewerAssignmentCount);
        }
    }
}
