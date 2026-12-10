using System.Text;

using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Notifications.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Domain.Enums;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Application.Notifications;

internal sealed class DiplomaStatusNotificationPublisher(
    IEmailSender emailSender,
    IUserDisplayQueries userDisplayQueries,
    IAnnualRoleQueries annualRoleQueries,
    IOptions<MailOptions> mailOptions,
    IOptions<BootstrapOptions> bootstrapOptions,
    ILogger<DiplomaStatusNotificationPublisher> logger) : IDiplomaStatusNotificationPublisher
{
    public async Task PublishAsync(
        DiplomaStatusNotification notification,
        CancellationToken cancellationToken = default)
    {
        MailOptions mail = mailOptions.Value;
        if (!mail.Enabled)
        {
            return;
        }

        HashSet<Guid> recipientIds = await ResolveRecipientUserIdsAsync(notification, cancellationToken);
        if (recipientIds.Count == 0)
        {
            logger.LogWarning(
                "Status notification {Kind} for diploma {DiplomaId} has no recipients.",
                notification.Kind,
                notification.DiplomaId);
            return;
        }

        NotificationContext context = await LoadContextAsync(notification, cancellationToken);

        Dictionary<Guid, ApplicationUser> users = await userDisplayQueries.LoadUsersAsync(
            recipientIds,
            cancellationToken);

        List<string> to = [];
        foreach (Guid userId in recipientIds)
        {
            if (!users.TryGetValue(userId, out ApplicationUser? user)
                || string.IsNullOrWhiteSpace(user.Email))
            {
                logger.LogWarning(
                    "Skipping recipient {UserId} for {Kind}: missing email.",
                    userId,
                    notification.Kind);
                continue;
            }

            to.Add(user.Email.Trim());
        }

        if (to.Count == 0)
        {
            return;
        }

        (string subject, string body) = BuildContent(notification, context, mail.AppBaseUrl);
        IReadOnlyList<string>? bcc = ResolveBcc(mail, bootstrapOptions.Value);

        await emailSender.SendAsync(new EmailMessage(to, subject, body, bcc), cancellationToken);
    }

    private async Task<NotificationContext> LoadContextAsync(
        DiplomaStatusNotification notification,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, StudentDisplayInfo> studentDisplays = await userDisplayQueries.LoadStudentDisplaysAsync(
            [notification.StudentId],
            cancellationToken);

        studentDisplays.TryGetValue(notification.StudentId, out StudentDisplayInfo? student);

        HashSet<Guid> nameIds = [];
        AddIfHasValue(nameIds, notification.SupervisorId);
        AddIfHasValue(nameIds, notification.ReviewerId);
        AddIfHasValue(nameIds, notification.PreviousSupervisorId);

        Dictionary<Guid, string> names = nameIds.Count == 0
            ? []
            : await userDisplayQueries.LoadFullNamesAsync(nameIds, cancellationToken);

        string? supervisorName = GetName(names, notification.SupervisorId);
        string? reviewerName = GetName(names, notification.ReviewerId);
        string? previousSupervisorName = GetName(names, notification.PreviousSupervisorId);

        return new NotificationContext(
            StudentName: student?.FullName,
            GroupName: student?.GroupName,
            SupervisorName: supervisorName,
            ReviewerName: reviewerName,
            PreviousSupervisorName: previousSupervisorName);
    }

    private static string? GetName(Dictionary<Guid, string> names, Guid? id) =>
        id.HasValue && names.TryGetValue(id.Value, out string? name) && !string.IsNullOrWhiteSpace(name)
            ? name.Trim()
            : null;

    private async Task<HashSet<Guid>> ResolveRecipientUserIdsAsync(
        DiplomaStatusNotification notification,
        CancellationToken cancellationToken)
    {
        HashSet<Guid> recipients = [];

        switch (notification.Kind)
        {
            case DiplomaStatusNotificationKind.SupervisorSelected:
            case DiplomaStatusNotificationKind.TopicSubmitted:
            case DiplomaStatusNotificationKind.WorkReadyDeclared:
                AddIfHasValue(recipients, notification.SupervisorId);
                break;

            case DiplomaStatusNotificationKind.SupervisorConfirmed:
            case DiplomaStatusNotificationKind.SupervisorRejected:
            case DiplomaStatusNotificationKind.TopicRejectedBySupervisor:
                recipients.Add(notification.StudentId);
                break;

            case DiplomaStatusNotificationKind.TopicApprovedBySupervisor:
                recipients.Add(notification.StudentId);
                Guid? headId = await annualRoleQueries.GetEmployeeIdForSessionRoleAsync(
                    notification.DefenceSessionId,
                    AnnualRoleType.DepartmentHead,
                    cancellationToken);
                AddIfHasValue(recipients, headId);
                break;

            case DiplomaStatusNotificationKind.TopicApprovedByHead:
                recipients.Add(notification.StudentId);
                AddIfHasValue(recipients, notification.SupervisorId);
                if (!notification.ReviewerAssigned)
                {
                    await AddSessionRoleAsync(
                        recipients,
                        notification,
                        AnnualRoleType.ExamCommissionSecretary,
                        cancellationToken);
                }

                break;

            case DiplomaStatusNotificationKind.TopicRejectedByHead:
                recipients.Add(notification.StudentId);
                AddIfHasValue(recipients, notification.SupervisorId);
                break;

            case DiplomaStatusNotificationKind.ReviewerAssigned:
                recipients.Add(notification.StudentId);
                AddIfHasValue(recipients, notification.ReviewerId);
                AddIfHasValue(recipients, notification.SupervisorId);
                break;

            case DiplomaStatusNotificationKind.SupervisorOverridden:
                recipients.Add(notification.StudentId);
                AddIfHasValue(recipients, notification.SupervisorId);
                if (notification.PreviousSupervisorId.HasValue
                    && notification.PreviousSupervisorId != notification.SupervisorId)
                {
                    recipients.Add(notification.PreviousSupervisorId.Value);
                }

                break;

            case DiplomaStatusNotificationKind.AdmissionCheckpointCompleted:
                recipients.Add(notification.StudentId);
                if (notification.CheckpointPassed == false)
                {
                    AddIfHasValue(recipients, notification.SupervisorId);
                }
                else
                {
                    await AddNextAdmissionActorAsync(recipients, notification, cancellationToken);
                }

                break;

            case DiplomaStatusNotificationKind.DefenceDateRequested:
                await AddSessionRoleAsync(
                    recipients,
                    notification,
                    AnnualRoleType.ExamCommissionSecretary,
                    cancellationToken);
                break;

            case DiplomaStatusNotificationKind.AdmissionCorrectionSubmitted:
                await AddCurrentAdmissionActorAsync(recipients, notification, cancellationToken);
                break;

            case DiplomaStatusNotificationKind.DiplomaAdmitted:
                recipients.Add(notification.StudentId);
                AddIfHasValue(recipients, notification.SupervisorId);
                Guid? secretaryId = await annualRoleQueries.GetEmployeeIdForSessionRoleAsync(
                    notification.DefenceSessionId,
                    AnnualRoleType.ExamCommissionSecretary,
                    cancellationToken);
                AddIfHasValue(recipients, secretaryId);
                break;
        }

        return recipients;
    }

    private async Task AddCurrentAdmissionActorAsync(
        HashSet<Guid> recipients,
        DiplomaStatusNotification notification,
        CancellationToken cancellationToken)
    {
        switch (notification.AdmissionStep)
        {
            case AdmissionStep.SupervisorFeedback:
                AddIfHasValue(recipients, notification.SupervisorId);
                break;

            case AdmissionStep.FormattingReview:
                await AddSessionRoleAsync(
                    recipients,
                    notification,
                    AnnualRoleType.FormattingReviewer,
                    cancellationToken);
                break;

            case AdmissionStep.AntiPlagiarismClearance:
                await AddSessionRoleAsync(
                    recipients,
                    notification,
                    AnnualRoleType.AntiPlagiarismOfficer,
                    cancellationToken);
                break;

            case AdmissionStep.ExternalReview:
                AddIfHasValue(recipients, notification.ReviewerId);
                break;
        }
    }

    private async Task AddNextAdmissionActorAsync(
        HashSet<Guid> recipients,
        DiplomaStatusNotification notification,
        CancellationToken cancellationToken)
    {
        switch (notification.AdmissionStep)
        {
            case AdmissionStep.SupervisorFeedback:
                await AddSessionRoleAsync(
                    recipients,
                    notification,
                    AnnualRoleType.FormattingReviewer,
                    cancellationToken);
                break;

            case AdmissionStep.FormattingReview:
                await AddSessionRoleAsync(
                    recipients,
                    notification,
                    AnnualRoleType.AntiPlagiarismOfficer,
                    cancellationToken);
                break;

            case AdmissionStep.AntiPlagiarismClearance:
                if (notification.ReviewerAssigned)
                {
                    AddIfHasValue(recipients, notification.ReviewerId);
                }
                else
                {
                    await AddSessionRoleAsync(
                        recipients,
                        notification,
                        AnnualRoleType.ExamCommissionSecretary,
                        cancellationToken);
                }

                break;

            case AdmissionStep.ExternalReview:
                await AddSessionRoleAsync(
                    recipients,
                    notification,
                    AnnualRoleType.ExamCommissionSecretary,
                    cancellationToken);
                break;
        }
    }

    private async Task AddSessionRoleAsync(
        HashSet<Guid> recipients,
        DiplomaStatusNotification notification,
        AnnualRoleType roleType,
        CancellationToken cancellationToken)
    {
        Guid? employeeId = await annualRoleQueries.GetEmployeeIdForSessionRoleAsync(
            notification.DefenceSessionId,
            roleType,
            cancellationToken);
        AddIfHasValue(recipients, employeeId);
    }

    private static void AddIfHasValue(HashSet<Guid> set, Guid? id)
    {
        if (id.HasValue && id.Value != Guid.Empty)
        {
            set.Add(id.Value);
        }
    }

    private static IReadOnlyList<string>? ResolveBcc(MailOptions mail, BootstrapOptions bootstrap)
    {
        if (!mail.BccAdmin)
        {
            return null;
        }

        string address = !string.IsNullOrWhiteSpace(mail.BccAdminEmail)
            ? mail.BccAdminEmail.Trim()
            : bootstrap.AdminEmail.Trim();

        return string.IsNullOrWhiteSpace(address) ? null : [address];
    }

    private static (string Subject, string Body) BuildContent(
        DiplomaStatusNotification notification,
        NotificationContext context,
        string appBaseUrl)
    {
        string summary = notification.Kind switch
        {
            DiplomaStatusNotificationKind.SupervisorSelected =>
                $"{StudentLabel(context)} обрав(ла) вас керівником дипломної роботи.",

            DiplomaStatusNotificationKind.SupervisorConfirmed =>
                $"Керівник {NameOrDash(context.SupervisorName)} підтвердив(ла) призначення.",

            DiplomaStatusNotificationKind.SupervisorRejected =>
                $"Керівник {NameOrDash(context.SupervisorName)} відхилив(ла) запит на керівництво.",

            DiplomaStatusNotificationKind.TopicSubmitted =>
                $"{StudentLabel(context)} подав(ла) тему на перевірку.",

            DiplomaStatusNotificationKind.TopicApprovedBySupervisor =>
                $"Керівник {NameOrDash(context.SupervisorName)} затвердив(ла) тему; очікується рішення завідувача кафедри.",

            DiplomaStatusNotificationKind.TopicRejectedBySupervisor =>
                $"Керівник {NameOrDash(context.SupervisorName)} відхилив(ла) тему.",

            DiplomaStatusNotificationKind.TopicApprovedByHead =>
                notification.ReviewerAssigned
                    ? "Завідувач кафедри затвердив тему."
                    : "Завідувач кафедри затвердив тему. Секретар ДЕК має призначити рецензента.",

            DiplomaStatusNotificationKind.TopicRejectedByHead =>
                "Завідувач кафедри відхилив тему.",

            DiplomaStatusNotificationKind.ReviewerAssigned =>
                $"Секретар ДЕК призначив рецензента для роботи студента {StudentLabel(context)}.",

            DiplomaStatusNotificationKind.SupervisorOverridden =>
                $"Секретар ДЕК змінив керівника для студента {StudentLabel(context)}.",

            DiplomaStatusNotificationKind.WorkReadyDeclared =>
                $"{StudentLabel(context)} оголосив(ла) роботу готовою до процедури допуску.",

            DiplomaStatusNotificationKind.AdmissionCheckpointCompleted =>
                BuildCheckpointSummary(notification),

            DiplomaStatusNotificationKind.DiplomaAdmitted =>
                $"Дипломну роботу студента {StudentLabel(context)} допущено до захисту.",

            DiplomaStatusNotificationKind.DefenceDateRequested =>
                "Подано запит на дату захисту. Секретар ДЕК має підтвердити дату.",

            DiplomaStatusNotificationKind.AdmissionCorrectionSubmitted =>
                $"{StudentLabel(context)} завантажив(ла) виправлену роботу. Потрібна повторна перевірка.",

            _ => "Статус дипломної роботи змінено.",
        };

        string subject = notification.Kind switch
        {
            DiplomaStatusNotificationKind.SupervisorSelected => "Система управління випусковими роботами: запит на керівництво",
            DiplomaStatusNotificationKind.SupervisorConfirmed => "Система управління випусковими роботами: керівника підтверджено",
            DiplomaStatusNotificationKind.SupervisorRejected => "Система управління випусковими роботами: керівника відхилено",
            DiplomaStatusNotificationKind.TopicSubmitted => "Система управління випусковими роботами: подано тему",
            DiplomaStatusNotificationKind.TopicApprovedBySupervisor => "Система управління випусковими роботами: тему затверджено керівником",
            DiplomaStatusNotificationKind.TopicRejectedBySupervisor => "Система управління випусковими роботами: тему відхилено керівником",
            DiplomaStatusNotificationKind.TopicApprovedByHead => "Система управління випусковими роботами: тему затверджено завідувачем",
            DiplomaStatusNotificationKind.TopicRejectedByHead => "Система управління випусковими роботами: тему відхилено завідувачем",
            DiplomaStatusNotificationKind.ReviewerAssigned => "Система управління випусковими роботами: призначено рецензента",
            DiplomaStatusNotificationKind.SupervisorOverridden => "Система управління випусковими роботами: змінено керівника",
            DiplomaStatusNotificationKind.WorkReadyDeclared => "Система управління випусковими роботами: робота готова до допуску",
            DiplomaStatusNotificationKind.AdmissionCheckpointCompleted => BuildCheckpointSubject(notification),
            DiplomaStatusNotificationKind.DiplomaAdmitted => "Система управління випусковими роботами: роботу допущено до захисту",
            DiplomaStatusNotificationKind.DefenceDateRequested => "Система управління випусковими роботами: запит на дату захисту",
            DiplomaStatusNotificationKind.AdmissionCorrectionSubmitted =>
                $"Система управління випусковими роботами: повторна перевірка — {CorrectionStepName(notification)}",
            _ => "Система управління випусковими роботами: зміна статусу",
        };

        StringBuilder body = new();
        body.AppendLine(summary);
        body.AppendLine();
        AppendDetails(body, notification, context);

        if (!string.IsNullOrWhiteSpace(appBaseUrl))
        {
            body.AppendLine();
            body.Append("Перейти в систему: ");
            body.Append(appBaseUrl.TrimEnd('/'));
        }

        return (subject, body.ToString().TrimEnd());
    }

    private static void AppendDetails(
        StringBuilder body,
        DiplomaStatusNotification notification,
        NotificationContext context)
    {
        AppendField(body, "Студент", context.StudentName);
        AppendField(body, "Група", context.GroupName);

        if (notification.Kind is DiplomaStatusNotificationKind.SupervisorOverridden)
        {
            AppendField(body, "Попередній керівник", context.PreviousSupervisorName);
            AppendField(body, "Новий керівник", context.SupervisorName);
        }
        else
        {
            AppendField(body, "Керівник", context.SupervisorName);
        }

        AppendField(body, "Рецензент", context.ReviewerName);
        AppendField(body, "Тема", FormatTopic(notification.TopicTitle));

        if (notification.AdmissionStep.HasValue)
        {
            AppendField(
                body,
                "Крок допуску",
                WorkflowUkrainianLabels.FormatAdmissionStep(notification.AdmissionStep.Value));
        }

        if (notification.CheckpointPassed.HasValue)
        {
            AppendField(
                body,
                "Результат",
                notification.CheckpointPassed.Value ? "Допущено" : "Не допущено");
        }

        string detailLabel = notification.Kind switch
        {
            DiplomaStatusNotificationKind.TopicRejectedBySupervisor
                or DiplomaStatusNotificationKind.TopicRejectedByHead
                or DiplomaStatusNotificationKind.SupervisorRejected => "Причина",
            DiplomaStatusNotificationKind.SupervisorOverridden => "Підстава",
            DiplomaStatusNotificationKind.AdmissionCheckpointCompleted => "Коментар",
            DiplomaStatusNotificationKind.DefenceDateRequested => "Запрошена дата",
            _ => "Коментар",
        };

        AppendField(body, detailLabel, TrimOrNull(notification.Detail));
    }

    private static string BuildCheckpointSummary(DiplomaStatusNotification notification)
    {
        string stepName = notification.AdmissionStep.HasValue
            ? WorkflowUkrainianLabels.FormatAdmissionStep(notification.AdmissionStep.Value)
            : "крок допуску";
        bool passed = notification.CheckpointPassed != false;
        string outcome = passed ? "успішно пройдено" : "не пройдено";
        string summary = $"Крок допуску «{stepName}» {outcome}.";
        if (!passed)
        {
            return summary;
        }

        string? nextAction = NextAdmissionAction(notification);
        return nextAction is null ? summary : $"{summary} {nextAction}";
    }

    private static string CorrectionStepName(DiplomaStatusNotification notification) =>
        notification.AdmissionStep.HasValue
            ? WorkflowUkrainianLabels.FormatAdmissionStepInline(notification.AdmissionStep.Value)
            : "крок допуску";

    private static string? NextAdmissionAction(DiplomaStatusNotification notification) =>
        notification.AdmissionStep switch
        {
            AdmissionStep.SupervisorFeedback => "Нормоконтролер має перевірити оформлення.",
            AdmissionStep.FormattingReview => "Відповідальний за антиплагіат має провести перевірку.",
            AdmissionStep.AntiPlagiarismClearance when notification.ReviewerAssigned =>
                "Рецензент має підготувати рецензію.",
            AdmissionStep.AntiPlagiarismClearance => "Секретар ДЕК має призначити рецензента.",
            AdmissionStep.ExternalReview => "Секретар ДЕК має оформити допуск до захисту.",
            _ => null,
        };

    private static string BuildCheckpointSubject(DiplomaStatusNotification notification)
    {
        string stepName = notification.AdmissionStep.HasValue
            ? WorkflowUkrainianLabels.FormatAdmissionStep(notification.AdmissionStep.Value)
            : "крок допуску";
        if (notification.CheckpointPassed == false)
        {
            return $"Система управління випусковими роботами: {stepName} — не пройдено";
        }

        string? nextAction = notification.AdmissionStep switch
        {
            AdmissionStep.SupervisorFeedback => "потрібен нормоконтроль",
            AdmissionStep.FormattingReview => "потрібна перевірка на антиплагіат",
            AdmissionStep.AntiPlagiarismClearance when notification.ReviewerAssigned => "потрібна рецензія",
            AdmissionStep.AntiPlagiarismClearance => "потрібно призначити рецензента",
            AdmissionStep.ExternalReview => "потрібен допуск до захисту",
            _ => null,
        };

        return nextAction is null
            ? $"Система управління випусковими роботами: {stepName} — успішно"
            : $"Система управління випусковими роботами: {nextAction}";
    }

    private static string StudentLabel(NotificationContext context)
    {
        string name = NameOrDash(context.StudentName);
        if (string.IsNullOrWhiteSpace(context.GroupName))
        {
            return name;
        }

        return $"{name} (група {context.GroupName.Trim()})";
    }

    private static string NameOrDash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();

    private static string? FormatTopic(string? topicTitle) =>
        string.IsNullOrWhiteSpace(topicTitle) ? null : topicTitle.Trim();

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void AppendField(StringBuilder body, string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        body.Append(label);
        body.Append(": ");
        body.AppendLine(value.Trim());
    }

    private sealed record NotificationContext(
        string? StudentName,
        string? GroupName,
        string? SupervisorName,
        string? ReviewerName,
        string? PreviousSupervisorName);
}
