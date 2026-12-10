using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Secretary.Documents;
using DiplomaManagementSystem.Application.Secretary.Documents.Dtos;

using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace DiplomaManagementSystem.Application.Tests.Secretary.Documents;

public sealed class TopicOrderDocxGeneratorTests
{
    [Fact]
    public void Generate_ProducesDocxWithStudentName()
    {
        TopicOrderDocxGenerator generator = new(Microsoft.Extensions.Options.Options.Create(new OrganizationOptions
        {
            UniversityName = "Тестовий університет",
            SpecialtyName = "Комп'ютерна інженерія",
            SpecialtyCode = "123",
            FacultyName = "ФІТ",
            DepartmentName = "кафедри КСМ",
            RectorName = "Тест Ректор",
        }));

        TopicOrderDocumentDto document = new(
            "42",
            2026,
            "першого бакалаврського рівня вищої освіти",
            "КІ-22-1",
            "четвертого курсу",
            new TopicOrderDepartmentInfoDto("123", "Комп'ютерна інженерія", "ФІТ", "очної форми навчання", "кафедри КСМ"),
            [new TopicOrderStudentRowDto("Студент Тест Тестович", "Тема роботи", "доц. Керівник К.К.", "асист. Рецензент Р.Р.")],
            [new TopicOrderReviewerRowDto("доц. Рецензент Р.Р.", 1)],
            "асист. Нормоконтроль Н.Н.",
            "проф. Завідувач З.З.",
            []);

        byte[] content = generator.Generate(document);

        Assert.NotEmpty(content);
        Assert.Equal(0x50, content[0]);
        Assert.Equal(0x4B, content[1]);

        string documentText = ExtractDocumentText(content);
        Assert.Contains("Студент Тест Тестович", documentText);
        Assert.Contains("Тема роботи", documentText);
        Assert.Contains("асист. Рецензент Р.Р.", documentText);
        Assert.Contains("1 Затвердити теми, керівників та рецензентів бакалаврських робіт", documentText);
        Assert.Contains("2 Контроль за виконанням наказу", documentText);
        Assert.Contains("Положення про підготовку бакалаврів", documentText);
        Assert.Contains("Проєкт вносить", documentText);
        Assert.Contains("Готує виконавець", documentText);
        Assert.Contains("2026р", documentText);
        Assert.DoesNotContain("Призначити рецензентів", documentText);
        Assert.DoesNotContain("нормоконтроль", documentText, StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractDocumentText(byte[] content)
    {
        using MemoryStream stream = new(content);
        using var wordDocument = WordprocessingDocument.Open(stream, false);
        Body body = wordDocument.MainDocumentPart!.Document!.Body!;
        return string.Concat(body.Descendants<Text>().Select(text => text.Text));
    }
}
