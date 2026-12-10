using System.ComponentModel.DataAnnotations;

namespace DiplomaManagementSystem.Web.Areas.Admin.Models;

public sealed class SpecialtyIndexViewModel
{
    public IReadOnlyList<SpecialtyListItemViewModel> Items { get; set; } = [];
}

public sealed class SpecialtyListItemViewModel
{
    public Guid Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    public int StudyGroupCount { get; init; }
}

public sealed class SpecialtyDetailsViewModel
{
    public Guid Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? EducationalProgram { get; init; }

    public bool IsActive { get; init; }

    public int StudyGroupCount { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public bool CanDelete => StudyGroupCount == 0;
}

public sealed class SpecialtyFormViewModel
{
    public Guid? Id { get; set; }

    public Guid DepartmentId { get; set; }

    [Required(ErrorMessage = "Код обов'язковий.")]
    [MaxLength(64)]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Назва обов'язкова.")]
    [MaxLength(256)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(256)]
    public string? EducationalProgram { get; set; }
}
