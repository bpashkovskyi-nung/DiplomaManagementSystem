using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Domain;

public static class ReviewerAssignmentRules
{
    public static bool IsAssigned(Diploma diploma) =>
        diploma.ReviewerId is not null
        && diploma.ReviewAssignmentStatus != ReviewAssignmentStatus.NotAssigned;
}
