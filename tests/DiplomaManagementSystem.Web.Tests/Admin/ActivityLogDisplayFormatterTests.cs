using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Web.Areas.Admin;

namespace DiplomaManagementSystem.Web.Tests.Admin;

public sealed class ActivityLogDisplayFormatterTests
{
    [Fact]
    public void FormatAction_MapsKnownWorkflowActionsToUkrainianLabels()
    {
        (string Action, string Expected)[] cases =
        [
            ("SelectSupervisor", "Студент обрав керівника"),
            ("ConfirmSupervisor", "Керівник підтвердив студента"),
            ("RejectSupervisor", "Керівник відхилив заявку студента"),
            ("AutoRejectSupervisorOverflow", "Система автоматично відхилила заявку через вичерпання ліміту керівника"),
            ("SubmitTopic", "Студент подав тему"),
            ("SubmitTopicAsSupervisor", "Керівник подав тему"),
            ("ApproveTopicAsSupervisor", "Керівник затвердив тему"),
            ("RejectTopicAsSupervisor", "Керівник відхилив тему"),
            ("ApproveTopicAsDepartmentHead", "Завідувач кафедри затвердив тему"),
            ("RejectTopicAsDepartmentHead", "Завідувач кафедри відхилив тему"),
            ("CompleteAdmissionStep", "Завершено етап допуску"),
            ("UploadStudentWork", "Студент завантажив випускову роботу"),
            ("UploadCheckpointDocument", "Завантажено документ етапу допуску"),
            ("RequestDefenceDate", "Подано запит на дату захисту"),
            ("RecordMilestoneProgress", "Оновлено прогрес випускової роботи"),
            ("AssignReviewer", "Призначено рецензента"),
            ("OverrideSupervisor", "Секретар змінив керівника"),
            ("Admit", "Роботу допущено до захисту"),
            ("ConfirmDefenceDate", "Підтверджено дату захисту"),
            ("AddComment", "Додано коментар"),
            ("SecretaryOverrideAdmissionStep", "Секретар примусово змінив етап допуску"),
            ("Archive", "Сесію захисту заархівовано"),
            ("AdminRollbackSupervisorConfirmation", "Адміністратор скасував помилкове підтвердження керівника"),
        ];

        foreach ((string action, string expected) in cases)
        {
            Assert.Equal(expected, ActivityLogDisplayFormatter.FormatAction(action, nameof(Diploma)));
        }
    }

    [Theory]
    [InlineData("Create", nameof(Diploma), "Створено: диплом")]
    [InlineData("Update", nameof(DiplomaComment), "Оновлено: коментар до диплома")]
    [InlineData("Delete", nameof(DiplomaTopicVersion), "Видалено: версія теми")]
    [InlineData("Other", nameof(Diploma), "Виконано дію: Other")]
    public void FormatAction_FormatsCrudAndUnknownActions(string action, string entityType, string expected)
    {
        Assert.Equal(expected, ActivityLogDisplayFormatter.FormatAction(action, entityType));
    }

    [Theory]
    [InlineData(nameof(Diploma), "Диплом")]
    [InlineData(nameof(DiplomaComment), "Коментар до диплома")]
    [InlineData(nameof(DiplomaTopicVersion), "Версія теми")]
    [InlineData(nameof(DiplomaAdmissionStepAttempt), "Етап допуску")]
    [InlineData(nameof(DiplomaDocument), "Документ диплома")]
    [InlineData(nameof(DiplomaMilestoneProgress), "Прогрес диплома")]
    [InlineData(nameof(DefenceDatePreference), "Запит дати захисту")]
    [InlineData(nameof(DefenceSession), "Сесія захисту")]
    [InlineData(nameof(StudyGroup), "Навчальна група")]
    [InlineData(nameof(ApplicationUser), "Користувач")]
    [InlineData("Unmapped", "Unmapped")]
    public void FormatEntity_UsesLocalizedTypeAndStableIdPrefix(string entityType, string expectedType)
    {
        Guid id = Guid.Parse("61b83c87-8cf0-4a5f-9841-00f25c22f730");

        string result = ActivityLogDisplayFormatter.FormatEntity(id, entityType);

        Assert.Equal($"{expectedType} · {id.ToString("N")[..8]}", result);
    }
}
