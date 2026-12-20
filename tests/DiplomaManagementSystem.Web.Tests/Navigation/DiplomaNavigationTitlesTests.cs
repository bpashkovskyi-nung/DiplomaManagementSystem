using DiplomaManagementSystem.Application;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class DiplomaNavigationTitlesTests
{
    [Fact]
    public void SessionStatuses_UsesWorkTitle()
    {
        Assert.Equal("Роботи", AdminPageTitles.SessionStatuses);
    }
}
