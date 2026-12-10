namespace DiplomaManagementSystem.Domain.Entities;

public sealed class EmployeeGroupWorkloadLimit
{
    public Guid Id { get; set; }

    public Guid StudyGroupId { get; set; }

    public StudyGroup StudyGroup { get; set; } = null!;

    public Guid EmployeeId { get; set; }

    public int? MaxSupervisorStudents { get; set; }

    public int? MaxReviewerStudents { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
