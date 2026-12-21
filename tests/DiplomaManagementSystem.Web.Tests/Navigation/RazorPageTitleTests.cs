using System.Text.RegularExpressions;

namespace DiplomaManagementSystem.Web.Tests.Navigation;

public sealed class RazorPageTitleTests
{
    [Fact]
    public void FullViews_DefinePageTitles()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DiplomaManagementSystem.slnx")))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            Assert.Fail("Repository source is required to audit Razor page titles. Run the test from a checkout containing DiplomaManagementSystem.slnx.");
            return;
        }

        string web = Path.Combine(directory.FullName, "src", "DiplomaManagementSystem.Web");
        string[] views = Directory.GetFiles(web, "*.cshtml", SearchOption.AllDirectories)
            .Where(path => !Path.GetFileName(path).StartsWith('_')
                && !Path.GetRelativePath(web, path).Split(Path.DirectorySeparatorChar)
                    .Any(segment => segment is "bin" or "obj" or "Components" or "EditorTemplates" or "DisplayTemplates"))
            .ToArray();
        Assert.NotEmpty(views);
        foreach (string view in views)
        {
            string source = File.ReadAllText(view);
            Assert.True(Regex.IsMatch(source, @"ViewData\[""Title""\]\s*=\s*(?:\$?""[^""\s][^""]*""|[A-Za-z_]\w*(?:\.\w+)*)[^;]*;"),
                $"Missing or empty page title in {Path.GetRelativePath(web, view)}");
            if (Path.GetFileName(view) == "Privacy.cshtml")
            {
                Assert.Contains(@"ViewData[""Title""] = ""Конфіденційність"";", source, StringComparison.Ordinal);
                Assert.DoesNotContain("Privacy Policy", source, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
