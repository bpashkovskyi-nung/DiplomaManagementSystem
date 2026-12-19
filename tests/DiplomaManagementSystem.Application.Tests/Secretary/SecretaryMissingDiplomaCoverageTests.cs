using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryMissingDiplomaCoverageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SessionAction_UnknownDiploma_RejectsBeforeAuthorization(bool addComment)
    {
        Guid session = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaQueries queries = WorkflowBoundaryTests.Stub.Make<IDiplomaQueries>((_, args) =>
        {
            DiplomaWritableCriteria criteria = Assert.IsType<DiplomaWritableCriteria>(args[0]);
            Assert.Equal(session, criteria.SessionId);
            Assert.Equal(diploma, criteria.DiplomaId);
            return Task.FromResult<Diploma?>(null);
        });
        SecretaryDiplomaActionService service = new(null!, null!, null!, null!, queries, null!,
            null!, null!, null!, null!, null!, null!, null!, null!, null!);
        Task action = addComment
            ? service.AddCommentAsync(Guid.NewGuid(), session, new AddCommentDto(diploma, "comment"))
            : service.ConfirmDefenceDateAsync(Guid.NewGuid(), session, new ConfirmDefenceDateDto(diploma, new DateOnly(2026, 12, 1)));
        await Assert.ThrowsAsync<DomainException>(() => action);
    }
}
