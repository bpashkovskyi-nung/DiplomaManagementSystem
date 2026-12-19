using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Web.Areas.Student.Models;
using DiplomaManagementSystem.Web.Mapping;

namespace DiplomaManagementSystem.Web.Tests.Mapping;

public sealed class DefenceDateTimelineBoundaryTests
{
    [Fact]
    public void AppendDefenceDate_NoRequest_PreservesTimeline()
    {
        List<StudentTimelineItemViewModel> timeline = [new() { Title = "Existing" }];
        Assert.Same(timeline, StudentDiplomaViewModelMapper.AppendDefenceDate(timeline, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AppendDefenceDate_ConfirmedDate_OrdersAndPinsWhenTimestampMissing(bool timestamp)
    {
        DateTimeOffset at = DateTimeOffset.UnixEpoch;
        DefenceDateRequestFormDto request = new(Guid.NewGuid(), "Student", false,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 2), [], timestamp ? at : null);

        var items = StudentDiplomaViewModelMapper.AppendDefenceDate([], request);

        Assert.Equal(timestamp ? 2 : 1, items.Count);
        StudentTimelineItemViewModel confirmed = Assert.Single(items, item => item.Tone == "success");
        Assert.Equal("02.06.2026", confirmed.Detail);
        Assert.Equal(!timestamp, confirmed.PinToEnd);
        Assert.Equal(timestamp ? at.AddSeconds(1) : null, confirmed.OccurredAt);
    }
}
