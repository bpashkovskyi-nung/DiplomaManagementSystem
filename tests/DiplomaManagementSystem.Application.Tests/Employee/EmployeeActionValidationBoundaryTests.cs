using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Application.Employee.Validation;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class EmployeeActionValidationBoundaryTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("  ", false)]
    [InlineData("reason", true)]
    public void SupervisorReject_Comment_RequiresReason(string? comment, bool valid)
    {
        var result = new SupervisorRejectValidator().Validate(new SupervisorActionDto(Guid.NewGuid(), comment));
        Assert.Equal(valid, result.IsValid);
        if (!valid)
        {
            Assert.Contains(result.Errors, error => error.PropertyName == nameof(SupervisorActionDto.Comment));
        }
    }

    [Theory]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    public void SupervisorReject_CommentLength_EnforcesLimit(int length, bool valid)
    {
        var result = new SupervisorRejectValidator().Validate(new SupervisorActionDto(Guid.NewGuid(), new string('a', length)));
        Assert.Equal(valid, result.IsValid);
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void SubmitTopic_TitleLength_EnforcesLimit(int length, bool valid)
    {
        var result = new SubmitTopicForStudentValidator().Validate(new SubmitTopicForStudentDto(Guid.NewGuid(), new string('a', length)));
        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public void SubmitTopic_MissingIdAndTitle_ReportsBothFields()
    {
        var result = new SubmitTopicForStudentValidator().Validate(new SubmitTopicForStudentDto(Guid.Empty, " "));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SubmitTopicForStudentDto.DiplomaId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SubmitTopicForStudentDto.Title));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(" ", false)]
    [InlineData("reason", true)]
    public void ReviewReject_Reason_RequiresText(string? reason, bool valid)
    {
        var result = new ReviewTopicRejectValidator().Validate(new ReviewTopicDto(Guid.NewGuid(), reason));
        Assert.Equal(valid, result.IsValid);
    }

    [Theory]
    [InlineData(1000, true)]
    [InlineData(1001, false)]
    public void ReviewReject_ReasonLength_EnforcesLimit(int length, bool valid)
    {
        var result = new ReviewTopicRejectValidator().Validate(new ReviewTopicDto(Guid.NewGuid(), new string('a', length)));
        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public void ReviewReject_MissingVersion_RejectsEvenWithReason()
    {
        var result = new ReviewTopicRejectValidator().Validate(new ReviewTopicDto(Guid.Empty, "reason"));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ReviewTopicDto.VersionId));
    }
}
