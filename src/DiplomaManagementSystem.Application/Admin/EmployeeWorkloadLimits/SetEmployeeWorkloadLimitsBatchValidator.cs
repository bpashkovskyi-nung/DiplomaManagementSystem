using DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits.Dtos;

using FluentValidation;

namespace DiplomaManagementSystem.Application.Admin.EmployeeWorkloadLimits;

public sealed class SetEmployeeWorkloadLimitsBatchValidator : AbstractValidator<SetEmployeeWorkloadLimitsBatchDto>
{
    public SetEmployeeWorkloadLimitsBatchValidator()
    {
        RuleFor(dto => dto.DefenceSessionId).NotEmpty();
        RuleFor(dto => dto.Items).NotNull();
        RuleForEach(dto => dto.Items).ChildRules(item =>
        {
            item.RuleFor(row => row.StudyGroupId).NotEmpty();
            item.RuleFor(row => row.EmployeeId).NotEmpty();
            item.RuleFor(row => row.MaxSupervisorStudents).GreaterThanOrEqualTo(0);
            item.RuleFor(row => row.MaxReviewerStudents).GreaterThanOrEqualTo(0);
        });
    }
}
