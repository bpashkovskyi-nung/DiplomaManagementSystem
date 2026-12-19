using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits;
using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;

namespace DiplomaManagementSystem.Application.Tests.Admin;

public sealed class WorkloadBatchValidationTests
{
    private readonly SetEmployeeWorkloadLimitsBatchValidator _validator = new();

    [Fact]
    public void Validate_ZeroLimits_AllowsDisablingAssignments()
    {
        SetEmployeeWorkloadLimitsBatchDto batch = new(Guid.NewGuid(),
            [new(Guid.NewGuid(), Guid.NewGuid(), 0, 0)]);

        Assert.True(_validator.Validate(batch).IsValid);
    }

    [Fact]
    public void Validate_InvalidRows_ReportsEachFieldAndSession()
    {
        SetEmployeeWorkloadLimitsBatchDto batch = new(Guid.Empty,
            [new(Guid.Empty, Guid.Empty, -1, -2), new(Guid.NewGuid(), Guid.NewGuid(), 1, 2)]);

        var errors = _validator.Validate(batch).Errors.Select(error => error.PropertyName).ToArray();

        Assert.Equal(5, errors.Length);
        Assert.Contains("DefenceSessionId", errors);
        Assert.Contains("Items[0].StudyGroupId", errors);
        Assert.Contains("Items[0].EmployeeId", errors);
        Assert.Contains("Items[0].MaxSupervisorStudents", errors);
        Assert.Contains("Items[0].MaxReviewerStudents", errors);
    }

    [Fact]
    public void Validate_MissingItems_RejectsBatch()
    {
        var result = _validator.Validate(new SetEmployeeWorkloadLimitsBatchDto(Guid.NewGuid(), null!));

        Assert.Contains(result.Errors, error => error.PropertyName == "Items");
    }
}
