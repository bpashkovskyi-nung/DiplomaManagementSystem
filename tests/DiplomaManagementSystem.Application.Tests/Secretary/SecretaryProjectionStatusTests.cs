using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Secretary;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Tests.Secretary;

public sealed class SecretaryProjectionStatusTests
{
    [Theory]
    [InlineData(TopicVersionStatus.PendingSupervisor, "Тема на розгляді в керівника")]
    [InlineData(TopicVersionStatus.PendingHead, "Тема на затвердженні в завідувача")]
    [InlineData(TopicVersionStatus.Rejected, "Тема відхилена — очікує нову подачу")]
    public void MapListItem_TopicInReview_UsesLatestVersionStatus(TopicVersionStatus status, string expected)
    {
        Diploma diploma = new()
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            LifecycleStatus = DiplomaLifecycleStatus.TopicInReview,
            SupervisorId = Guid.NewGuid(),
            SupervisorAssignmentStatus = SupervisorAssignmentStatus.Rejected,
            TopicVersions =
            [
                new DiplomaTopicVersion { VersionNumber = 1, Status = TopicVersionStatus.Approved, Title = "Old" },
                new DiplomaTopicVersion { VersionNumber = 2, Status = status, Title = "New" },
            ],
        };
        Dictionary<Guid, ApplicationUser> users = new()
        {
            [diploma.SupervisorId!.Value] = new ApplicationUser { FullName = "Old supervisor" },
        };

        DiplomaListItemDto item = SecretaryDiplomaListProjection.MapListItem(diploma, users, new Dictionary<Guid, string>());

        Assert.Equal(expected, item.DetailedStatusDisplay);
        Assert.Equal("New", item.TopicTitle);
        Assert.Null(item.SupervisorName);
    }

    [Fact]
    public void People_DuplicateMissingAndNullIds_ReturnsDistinctKnownPeople()
    {
        Guid id = Guid.NewGuid();
        Dictionary<Guid, ApplicationUser> users = new() { [id] = new ApplicationUser { FullName = "Person" } };

        var result = SecretaryDiplomaListProjection.People([id, null, id, Guid.NewGuid()], users);

        Assert.Equal(id, Assert.Single(result).Id);
    }
}
