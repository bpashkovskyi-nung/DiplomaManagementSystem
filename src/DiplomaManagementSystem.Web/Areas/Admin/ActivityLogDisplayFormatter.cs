using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Web.Areas.Admin;

internal static class ActivityLogDisplayFormatter
{
    public static string FormatAction(string action, string entityType) =>
        action switch
        {
            "SelectSupervisor" => "Студент обрав керівника",
            "ConfirmSupervisor" => "Керівник підтвердив студента",
            "RejectSupervisor" => "Керівник відхилив заявку студента",
            "AutoRejectSupervisorOverflow" => "Система автоматично відхилила заявку через вичерпання ліміту керівника",
            "SubmitTopic" => "Студент подав тему",
            "SubmitTopicAsSupervisor" => "Керівник подав тему",
            "ApproveTopicAsSupervisor" => "Керівник затвердив тему",
            "RejectTopicAsSupervisor" => "Керівник відхилив тему",
            "ApproveTopicAsDepartmentHead" => "Завідувач кафедри затвердив тему",
            "RejectTopicAsDepartmentHead" => "Завідувач кафедри відхилив тему",
            "CompleteAdmissionStep" => "Завершено етап допуску",
            "UploadStudentWork" => "Студент завантажив випускову роботу",
            "UploadCheckpointDocument" => "Завантажено документ етапу допуску",
            "RequestDefenceDate" => "Подано запит на дату захисту",
            "RecordMilestoneProgress" => "Оновлено прогрес випускової роботи",
            "AssignReviewer" => "Призначено рецензента",
            "OverrideSupervisor" => "Секретар змінив керівника",
            "Admit" => "Роботу допущено до захисту",
            "ConfirmDefenceDate" => "Підтверджено дату захисту",
            "AddComment" => "Додано коментар",
            "SecretaryOverrideAdmissionStep" => "Секретар примусово змінив етап допуску",
            "Archive" => "Сесію захисту заархівовано",
            "AdminRollbackSupervisorConfirmation" => "Адміністратор скасував помилкове підтвердження керівника",
            "Create" => $"Створено: {FormatEntityType(entityType).ToLowerInvariant()}",
            "Update" => $"Оновлено: {FormatEntityType(entityType).ToLowerInvariant()}",
            "Delete" => $"Видалено: {FormatEntityType(entityType).ToLowerInvariant()}",
            _ => $"Виконано дію: {action}",
        };

    public static string FormatEntity(Guid entityId, string entityType) =>
        $"{FormatEntityType(entityType)} · {entityId.ToString("N")[..8]}";

    private static string FormatEntityType(string entityType) =>
        entityType switch
        {
            nameof(Diploma) => "Диплом",
            nameof(DiplomaComment) => "Коментар до диплома",
            nameof(DiplomaTopicVersion) => "Версія теми",
            nameof(DiplomaAdmissionStepAttempt) => "Етап допуску",
            nameof(DiplomaDocument) => "Документ диплома",
            nameof(DiplomaMilestoneProgress) => "Прогрес диплома",
            nameof(DefenceDatePreference) => "Запит дати захисту",
            nameof(DefenceSession) => "Сесія захисту",
            nameof(StudyGroup) => "Навчальна група",
            nameof(ApplicationUser) => "Користувач",
            _ => entityType,
        };
}
