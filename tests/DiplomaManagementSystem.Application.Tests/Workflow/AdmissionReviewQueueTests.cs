using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Workflow;

public sealed class AdmissionReviewQueueTests
{
    [Fact]
    public async Task GetReviewerAssignmentsAsync_FiltersCompletedAndMapsWork()
    {
        Guid reviewer = Guid.NewGuid();
        Diploma pending = new() { Id = Guid.NewGuid(), StudentId = Guid.NewGuid(), ReviewAssignmentStatus = ReviewAssignmentStatus.Assigned };
        Diploma completed = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            AdmissionStepAttempts = [new DiplomaAdmissionStepAttempt
            {
                Step = AdmissionStep.ExternalReview, Outcome = CheckpointOutcome.Approved,
            }],
        };
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.ListReviewerQueueAsync), method.Name);
            Assert.Equal(reviewer, args[0]);
            return Task.FromResult(new List<Diploma> { pending, completed });
        });
        IDiplomaDocumentService documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaDocumentService.GetLatestStudentWorkByDiplomaIdsAsync), method.Name);
            Assert.Equal(pending.Id, Assert.Single(Assert.IsAssignableFrom<IReadOnlyCollection<Guid>>(args[0])));
            IReadOnlyDictionary<Guid, DiplomaDocumentDto> work = new Dictionary<Guid, DiplomaDocumentDto>
            {
                [pending.Id] = new(Guid.NewGuid(), DiplomaDocumentKind.StudentWork, 2, "work.pdf", "/work", 10, DateTimeOffset.UtcNow, null),
            };
            return Task.FromResult(work);
        });
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((_, _) =>
            Task.FromResult(new Dictionary<Guid, StudentDisplayInfo> { [pending.StudentId] = new("Student", "Group") }));
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) =>
            Task.FromResult(new Dictionary<Guid, string> { [pending.Id] = "Topic" }));
        AdmissionReviewService service = new(null!, null!, null!, diplomas, null!, users, topics, null!,
            null!, null!, documents, null!, null!);

        ReviewerAssignmentItemDto item = Assert.Single(await service.GetReviewerAssignmentsAsync(reviewer));

        Assert.Equal(pending.Id, item.DiplomaId);
        Assert.Equal("Student", item.StudentFullName);
        Assert.Equal("Topic", item.TopicTitle);
        Assert.Equal("work.pdf", item.LatestStudentWork?.FileName);
        Assert.Equal(2, item.LatestStudentWork?.VersionNumber);
    }
}
