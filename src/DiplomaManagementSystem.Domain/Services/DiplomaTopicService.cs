using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

namespace DiplomaManagementSystem.Domain.Services;

public sealed class DiplomaTopicService
{
    public bool CanSubmitNewVersion(IEnumerable<DiplomaTopicVersion> versions) =>
        CanStudentSubmitNewVersion(versions);

    public bool CanStudentSubmitNewVersion(IEnumerable<DiplomaTopicVersion> versions)
    {
        DiplomaTopicVersion? latest = GetLatest(versions);
        if (latest is null || versions.Any(version => version.Status == TopicVersionStatus.Approved))
        {
            return latest is null;
        }

        return latest.Status is TopicVersionStatus.PendingSupervisor
            or TopicVersionStatus.Rejected
            or TopicVersionStatus.Superseded;
    }

    public bool CanSupervisorSubmitNewVersion(IEnumerable<DiplomaTopicVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        return !versions.Any(version => version.Status == TopicVersionStatus.Approved);
    }

    public void EnsureCanSubmitNewVersion(IEnumerable<DiplomaTopicVersion> versions) =>
        EnsureStudentCanSubmitNewVersion(versions);

    public void EnsureStudentCanSubmitNewVersion(IEnumerable<DiplomaTopicVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        if (versions.Any(version => version.Status == TopicVersionStatus.Approved))
        {
            throw new DomainException("Тему вже затверджено завідувачем кафедри.");
        }

        DiplomaTopicVersion? latest = GetLatest(versions);
        if (latest?.Status == TopicVersionStatus.PendingHead)
        {
            throw new DomainException(
                "Тему вже погоджено керівником. Змінити її може керівник, доки завідувач кафедри не затвердить.");
        }
    }

    public void EnsureSupervisorCanSubmitNewVersion(IEnumerable<DiplomaTopicVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        if (versions.Any(version => version.Status == TopicVersionStatus.Approved))
        {
            throw new DomainException("Тему вже затверджено завідувачем кафедри.");
        }
    }

    public void SupersedeOpenVersion(IEnumerable<DiplomaTopicVersion> versions)
    {
        DiplomaTopicVersion? latest = GetLatest(versions);
        if (latest?.Status is TopicVersionStatus.PendingSupervisor or TopicVersionStatus.PendingHead)
        {
            latest.Status = TopicVersionStatus.Superseded;
        }
    }

    public DiplomaTopicVersion CreateVersion(Guid diplomaId, string title, int nextVersionNumber) =>
        CreateStudentVersion(diplomaId, title, nextVersionNumber);

    public DiplomaTopicVersion CreateStudentVersion(Guid diplomaId, string title, int nextVersionNumber)
    {
        DiplomaTopicVersion version = CreateBaseVersion(diplomaId, title, nextVersionNumber);
        version.Status = TopicVersionStatus.PendingSupervisor;
        return version;
    }

    public DiplomaTopicVersion CreateSupervisorVersion(
        Guid diplomaId,
        string title,
        int nextVersionNumber,
        Guid supervisorId)
    {
        DiplomaTopicVersion version = CreateBaseVersion(diplomaId, title, nextVersionNumber);
        version.Status = TopicVersionStatus.PendingHead;
        version.SupervisorReviewedAt = DateTimeOffset.UtcNow;
        version.SupervisorReviewedById = supervisorId;
        return version;
    }

    public int GetNextVersionNumber(IEnumerable<DiplomaTopicVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        return versions.Any() ? versions.Max(version => version.VersionNumber) + 1 : 1;
    }

    private static DiplomaTopicVersion? GetLatest(IEnumerable<DiplomaTopicVersion> versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        return versions
            .OrderByDescending(version => version.VersionNumber)
            .FirstOrDefault();
    }

    private static DiplomaTopicVersion CreateBaseVersion(Guid diplomaId, string title, int nextVersionNumber)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Topic title is required.");
        }

        return new DiplomaTopicVersion
        {
            Id = Guid.NewGuid(),
            DiplomaId = diplomaId,
            VersionNumber = nextVersionNumber,
            Title = title.Trim(),
            SubmittedAt = DateTimeOffset.UtcNow,
        };
    }
}
