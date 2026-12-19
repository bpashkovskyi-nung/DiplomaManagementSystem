using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DepartmentDiplomaTimelineCoverageTests
{
    [Theory]
    [InlineData(DefenceSessionStatus.Active, true)]
    [InlineData(DefenceSessionStatus.Archived, false)]
    public async Task GetTimelineAsync_AssignedSupervisor_MapsStudentAndUploadPermissions(
        DefenceSessionStatus status, bool canUpload)
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid student = Guid.NewGuid();
        Guid supervisor = Guid.NewGuid();
        Guid reviewer = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diploma,
            StudentId = student,
            SupervisorId = supervisor,
            ReviewerId = reviewer,
            DefenceSession = new DefenceSession { Id = Guid.NewGuid(), DepartmentId = department, Status = status },
        });
        await db.SaveChangesAsync();
        IDepartmentAuthorizationService auth = WorkflowBoundaryTests.Stub.Make<IDepartmentAuthorizationService>((_, _) =>
            Task.FromResult(true));
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, _) =>
            method.Name switch
            {
                nameof(IUserDisplayQueries.LoadUsersAsync) => Task.FromResult(new Dictionary<Guid, ApplicationUser>
                {
                    [student] = new() { Id = student, FullName = "Student", Email = "student@example.invalid" },
                    [supervisor] = new() { Id = supervisor, FullName = "Supervisor" },
                    [reviewer] = new() { Id = reviewer, FullName = "Reviewer" },
                }),
                nameof(IUserDisplayQueries.LoadStudentDisplaysAsync) => Task.FromResult(new Dictionary<Guid, StudentDisplayInfo>
                {
                    [student] = new("Student", "Group"),
                }),
                nameof(IUserDisplayQueries.LoadFullNamesAsync) => Task.FromResult(new Dictionary<Guid, string>()),
                _ => throw new InvalidOperationException(method.Name),
            });
        IDiplomaCommentQueries comments = WorkflowBoundaryTests.Stub.Make<IDiplomaCommentQueries>((_, _) =>
            Task.FromResult(new List<DiplomaComment>()));
        IDiplomaDocumentService documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((_, _) =>
            Task.FromResult(new DiplomaDocumentsBundleDto([], null, null, null)));
        var timeline = await new DepartmentDiplomaReadService(db, users, comments, documents, auth, null!)
            .GetTimelineAsync(supervisor, diploma);
        Assert.NotNull(timeline);
        Assert.Equal("Student", timeline.StudentFullName);
        Assert.Equal("Group", timeline.StudyGroupName);
        Assert.Equal(canUpload, timeline.CanUploadSupervisorFeedback);
        Assert.False(timeline.CanUploadExternalReview);
    }
}
