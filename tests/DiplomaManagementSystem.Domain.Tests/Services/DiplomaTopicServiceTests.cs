using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Domain.Services;

namespace DiplomaManagementSystem.Domain.Tests.Services;

public sealed class DiplomaTopicServiceTests
{
    private readonly DiplomaTopicService _service = new();

    [Fact]
    public void CanSubmitNewVersion_WhenPendingHead_ReturnsFalse()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { Status = TopicVersionStatus.PendingHead },
        ];

        bool result = _service.CanSubmitNewVersion(versions);

        Assert.False(result);
    }

    [Fact]
    public void EnsureCanSubmitNewVersion_WhenPendingHead_Throws()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { Status = TopicVersionStatus.PendingHead },
        ];

        Assert.Throws<DomainException>(() => _service.EnsureCanSubmitNewVersion(versions));
    }

    [Fact]
    public void CreateVersion_TrimsTitle()
    {
        var diplomaId = Guid.NewGuid();
        DiplomaTopicVersion version = _service.CreateVersion(diplomaId, "  Тема роботи  ", 1);

        Assert.Equal("Тема роботи", version.Title);
        Assert.Equal(TopicVersionStatus.PendingSupervisor, version.Status);
        Assert.Equal(diplomaId, version.DiplomaId);
    }

    [Fact]
    public void CreateVersion_WhenTitleEmpty_Throws()
    {
        Assert.Throws<DomainException>(() =>
            _service.CreateVersion(Guid.NewGuid(), "   ", 1));
    }

    [Fact]
    public void GetNextVersionNumber_WhenEmpty_ReturnsOne()
    {
        int next = _service.GetNextVersionNumber([]);

        Assert.Equal(1, next);
    }

    [Fact]
    public void GetNextVersionNumber_WhenVersionsExist_ReturnsMaxPlusOne()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { VersionNumber = 1 },
            new() { VersionNumber = 3 },
        ];

        int next = _service.GetNextVersionNumber(versions);

        Assert.Equal(4, next);
    }

    [Fact]
    public void CanSubmitNewVersion_WhenNoApproved_ReturnsTrue()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { Status = TopicVersionStatus.Rejected },
        ];

        bool result = _service.CanSubmitNewVersion(versions);

        Assert.True(result);
    }

    [Fact]
    public void CanSubmitNewVersion_WhenApprovedExists_ReturnsFalse()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { Status = TopicVersionStatus.Approved },
        ];

        bool result = _service.CanSubmitNewVersion(versions);

        Assert.False(result);
    }

    [Fact]
    public void CanSubmitNewVersion_WhenPendingSupervisor_ReturnsTrue()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { VersionNumber = 1, Status = TopicVersionStatus.PendingSupervisor },
        ];

        bool result = _service.CanSubmitNewVersion(versions);

        Assert.True(result);
    }

    [Fact]
    public void CanSupervisorSubmitNewVersion_WhenPendingHead_ReturnsTrue()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { VersionNumber = 1, Status = TopicVersionStatus.PendingHead },
        ];

        Assert.True(_service.CanSupervisorSubmitNewVersion(versions));
    }

    [Fact]
    public void CanSupervisorSubmitNewVersion_WhenApproved_ReturnsFalse()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { VersionNumber = 1, Status = TopicVersionStatus.Approved },
        ];

        Assert.False(_service.CanSupervisorSubmitNewVersion(versions));
    }

    [Fact]
    public void SupersedeOpenVersion_WhenPending_MarksLatestSuperseded()
    {
        DiplomaTopicVersion current = new()
        {
            VersionNumber = 2,
            Status = TopicVersionStatus.PendingHead,
        };
        List<DiplomaTopicVersion> versions =
        [
            new() { VersionNumber = 1, Status = TopicVersionStatus.Superseded },
            current,
        ];

        _service.SupersedeOpenVersion(versions);

        Assert.Equal(TopicVersionStatus.Superseded, current.Status);
    }

    [Fact]
    public void CreateSupervisorVersion_IsPendingHeadAndReviewedBySupervisor()
    {
        var supervisorId = Guid.NewGuid();
        DiplomaTopicVersion version = _service.CreateSupervisorVersion(Guid.NewGuid(), "Тема", 3, supervisorId);

        Assert.Equal(TopicVersionStatus.PendingHead, version.Status);
        Assert.Equal(supervisorId, version.SupervisorReviewedById);
        Assert.NotNull(version.SupervisorReviewedAt);
        Assert.Equal(3, version.VersionNumber);
    }

    [Fact]
    public void EnsureCanSubmitNewVersion_WhenApproved_Throws()
    {
        List<DiplomaTopicVersion> versions =
        [
            new() { Status = TopicVersionStatus.Approved },
        ];

        Assert.Throws<DomainException>(() => _service.EnsureCanSubmitNewVersion(versions));
    }
}
