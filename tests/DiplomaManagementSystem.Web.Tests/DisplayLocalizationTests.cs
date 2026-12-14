using System.Globalization;

using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Web.Tests;

public sealed class DisplayLocalizationTests
{
    public DisplayLocalizationTests()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("uk-UA");
    }

    [Fact]
    public void UkrainianDisplay_FormatsAnnualRoleTypes()
    {
        Assert.Equal("Завідувач кафедри", UkrainianDisplay.FormatAnnualRoleType(AnnualRoleType.DepartmentHead));
        Assert.Equal("Секретар ДЕК", UkrainianDisplay.FormatAnnualRoleType(AnnualRoleType.ExamCommissionSecretary));
        Assert.Equal("Відповідальний за антиплагіат", UkrainianDisplay.FormatAnnualRoleType(AnnualRoleType.AntiPlagiarismOfficer));
        Assert.Equal("Нормоконтролер", UkrainianDisplay.FormatAnnualRoleType(AnnualRoleType.FormattingReviewer));
        Assert.Equal("Голова ЕК", UkrainianDisplay.FormatEnum(ExaminationCommissionRole.Chair));
        Assert.Equal("Член ЕК", UkrainianDisplay.FormatEnum(ExaminationCommissionRole.Member));
    }

    [Fact]
    public void UkrainianDisplay_FormatsOtherEnumLabels()
    {
        Assert.Equal("Очікує призначення рецензента", UkrainianDisplay.FormatDiplomaLifecycleStatus(DiplomaLifecycleStatus.TopicApproved));
        Assert.Equal("Робота в процесі", UkrainianDisplay.FormatDiplomaLifecycleStatus(DiplomaLifecycleStatus.WorkInProgressByStudent));
        Assert.Equal("Готово до допуску", UkrainianDisplay.FormatDiplomaLifecycleStatus(DiplomaLifecycleStatus.ReadyForAdmission));
        Assert.Equal("Нормоконтроль", UkrainianDisplay.FormatAdmissionStep(AdmissionStep.FormattingReview));
        Assert.Equal("Бакалавр", UkrainianDisplay.FormatDefenceSessionType(DefenceSessionType.Bachelor));
        Assert.Equal("Робота студента", UkrainianDisplay.FormatDiplomaDocumentKind(DiplomaDocumentKind.StudentWork));
    }

    [Theory]
    [InlineData(DiplomaLifecycleStatus.AwaitingSupervisor, "bg-secondary")]
    [InlineData(DiplomaLifecycleStatus.SupervisorConfirmed, "bg-info")]
    [InlineData(DiplomaLifecycleStatus.TopicInReview, "bg-warning text-dark")]
    [InlineData(DiplomaLifecycleStatus.TopicApproved, "bg-primary")]
    [InlineData(DiplomaLifecycleStatus.WorkInProgressByStudent, "bg-primary")]
    [InlineData(DiplomaLifecycleStatus.DocumentsInProgress, "bg-info")]
    [InlineData(DiplomaLifecycleStatus.ReadyForAdmission, "bg-success")]
    [InlineData(DiplomaLifecycleStatus.Admitted, "bg-success")]
    public void LifecycleBadgeClass_MapsStatusToExpectedColor(DiplomaLifecycleStatus status, string expectedClass)
    {
        Assert.Equal(expectedClass, UkrainianDisplay.LifecycleBadgeClass(status));
    }
}
