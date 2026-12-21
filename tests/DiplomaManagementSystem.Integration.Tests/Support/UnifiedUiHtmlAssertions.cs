using System.Text.RegularExpressions;

namespace DiplomaManagementSystem.Integration.Tests.Support;

internal static class UnifiedUiHtmlAssertions
{
    public static void AssertEmployeeSidebar(string html, string activePath, params string[] expectedPaths)
    {
        Match match = Regex.Match(html, @"<aside\b[^>]*\bid=""app-navigation""[^>]*>[\s\S]*?</aside>");
        Assert.True(match.Success);
        string sidebar = match.Value;
        Assert.Contains("aria-label=\"Основна навігація\"", System.Net.WebUtility.HtmlDecode(sidebar), StringComparison.Ordinal);
        Assert.DoesNotContain("employee-role-chrome", html, StringComparison.Ordinal);
        foreach (string path in expectedPaths)
        {
            string escapedPath = Regex.Escape(path);
            MatchCollection links = Regex.Matches(sidebar, $@"<a\b(?=[^>]*\bhref=""{escapedPath}(?:\?[^""]*)?"")[^>]*>");
            Assert.Single(links.Cast<Match>());
        }

        string escapedActivePath = Regex.Escape(activePath);
        Assert.Matches($@"<a\b(?=[^>]*\bhref=""{escapedActivePath}(?:\?[^""]*)?"")(?=[^>]*\baria-current=""page"")[^>]*>", sidebar);
    }

    public static void AssertEmployeeSidebarExcludesRoles(string html, params string[] controllers)
    {
        Match match = Regex.Match(html, @"<aside\b[^>]*\bid=""app-navigation""[^>]*>[\s\S]*?</aside>");
        Assert.True(match.Success);
        foreach (string controller in controllers)
        {
            Assert.DoesNotMatch($@"\bhref=""/Employee/{Regex.Escape(controller)}/", match.Value);
        }
    }

    public static void AssertCheckpointQueueTable(string html)
    {
        Assert.Contains("table table-striped align-middle", html, StringComparison.Ordinal);
        IntegrationTestHtmlAssertions.AssertContainsText(html, "Студент");
        IntegrationTestHtmlAssertions.AssertContainsText(html, "Група");
        IntegrationTestHtmlAssertions.AssertContainsText(html, "Тема");
        IntegrationTestHtmlAssertions.AssertContainsText(html, "Робота");
        Assert.Matches(@"<td\b[^>]*class=""[^""]*text-end[^""]*""[^>]*>", html);
        foreach (Match actions in Regex.Matches(html, @"<div\b[^>]*class=""[^""]*flex-row[^""]*flex-wrap[^""]*""[^>]*>[\s\S]*?</div>"))
        {
            Assert.Contains("flex-lg-nowrap", actions.Value, StringComparison.Ordinal);
            Assert.Contains(@"data-checkpoint-outcome=""Approved""", actions.Value, StringComparison.Ordinal);
            Assert.Contains(@"data-checkpoint-outcome=""NotApproved""", actions.Value, StringComparison.Ordinal);
        }
    }

    public static void AssertContainsNavTitles(string html, params string[] titles)
    {
        foreach (string title in titles)
        {
            IntegrationTestHtmlAssertions.AssertContainsText(html, title);
        }
    }

    public static void AssertDoesNotContainNavTitles(string html, params string[] titles)
    {
        foreach (string title in titles)
        {
            Assert.DoesNotContain($">{title}</a>", html, StringComparison.Ordinal);
            Assert.DoesNotContain($">{title}</button>", html, StringComparison.Ordinal);
        }
    }
}
