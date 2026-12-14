using DiplomaManagementSystem.Application.Secretary.Documents;

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace DiplomaManagementSystem.Application.Tests.Secretary.Documents;

public sealed class DocxTextHelperTests
{
    [Fact]
    public void GetParagraphText_ConcatenatesTextFromAllRuns()
    {
        Paragraph paragraph = new(
            new Run(new Text("Кафедра ")),
            new Run(new Text("інформатики")));

        Assert.Equal("Кафедра інформатики", DocxTextHelper.GetParagraphText(paragraph));
    }

    [Fact]
    public void FindParagraphContaining_ReturnsFirstOrdinalMatchOrNull()
    {
        Paragraph first = new(new Run(new Text("Тема: системи")));
        Paragraph second = new(new Run(new Text("Тема: мережі")));
        Body body = new(first, second);

        Assert.Same(first, DocxTextHelper.FindParagraphContaining(body, "Тема:"));
        Assert.Null(DocxTextHelper.FindParagraphContaining(body, "тема:"));
    }

    [Fact]
    public void SetParagraphText_PreservesTemplateFormattingAndWhitespace()
    {
        Run original = new(new RunProperties(new Bold()), new Text("old"));
        Paragraph paragraph = new(original, new Run(new Text("discarded")));

        DocxTextHelper.SetParagraphText(paragraph, " new text ");

        Run result = Assert.Single(paragraph.Elements<Run>());
        Assert.NotSame(original, result);
        Assert.NotNull(result.RunProperties?.GetFirstChild<Bold>());
        Text text = Assert.Single(result.Elements<Text>());
        Assert.Equal(" new text ", text.Text);
        Assert.Equal(SpaceProcessingModeValues.Preserve, text.Space?.Value);
    }

    [Fact]
    public void SetParagraphText_WithoutTemplateCreatesRun()
    {
        Paragraph paragraph = new();

        DocxTextHelper.SetParagraphText(paragraph, "plain");

        Assert.Equal("plain", DocxTextHelper.GetParagraphText(paragraph));
        Assert.Null(paragraph.GetFirstChild<Run>()?.RunProperties);
    }

    [Fact]
    public void SetParagraphTextWithRightTab_CreatesThreeRunsAndClonesFormatting()
    {
        Paragraph paragraph = new(new Run(new RunProperties(new Italic()), new Text("template")));

        DocxTextHelper.SetParagraphTextWithRightTab(paragraph, "left", "right");

        Run[] runs = paragraph.Elements<Run>().ToArray();
        Assert.Equal(3, runs.Length);
        Assert.Equal("left", runs[0].GetFirstChild<Text>()!.Text);
        Assert.NotNull(runs[0].RunProperties?.GetFirstChild<Italic>());
        Assert.NotNull(runs[1].GetFirstChild<TabChar>());
        Assert.NotNull(runs[1].RunProperties?.GetFirstChild<Italic>());
        Assert.Equal("right", runs[2].GetFirstChild<Text>()!.Text);
        Assert.NotNull(runs[2].RunProperties?.GetFirstChild<Italic>());
        Assert.Equal("leftright", DocxTextHelper.GetParagraphText(paragraph));
    }

    [Fact]
    public void SetParagraphTextWithRightTab_WithoutTemplateCreatesUnformattedRuns()
    {
        Paragraph paragraph = new();

        DocxTextHelper.SetParagraphTextWithRightTab(paragraph, "№", "12");

        Run[] runs = paragraph.Elements<Run>().ToArray();
        Assert.Equal(3, runs.Length);
        Assert.All(runs, run => Assert.Null(run.RunProperties));
        Assert.NotNull(runs[1].GetFirstChild<TabChar>());
        Assert.Equal("№12", DocxTextHelper.GetParagraphText(paragraph));
    }
}
