using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class DiplomaListFilterApplicatorTests
{
    [Fact]
    public void Apply_WhenAwaitingCorrection_KeepsOnlyReturnedWorks()
    {
        Diploma waiting = CreateDiploma(awaitingCorrection: true);
        Diploma reviewing = CreateDiploma(awaitingCorrection: false);
        DiplomaListFilterDto filter = new(
            null,
            AdmissionStep.FormattingReview,
            null,
            null,
            null,
            null,
            AwaitingAdmissionCorrection: true);

        Diploma[] result = DiplomaListFilterApplicator
            .Apply([waiting, reviewing], filter, new Dictionary<Guid, ApplicationUser>())
            .ToArray();

        Diploma item = Assert.Single(result);
        Assert.Equal(waiting.Id, item.Id);
    }

    private static Diploma CreateDiploma(bool awaitingCorrection) => new()
    {
        Id = Guid.NewGuid(),
        StudentId = Guid.NewGuid(),
        LifecycleStatus = DiplomaLifecycleStatus.DocumentsInProgress,
        CurrentAdmissionStep = AdmissionStep.FormattingReview,
        AwaitingAdmissionCorrection = awaitingCorrection,
    };
}
