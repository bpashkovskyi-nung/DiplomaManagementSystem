using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Secretary.Documents.Contracts;
using DiplomaManagementSystem.Application.Secretary.Documents.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Secretary.Documents;

internal sealed class TopicOrderDocumentService(
    IApplicationDbContext dbContext,
    IDefenceSessionQueries defenceSessionQueries,
    IStudyGroupQueries studyGroupQueries,
    IUserDisplayQueries userDisplayQueries,
    IAnnualRoleQueries annualRoleQueries,
    TopicOrderDocxGenerator docxGenerator) : ITopicOrderDocumentService
{
    private const string MissingLabel = "—";

    public async Task<TopicOrderFormDto?> GetFormAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        DefenceSessionSummary? session = await defenceSessionQueries.FindSummaryAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return null;
        }

        List<StudyGroupOption> groups = await studyGroupQueries.ListOptionsForSessionAsync(sessionId, cancellationToken);
        string sessionLabel = SecretarySessionLabel.Format(session.Year, session.Type, session.Semester);

        return new TopicOrderFormDto(
            sessionId,
            sessionLabel,
            groups
                .Select(group => new TopicOrderStudyGroupOptionDto(group.Id, group.Name, group.Course))
                .ToList(),
            session.Year);
    }

    public async Task<TopicOrderPreviewDto?> BuildPreviewAsync(
        TopicOrderGenerateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        TopicOrderDocumentDto? document = await BuildDocumentAsync(request, cancellationToken);
        if (document is null)
        {
            return null;
        }

        bool canGenerate = true;

        return new TopicOrderPreviewDto(document, canGenerate);
    }

    public async Task<byte[]?> ExportDocxAsync(
        TopicOrderGenerateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        TopicOrderPreviewDto? preview = await BuildPreviewAsync(request, cancellationToken);
        if (preview is null || !preview.CanGenerate)
        {
            return null;
        }

        return docxGenerator.Generate(preview.Document);
    }

    private async Task<TopicOrderDocumentDto?> BuildDocumentAsync(
        TopicOrderGenerateRequestDto request,
        CancellationToken cancellationToken)
    {
        DefenceSessionSummary? session = await defenceSessionQueries.FindSummaryAsync(request.SessionId, cancellationToken);
        if (session is null)
        {
            return null;
        }

        List<string> warnings = [];
        var selectedGroupIds = request.StudyGroupIds.ToHashSet();

        List<StudyGroup> selectedGroups = await dbContext.StudyGroups
            .AsNoTracking()
            .Where(group => group.DefenceSessionId == request.SessionId && selectedGroupIds.Contains(group.Id))
            .OrderBy(group => group.Name)
            .ToListAsync(cancellationToken);

        if (selectedGroups.Count != selectedGroupIds.Count)
        {
            throw new DomainException("Обрано недійсну групу для цієї сесії.");
        }

        var specialtyIds = selectedGroups.Select(group => group.SpecialtyId).ToHashSet();
        if (specialtyIds.Count > 1)
        {
            throw new DomainException("Помилка: обрані групи мають різні спеціальності. Згенеруйте окремі накази.");
        }

        var studyForms = selectedGroups.Select(group => group.StudyForm).ToHashSet(StringComparer.Ordinal);
        if (studyForms.Count > 1)
        {
            throw new DomainException("Помилка: обрані групи мають різну форму навчання. Згенеруйте окремі накази.");
        }

        List<Diploma> diplomas = await ListEligibleDiplomasAsync(
            request.SessionId,
            selectedGroupIds,
            cancellationToken);

        if (diplomas.Count == 0)
        {
            warnings.Add("У обраних групах немає студентів.");
        }

        HashSet<Guid> userIds = CollectUserIds(diplomas);
        Guid? formattingReviewerId = await annualRoleQueries.GetEmployeeIdForSessionRoleAsync(
            request.SessionId,
            AnnualRoleType.FormattingReviewer,
            cancellationToken);
        Guid? departmentHeadId = await annualRoleQueries.GetEmployeeIdForSessionRoleAsync(
            request.SessionId,
            AnnualRoleType.DepartmentHead,
            cancellationToken);
        Guid? secretaryId = await annualRoleQueries.GetEmployeeIdForSessionRoleAsync(
            request.SessionId,
            AnnualRoleType.ExamCommissionSecretary,
            cancellationToken);

        if (formattingReviewerId.HasValue)
        {
            userIds.Add(formattingReviewerId.Value);
        }

        if (departmentHeadId.HasValue)
        {
            userIds.Add(departmentHeadId.Value);
        }

        if (secretaryId.HasValue)
        {
            userIds.Add(secretaryId.Value);
        }

        Dictionary<Guid, ApplicationUser> users = await userDisplayQueries.LoadUsersAsync(userIds, cancellationToken);

        var students = diplomas
            .Select(diploma => MapStudentRow(diploma, users, warnings))
            .OrderBy(row => PersonNameSort.SurnameKey(row.StudentFullName), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(row => row.StudentFullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var reviewers = diplomas
            .Where(diploma => diploma.ReviewerId.HasValue)
            .GroupBy(diploma => diploma.ReviewerId!.Value)
            .Select(group =>
            {
                users.TryGetValue(group.Key, out ApplicationUser? reviewer);
                string line = reviewer is null
                    ? MissingLabel
                    : EmployeeOrderNameFormatter.Format(reviewer);

                if (reviewer is not null && reviewer.AcademicRank is null)
                {
                    warnings.Add($"Рецензент {reviewer.FullName} без вченого звання — у наказі без префікса.");
                }

                return new TopicOrderReviewerRowDto(line, group.Count());
            })
            .OrderBy(row => row.ReviewerLine, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        string? formattingReviewerLine = null;
        if (formattingReviewerId is { } formattingId)
        {
            if (users.TryGetValue(formattingId, out ApplicationUser? formattingReviewer))
            {
                formattingReviewerLine = EmployeeOrderNameFormatter.Format(formattingReviewer);
            }
        }

        string? departmentHeadLine = null;
        if (departmentHeadId is { } headId)
        {
            if (users.TryGetValue(headId, out ApplicationUser? departmentHead))
            {
                departmentHeadLine = EmployeeOrderNameFormatter.FormatHeadLine(departmentHead);
            }
        }

        string? secretaryLine = null;
        if (secretaryId is { } preparedById
            && users.TryGetValue(preparedById, out ApplicationUser? secretary))
        {
            secretaryLine = EmployeeOrderNameFormatter.Format(secretary);
        }

        TopicOrderDepartmentInfoDto departmentInfo =
            await LoadAcademicInfoFromGroupsAsync(selectedGroups, cancellationToken);

        return new TopicOrderDocumentDto(
            (request.OrderNumber ?? string.Empty).Trim(),
            request.Year,
            TopicOrderPhrases.FormatSessionLevelPhrase(session.Type),
            TopicOrderPhrases.FormatGroupsClause(selectedGroups.Select(group => group.Name).ToList()),
            string.Empty,
            departmentInfo,
            students,
            reviewers,
            formattingReviewerLine,
            departmentHeadLine,
            warnings,
            session.Type,
            TopicOrderPhrases.FormatWorkPhrase(session.Type),
            secretaryLine);
    }

    private async Task<TopicOrderDepartmentInfoDto> LoadAcademicInfoFromGroupsAsync(
        IReadOnlyList<StudyGroup> selectedGroups,
        CancellationToken cancellationToken)
    {
        StudyGroup group = selectedGroups[0];

        Specialty? specialty = await dbContext.Specialties
            .AsNoTracking()
            .Include(item => item.Department)
            .ThenInclude(department => department.Faculty)
            .FirstOrDefaultAsync(item => item.Id == group.SpecialtyId, cancellationToken);

        if (specialty is null)
        {
            throw new DomainException("Спеціальність групи не знайдена.");
        }

        Department department = specialty.Department
            ?? throw new DomainException("Кафедру спеціальності не знайдено.");
        string facultyName = department.Faculty?.Name ?? string.Empty;

        return new TopicOrderDepartmentInfoDto(
            specialty.Code,
            specialty.Name,
            facultyName,
            group.StudyForm,
            department.Name,
            specialty.EducationalProgram ?? string.Empty,
            OrderUnitName.ForOrder(department.Faculty?.GenitiveName, facultyName),
            OrderUnitName.ForOrder(department.GenitiveName, department.Name),
            department.ShortName ?? string.Empty);
    }

    private async Task<List<Diploma>> ListEligibleDiplomasAsync(
        Guid sessionId,
        HashSet<Guid> studyGroupIds,
        CancellationToken cancellationToken)
    {
        List<Diploma> diplomas = await dbContext.Diplomas
            .AsNoTracking()
            .Include(diploma => diploma.TopicVersions)
            .Where(diploma => diploma.DefenceSessionId == sessionId)
            .ToListAsync(cancellationToken);

        if (diplomas.Count == 0)
        {
            return [];
        }

        var studentIds = diplomas.Select(diploma => diploma.StudentId).ToHashSet();
        Dictionary<Guid, Guid?> studentGroups = await dbContext.Users
            .AsNoTracking()
            .Where(user => studentIds.Contains(user.Id))
            .Select(user => new { user.Id, user.StudyGroupId })
            .ToDictionaryAsync(user => user.Id, user => user.StudyGroupId, cancellationToken);

        return diplomas
            .Where(diploma => studentGroups.TryGetValue(diploma.StudentId, out Guid? groupId)
                              && groupId is not null
                              && studyGroupIds.Contains(groupId.Value))
            .ToList();
    }

    private static HashSet<Guid> CollectUserIds(IReadOnlyList<Diploma> diplomas)
    {
        var userIds = diplomas.Select(diploma => diploma.StudentId).ToHashSet();
        foreach (Diploma diploma in diplomas)
        {
            if (diploma.SupervisorId.HasValue)
            {
                userIds.Add(diploma.SupervisorId.Value);
            }

            if (diploma.ReviewerId.HasValue)
            {
                userIds.Add(diploma.ReviewerId.Value);
            }
        }

        return userIds;
    }

    private static TopicOrderStudentRowDto MapStudentRow(
        Diploma diploma,
        IReadOnlyDictionary<Guid, ApplicationUser> users,
        ICollection<string> warnings)
    {
        users.TryGetValue(diploma.StudentId, out ApplicationUser? student);
        string studentName = student?.FullName ?? string.Empty;

        string topic = diploma.TopicVersions
            .OrderByDescending(version => version.VersionNumber)
            .Select(version => version.Title)
            .FirstOrDefault() ?? string.Empty;

        string supervisorLine = string.Empty;
        if (diploma.SupervisorId.HasValue && users.TryGetValue(diploma.SupervisorId.Value, out ApplicationUser? supervisor))
        {
            supervisorLine = EmployeeOrderNameFormatter.FormatRoleLine(supervisor);
            if (supervisor.AcademicRank is null)
            {
                warnings.Add($"Керівник {supervisor.FullName} без вченого звання — у наказі без префікса.");
            }
        }

        string reviewerLine = string.Empty;
        if (diploma.ReviewerId.HasValue && users.TryGetValue(diploma.ReviewerId.Value, out ApplicationUser? reviewer))
        {
            reviewerLine = EmployeeOrderNameFormatter.FormatRoleLine(reviewer);
            if (reviewer.AcademicRank is null)
            {
                warnings.Add($"Рецензент {reviewer.FullName} без вченого звання — у наказі без префікса.");
            }
        }

        return new TopicOrderStudentRowDto(studentName, topic, supervisorLine, reviewerLine);
    }
}
