using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee.Contracts;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentDiplomaReadCoverageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetMyDiplomaAsync_NoDiploma_ReturnsSessionContextWhenAvailable(bool hasSession)
    {
        Guid student = Guid.NewGuid();
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindLatestForStudentReadAsync), method.Name);
            Assert.Equal(student, args[0]);
            return Task.FromResult<Diploma?>(null);
        });
        DefenceSessionSummary? session = hasSession
            ? new DefenceSessionSummary(Guid.NewGuid(), 2026, DefenceSessionType.Master, 1)
            : null;
        IDefenceSessionQueries sessions = WorkflowBoundaryTests.Stub.Make<IDefenceSessionQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDefenceSessionQueries.FindForStudentAsync), method.Name);
            Assert.Equal(student, args[0]);
            return Task.FromResult(session);
        });
        StudentDiplomaService service = new(null!, diplomas, null!, null!, null!, null!, sessions, null!,
            null!, null!, null!, null!, null!, null!, null!, null!, null!);

        var result = await service.GetMyDiplomaAsync(student);

        Assert.False(result.Header.HasDiploma);
        Assert.Null(result.Header.DiplomaId);
        Assert.Equal(session?.Type, result.Header.SessionType);
        Assert.Equal(hasSession, result.Header.SessionLabel is not null);
        Assert.Empty(result.History.TopicVersions);
        Assert.Empty(result.SupervisorPool);
        Assert.Null(result.State);
    }

    [Fact]
    public async Task GetMyDiplomaAsync_Populated_OrdersHistoryAndFiltersSupervisorCapacity()
    {
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Guid missing = Guid.NewGuid();
        Guid group = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Guid eligible = Guid.NewGuid();
        Guid full = Guid.NewGuid();
        DateTimeOffset time = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            SupervisorId = supervisor,
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Confirmed,
            DefenceSession = new DefenceSession
            {
                Id = Guid.NewGuid(),
                DepartmentId = department,
                Year = 2026,
                Type = DefenceSessionType.Master,
                Status = DefenceSessionStatus.Active
            },
            TopicVersions =
            [
                new DiplomaTopicVersion { Id = Guid.NewGuid(), VersionNumber = 1, Title = "Old", Status = TopicVersionStatus.Rejected, ReviewedById = missing },
                new DiplomaTopicVersion { Id = Guid.NewGuid(), VersionNumber = 3, Title = "Approved", Status = TopicVersionStatus.Approved, ReviewedById = reviewer, SupervisorReviewedById = supervisor },
                new DiplomaTopicVersion { Id = Guid.NewGuid(), VersionNumber = 2, Title = "Middle", Status = TopicVersionStatus.Superseded }
            ],
            AdmissionStepAttempts =
            [
                new DiplomaAdmissionStepAttempt { Id = Guid.NewGuid(), AttemptNumber = 2, RecordedAt = time, RecordedById = supervisor, IsSecretaryOverride = true },
                new DiplomaAdmissionStepAttempt { Id = Guid.NewGuid(), AttemptNumber = 1, RecordedAt = time, RecordedById = missing },
                new DiplomaAdmissionStepAttempt { Id = Guid.NewGuid(), AttemptNumber = 1, RecordedAt = time.AddDays(-1), RecordedById = reviewer }
            ]
        };
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        List<Guid> capacityChecks = [];
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, args) =>
        {
            switch (method.Name)
            {
                case nameof(IUserDisplayQueries.LoadUsersAsync):
                    Assert.Equal(new[] { student, supervisor, reviewer, missing }.Order(), ((IReadOnlyCollection<Guid>)args[0]!).Order());
                    return Task.FromResult(new Dictionary<Guid, ApplicationUser>
                    {
                        [student] = new() { Id = student, StudyGroupId = group, FullName = "Student" },
                        [supervisor] = new() { Id = supervisor, FullName = "Supervisor" },
                        [reviewer] = new() { Id = reviewer, FullName = "Reviewer" }
                    });
                case nameof(IUserDisplayQueries.LoadEmployeeOptionsForDepartmentAsync):
                    Assert.Equal(department, args[0]);
                    return Task.FromResult(new List<UserOption> { new(full, "Full", "full@example.invalid"), new(eligible, "Available", "available@example.invalid") });
                case nameof(IUserDisplayQueries.LoadFullNamesAsync):
                    return Task.FromResult(new Dictionary<Guid, string> { [supervisor] = "Supervisor" });
                default: throw new InvalidOperationException(method.Name);
            }
        });
        var limits = WorkflowBoundaryTests.Stub.Make<IEmployeeWorkloadLimitService>((method, args) =>
        {
            Assert.Equal(nameof(IEmployeeWorkloadLimitService.CanStudentRequestSupervisorAsync), method.Name);
            Assert.Equal(group, args[0]);
            Assert.Equal(diploma.Id, args[2]);
            Guid employee = (Guid)args[1]!;
            capacityChecks.Add(employee);
            return Task.FromResult(employee == eligible);
        });
        var comments = WorkflowBoundaryTests.Stub.Make<IDiplomaCommentQueries>((_, _) =>
            Task.FromResult(new List<DiplomaComment> { new() { AuthorId = supervisor, Body = "Known", CreatedAt = time }, new() { AuthorId = missing, Body = "Unknown", CreatedAt = time } }));
        var documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((method, _) => method.Name switch
        {
            nameof(IDiplomaDocumentService.HasStudentWorkAsync) => Task.FromResult(true),
            nameof(IDiplomaDocumentService.GetDocumentsAsync) => Task.FromResult(new DiplomaDocumentsBundleDto([], null, null, null, [])),
            _ => throw new InvalidOperationException(method.Name)
        });
        StudentDiplomaService service = new(null!, diplomas, users, null!, null!, comments, null!, null!,
            null!, new DiplomaTopicService(), null!, null!, null!, documents, limits, null!, null!);

        var result = await service.GetMyDiplomaAsync(student);

        Assert.Equal(diploma.Id, result.Header.DiplomaId);
        Assert.Equal("Supervisor", result.Assignments.SupervisorName);
        Assert.Equal("Approved", result.Assignments.CurrentTopicTitle);
        Assert.Equal(new[] { 3, 2, 1 }, result.History.TopicVersions.Select(v => v.VersionNumber));
        Assert.Equal("Reviewer", result.History.TopicVersions[0].ReviewedByName);
        Assert.Equal("Supervisor", result.History.TopicVersions[0].SupervisorReviewedByName);
        Assert.Null(result.History.TopicVersions[2].ReviewedByName);
        Assert.Equal(new[] { "Reviewer", "—", "Supervisor" }, result.History.Attempts!.Select(a => a.RecordedByName));
        Assert.True(result.History.Attempts![2].IsSecretaryOverride);
        Assert.Equal(new[] { "Supervisor", "—" }, result.History.Comments.Select(c => c.AuthorName));
        Assert.Equal(eligible, Assert.Single(result.SupervisorPool).Id);
        Assert.Equal(new[] { full, eligible }, capacityChecks);
        Assert.NotNull(result.WorkflowProgress);
        Assert.NotNull(result.Documents);
    }
}
