using DiplomaManagementSystem.Web.Areas.Student.Models;

namespace DiplomaManagementSystem.Web.Models.Shared;

public sealed class DiplomaWorkProgressViewModel
{
    public WorkflowProgressViewModel? WorkflowProgress { get; init; }

    public IReadOnlyList<StudentTimelineItemViewModel> Timeline { get; init; } = [];
}
