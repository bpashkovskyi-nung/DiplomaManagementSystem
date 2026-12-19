using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Student;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Student;

public sealed class StudentReadinessFailureCoverageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeclareWorkReadyAsync_MissingPrerequisite_RejectsBeforeWriting(bool hasTopic)
    {
        Guid student = Guid.NewGuid();
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((method, args) =>
        {
            Assert.Equal(nameof(IDiplomaQueries.FindWritableAsync), method.Name);
            Assert.Equal(student, Assert.IsType<DiplomaWritableCriteria>(args[0]).StudentId);
            return Task.FromResult<Diploma?>(diploma);
        });
        ITopicVersionQueries topics = WorkflowBoundaryTests.Stub.Make<ITopicVersionQueries>((method, _) =>
        {
            Assert.Equal(nameof(ITopicVersionQueries.GetLatestAsync), method.Name);
            return Task.FromResult<DiplomaTopicVersion?>(hasTopic ? new DiplomaTopicVersion() : null);
        });
        IDiplomaDocumentService documents = WorkflowBoundaryTests.Stub.Make<IDiplomaDocumentService>((method, _) =>
            method.Name == nameof(IDiplomaDocumentService.HasStudentWorkAsync)
                ? Task.FromResult(false)
                : throw new InvalidOperationException(method.Name));
        StudentDiplomaService service = new(null!, diplomas, null!, topics, null!, null!, null!, new ArchiveGuard(),
            null!, null!, null!, null!, null!, documents, null!, null!, null!);
        DomainException error = await Assert.ThrowsAsync<DomainException>(() => service.DeclareWorkReadyAsync(student, diploma.Id));
        Assert.Contains(hasTopic ? "work file" : "topic", error.Message);
    }

    [Fact]
    public async Task DeclareWorkReadyAsync_AlreadyInReview_DoesNotRepeatEffects()
    {
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            LifecycleStatus = DiplomaLifecycleStatus.DocumentsInProgress,
            CurrentAdmissionStep = AdmissionStep.SupervisorFeedback,
            DefenceSession = new DefenceSession { Status = DefenceSessionStatus.Active },
        };
        IDiplomaQueries diplomas = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, _) =>
            Task.FromResult<Diploma?>(diploma));
        StudentDiplomaService service = new(null!, diplomas, null!, null!, null!, null!, null!, new ArchiveGuard(),
            null!, null!, null!, null!, null!, null!, null!, null!, null!);
        await service.DeclareWorkReadyAsync(Guid.NewGuid(), diploma.Id);
    }
}
