using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Secretary;

internal static class DiplomaListFilterApplicator
{
    public static IEnumerable<Diploma> Apply(
        IEnumerable<Diploma> diplomas,
        DiplomaListFilterDto filter,
        IReadOnlyDictionary<Guid, ApplicationUser> users,
        IReadOnlyDictionary<Guid, TopicVersionStatus>? latestTopicStatuses = null)
    {
        IEnumerable<Diploma> filtered = diplomas;

        if (filter.LifecycleStatus.HasValue)
        {
            filtered = filtered.Where(diploma => diploma.LifecycleStatus == filter.LifecycleStatus.Value);
        }

        if (filter.CurrentAdmissionStep.HasValue)
        {
            filtered = filtered.Where(diploma =>
                diploma.LifecycleStatus == DiplomaLifecycleStatus.DocumentsInProgress
                && diploma.CurrentAdmissionStep == filter.CurrentAdmissionStep.Value);
        }

        if (filter.AwaitingAdmissionCorrection.HasValue)
        {
            filtered = filtered.Where(diploma =>
                diploma.AwaitingAdmissionCorrection == filter.AwaitingAdmissionCorrection.Value);
        }

        if (filter.SupervisorAssignmentStatus.HasValue)
        {
            filtered = filtered.Where(diploma =>
                diploma.SupervisorAssignmentStatus == filter.SupervisorAssignmentStatus.Value);
        }

        if (filter.HasSupervisorId.HasValue)
        {
            filtered = filter.HasSupervisorId.Value
                ? filtered.Where(diploma => diploma.SupervisorId.HasValue)
                : filtered.Where(diploma => diploma.SupervisorId is null);
        }

        if (filter.TopicVersionStatus.HasValue)
        {
            TopicVersionStatus expected = filter.TopicVersionStatus.Value;
            filtered = filtered.Where(diploma =>
                latestTopicStatuses is not null
                && latestTopicStatuses.TryGetValue(diploma.Id, out TopicVersionStatus status)
                && status == expected);
        }

        if (filter.ReviewAssignmentStatus.HasValue)
        {
            filtered = filtered.Where(diploma =>
                diploma.ReviewAssignmentStatus == filter.ReviewAssignmentStatus.Value);
        }

        if (filter.HasReviewerAssigned.HasValue)
        {
            filtered = filter.HasReviewerAssigned.Value
                ? filtered.Where(diploma => diploma.ReviewAssignmentStatus != ReviewAssignmentStatus.NotAssigned)
                : filtered.Where(diploma => diploma.ReviewAssignmentStatus == ReviewAssignmentStatus.NotAssigned);
        }

        if (filter.AdmissionStatus.HasValue)
        {
            filtered = filtered.Where(diploma => diploma.AdmissionStatus == filter.AdmissionStatus.Value);
        }

        if (filter.StudyGroupId.HasValue)
        {
            filtered = filtered.Where(diploma =>
            {
                users.TryGetValue(diploma.StudentId, out ApplicationUser? student);
                return student?.StudyGroupId == filter.StudyGroupId;
            });
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            string term = filter.Search.Trim();
            filtered = filtered.Where(diploma =>
            {
                if (!users.TryGetValue(diploma.StudentId, out ApplicationUser? student))
                {
                    return false;
                }

                return student.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                       || (student.Email?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);
            });
        }

        if (filter.SupervisorId.HasValue)
        {
            filtered = filtered.Where(d => d.SupervisorId == filter.SupervisorId);
        }

        if (filter.ReviewerId.HasValue)
        {
            filtered = filtered.Where(d => d.ReviewerId == filter.ReviewerId);
        }

        string Name(Guid? id) => id.HasValue && users.TryGetValue(id.Value, out ApplicationUser? user)
            ? PersonNameSort.SurnameKey(user.FullName) : string.Empty;

        Func<Diploma, string> key = filter.Sort?.ToLowerInvariant() switch
        {
            "supervisor" => d => Name(d.SupervisorId),
            "reviewer" => d => Name(d.ReviewerId),
            "status" => d => d.LifecycleStatus.ToString(),
            _ => d => Name(d.StudentId),
        };
        return filter.Descending
            ? filtered.OrderByDescending(key, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => Name(d.StudentId))
            : filtered.OrderBy(key, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => Name(d.StudentId));
    }
}
