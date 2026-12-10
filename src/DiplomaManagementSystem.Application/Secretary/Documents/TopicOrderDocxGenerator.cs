using System.Text.RegularExpressions;

using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Documents.Dtos;

using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Application.Secretary.Documents;

internal sealed class TopicOrderDocxGenerator(IOptions<OrganizationOptions> organizationOptions)
{
    private const string TemplateResourceName =
        "DiplomaManagementSystem.Application.Secretary.Documents.Templates.topic-order.docx";

    private readonly OrganizationOptions _organization = organizationOptions.Value;

    public byte[] Generate(TopicOrderDocumentDto document)
    {
        using MemoryStream outputStream = new();
        using (Stream templateStream = LoadTemplateStream())
        {
            templateStream.CopyTo(outputStream);
        }

        outputStream.Position = 0;
        using (WordprocessingDocument wordDocument = WordprocessingDocument.Open(outputStream, true))
        {
            Body body = wordDocument.MainDocumentPart!.Document!.Body!;
            FillHeader(body, document);
            FillStudents(body, document.Students);
            FillPointTwo(body, document);
            FillRector(body);
            FillFooter(body, document);
            wordDocument.MainDocumentPart.Document.Save();
        }

        return outputStream.ToArray();
    }

    private static Stream LoadTemplateStream()
    {
        Stream? stream = typeof(TopicOrderDocxGenerator).Assembly.GetManifestResourceStream(TemplateResourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"DOCX template resource '{TemplateResourceName}' was not found.");
        }

