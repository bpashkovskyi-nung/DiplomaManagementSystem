using DiplomaManagementSystem.Application.Employee.Dtos;

using FluentValidation;

namespace DiplomaManagementSystem.Application.Employee.Validation;

public sealed class SubmitTopicForStudentValidator : AbstractValidator<SubmitTopicForStudentDto>
{
    public SubmitTopicForStudentValidator()
    {
        RuleFor(dto => dto.DiplomaId).NotEmpty();
        RuleFor(dto => dto.Title)
            .NotEmpty()
            .MaximumLength(500);
    }
}
