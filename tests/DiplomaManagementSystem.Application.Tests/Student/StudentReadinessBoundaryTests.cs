using DiplomaManagementSystem.Application.Common.Contracts;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentReadinessBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeclareWorkReadyAsync_MissingPrerequisite_DoesNotWrite(bool missingTopic)
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            LifecycleStatus = DiplomaLifecycleStatus.WorkInProgressByStudent,
        };
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
        {
            DiplomaWritableCriteria criteria = Assert.IsType<DiplomaWritableCriteria>(args[0]);
            Assert.Equal(student, criteria.StudentId);
            Assert.Equal(diploma.Id, criteria.DiplomaId);
            return Task.FromResult<Diploma?>(diploma);
        });
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((_, _) =>
            Task.FromResult<DiplomaTopicVersion?>(missingTopic ? null : new DiplomaTopicVersion { Status = TopicVersionStatus.Approved }));
        IDiplomaDocumentService documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((method, _) =>
        {
            Assert.False(missingTopic);
            Assert.Equal(nameof(IDiplomaDocumentService.HasStudentWorkAsync), method.Name);
            return Task.FromResult(false);
        });
        StudentDiplomaService service = new(null!, queries, null!, topics, null!, null!, null!, guard,
            null!, null!, null!, null!, null!, documents, null!, null!, null!);

        DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.DeclareWorkReadyAsync(student, diploma.Id));
        Assert.Equal(missingTopic ? "Approved topic not found." : "Upload at least one work file before declaring readiness.", error.Message);
        Assert.Equal(DiplomaLifecycleStatus.WorkInProgressByStudent, diploma.LifecycleStatus);
    }

    [Fact]
    public async Task DeclareWorkReadyAsync_AlreadyInReview_DoesNotRepeatEffects()
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
            LifecycleStatus = DiplomaLifecycleStatus.DocumentsInProgress,
            CurrentAdmissionStep = AdmissionStep.SupervisorFeedback,
        };
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) => Task.FromResult<Diploma?>(diploma));
        IArchiveGuard guard = WorkflowBoundaryTests.Stub.Make<IArchiveGuard>((_, _) => null);
        StudentDiplomaService service = new(null!, queries, null!, null!, null!, null!, null!, guard,
            null!, null!, null!, null!, null!, null!, null!, null!, null!);

        await service.DeclareWorkReadyAsync(student, diploma.Id);
        Assert.Equal(DiplomaLifecycleStatus.DocumentsInProgress, diploma.LifecycleStatus);
        Assert.Equal(AdmissionStep.SupervisorFeedback, diploma.CurrentAdmissionStep);
    }
}