        return stream;
    }

    private void FillHeader(Body body, TopicOrderDocumentDto document)
    {
        Paragraph yearParagraph = RequiredParagraph(body, "№");
        SetParagraphText(yearParagraph, FormatYearLine(ParagraphText(yearParagraph), document));

        SetParagraphText(
            RequiredParagraph(body, "Про затвердження тем"),
            $"Про затвердження тем {WorkPhrase(document)},");
        SetParagraphText(
            RequiredParagraph(body, "здобувачів"),
            $"здобувачів {document.DepartmentInfo.StudyForm}");
        SetParagraphText(LevelParagraph(body), document.SessionLevelPhrase);
        SetParagraphText(FacultyParagraph(body), FacultyLine(document));
        SetParagraphText(
            RequiredParagraph(body, "Положення про підготовку"),
            TopicOrderPhrases.FormatRegulationSentence(document.SessionType, _organization.UniversityNameLocative));
        SetParagraphText(RequiredParagraph(body, "Затвердити теми"), BuildPointOne(document));
    }

    private static void FillStudents(Body body, IReadOnlyList<TopicOrderStudentRowDto> students)
    {
        Table table = body.Elements<Table>().First();
        List<TableRow> rows = table.Elements<TableRow>().ToList();
        TableRow templateRow = rows[0];
        for (int index = 1; index < rows.Count; index++)
        {
            rows[index].Remove();
        }

        if (students.Count == 0)
        {
            templateRow.Remove();
            return;
        }

        FillStudentRow(templateRow, 1, students[0]);
        TableRow lastRow = templateRow;
        for (int index = 1; index < students.Count; index++)
        {
            TableRow clone = (TableRow)templateRow.CloneNode(true);
            FillStudentRow(clone, index + 1, students[index]);
            lastRow.InsertAfterSelf(clone);
            lastRow = clone;
        }
    }

    private static void FillStudentRow(TableRow row, int index, TopicOrderStudentRowDto student)
    {
        TableCell[] cells = row.Elements<TableCell>().ToArray();
        SetParagraphText(cells[0].Elements<Paragraph>().First(), $"1.{index}");
        Paragraph[] content = cells[1].Elements<Paragraph>().Take(4).ToArray();
        SetParagraphText(content[0], student.StudentFullName);
        SetParagraphText(content[1], $"\"{student.TopicTitle}\"");
        SetParagraphText(content[2], $"Керівник – {student.SupervisorLine}");
        SetParagraphText(content[3], $"Рецензент – {student.ReviewerLine}");
    }

    private static void FillPointTwo(Body body, TopicOrderDocumentDto document) =>
        SetParagraphText(RequiredParagraph(body, "Контроль за виконанням"), BuildPointTwo(document));

    private void FillRector(Body body)
    {
        Paragraph paragraph = RequiredParagraph(body, "Ректор");
        foreach (Text text in paragraph.Descendants<Text>())
        {
            if (text.Text.Contains("Ректор", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(text.Text))
            {
                continue;
            }

            text.Text = _organization.RectorName;
            text.Space = SpaceProcessingModeValues.Preserve;
        }
    }

    private static void FillFooter(Body body, TopicOrderDocumentDto document)
    {
        string department = string.IsNullOrWhiteSpace(document.DepartmentInfo.DepartmentShortName)
            ? "_____________"
            : document.DepartmentInfo.DepartmentShortName.Trim();
        string secretary = string.IsNullOrWhiteSpace(document.SecretaryLine)
            ? "_____________"
            : document.SecretaryLine.Trim();
        string year = document.Year?.ToString() ?? "____";

        SetPlainAndUnderlined(
            RequiredParagraph(body, "Проєкт вносить"),
            "Проєкт вносить _",
            $"кафедра {department}",
            "_____________");
        SetPlainAndUnderlined(
            RequiredParagraph(body, "Готує виконавець"),
            "Готує виконавець _",
            secretary,
            "_");
        UpdateDateLine(RequiredParagraph(body, "«___»"), year);
    }

    private static string FormatYearLine(string current, TopicOrderDocumentDto document)
    {
        string year = document.Year?.ToString() ?? "    ";
        string updated = Regex.Replace(current, @"\d{4}", year);
        if (!string.IsNullOrWhiteSpace(document.OrderNumber))
        {
            updated = Regex.Replace(updated, @"№\s*$", $"№ {document.OrderNumber.Trim()}");
        }

        return updated;
    }

    private static void UpdateDateLine(Paragraph paragraph, string year)
    {
        List<Text> texts = paragraph.Descendants<Text>().ToList();
        if (texts.Count < 3)
        {
            SetParagraphText(paragraph, $"«___»_______{year}р. ______________");
            return;
        }

        texts[0].Text = "«___»_______";
        texts[0].Space = SpaceProcessingModeValues.Preserve;
        texts[1].Text = year;
        texts[1].Space = SpaceProcessingModeValues.Preserve;
        if (!texts[2].Text.Contains('_'))
        {
            texts[2].Text = "р. ";
            texts[2].Space = SpaceProcessingModeValues.Preserve;
        }
    }

    private static string BuildPointOne(TopicOrderDocumentDto document)
    {
        TopicOrderDepartmentInfoDto info = document.DepartmentInfo;
        string program = string.IsNullOrWhiteSpace(info.EducationalProgram)
            ? string.Empty
            : info.EducationalProgram.Trim();

        return $"1 Затвердити теми, керівників та рецензентів {WorkPhrase(document)} " +
               $"нижчевказаним здобувачам {document.SessionLevelPhrase}, " +
               $"спеціальності {info.SpecialtyCode} «{info.SpecialtyName}», " +
               $"освітньо-професійної програми «{program}», " +
               $"{document.GroupsPhrase} у наступній редакції:";
    }

    private static string BuildPointTwo(TopicOrderDocumentDto document)
    {
        TopicOrderDepartmentInfoDto info = document.DepartmentInfo;
        string departmentName = string.IsNullOrWhiteSpace(info.DepartmentGenitiveName)
            ? OrderUnitName.ForOrder(null, info.DepartmentName)
            : info.DepartmentGenitiveName;
        string head = string.IsNullOrWhiteSpace(document.DepartmentHeadLine)
            ? string.Empty
            : $" {document.DepartmentHeadLine.Trim()}";

        return $"2 Контроль за виконанням наказу покласти на завідувача {departmentName}{head}";
    }

    private static string WorkPhrase(TopicOrderDocumentDto document) =>
        string.IsNullOrWhiteSpace(document.WorkPhrase)
            ? TopicOrderPhrases.FormatWorkPhrase(document.SessionType)
            : document.WorkPhrase;

    private static string FacultyLine(TopicOrderDocumentDto document)
    {
        TopicOrderDepartmentInfoDto info = document.DepartmentInfo;
        return string.IsNullOrWhiteSpace(info.FacultyGenitiveName)
            ? OrderUnitName.ForOrder(null, info.FacultyName)
            : info.FacultyGenitiveName;
    }

    private static Paragraph LevelParagraph(Body body) =>
        body.Descendants<Paragraph>()
            .First(paragraph =>
            {
                string text = ParagraphText(paragraph);
                return text.Contains("рівня вищої освіти", StringComparison.Ordinal)
                       && !text.Contains("Затвердити", StringComparison.Ordinal);
            });

    private static Paragraph FacultyParagraph(Body body) =>
        body.Descendants<Paragraph>()
            .First(paragraph =>
            {
                string text = ParagraphText(paragraph);
                return text.Contains("інформаційних технологій", StringComparison.Ordinal)
                       && !text.Contains("Положення", StringComparison.Ordinal)
                       && !text.Contains("Затвердити", StringComparison.Ordinal)
                       && !text.Contains("кафедр", StringComparison.Ordinal);
            });

    private static Paragraph RequiredParagraph(Body body, string contains)
    {
        Paragraph? paragraph = body.Descendants<Paragraph>()
            .FirstOrDefault(candidate => ParagraphText(candidate).Contains(contains, StringComparison.Ordinal));
        if (paragraph is null)
        {
            throw new InvalidOperationException($"Topic order template has no paragraph containing '{contains}'.");
        }

        return paragraph;
    }

    private static void SetPlainAndUnderlined(Paragraph paragraph, string prefix, string underlined, string suffix)
    {
        RunProperties? plain = CloneProperties(paragraph, expectUnderline: false);
        RunProperties? under = CloneProperties(paragraph, expectUnderline: true) ?? plain;
        foreach (Run run in paragraph.Elements<Run>().ToList())
        {
            run.Remove();
        }

        paragraph.Append(CreateRun(prefix, Clone(plain)));
        paragraph.Append(CreateRun(underlined, Clone(under)));
        paragraph.Append(CreateRun(suffix, Clone(plain)));
    }

    private static void SetParagraphText(Paragraph paragraph, string text)
    {
        Run? styleRun = paragraph.Elements<Run>().FirstOrDefault(run => run.Descendants<Text>().Any());
        RunProperties? properties = styleRun?.RunProperties?.CloneNode(true) as RunProperties;
        foreach (Run run in paragraph.Elements<Run>().ToList())
        {
            run.Remove();
        }

        paragraph.Append(CreateRun(text, properties));
    }

    private static RunProperties? Clone(RunProperties? properties) =>
        properties?.CloneNode(true) as RunProperties;

    private static Run CreateRun(string text, RunProperties? properties)
    {
        Run run = new();
        if (properties is not null)
        {
            run.Append(properties);
        }

        run.Append(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
        return run;
    }

    private static RunProperties? CloneProperties(Paragraph paragraph, bool expectUnderline)
    {
        foreach (Run run in paragraph.Elements<Run>())
        {
            if (run.RunProperties?.Underline is null == expectUnderline)
            {
                continue;
            }

            if (run.Descendants<Text>().Any())
            {
                return run.RunProperties?.CloneNode(true) as RunProperties;
            }
        }

        return null;
    }

    private static string ParagraphText(Paragraph paragraph) =>
        string.Concat(paragraph.Descendants<Text>().Select(text => text.Text));
}
