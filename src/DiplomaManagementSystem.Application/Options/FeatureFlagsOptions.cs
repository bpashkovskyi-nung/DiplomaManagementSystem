namespace DiplomaManagementSystem.Application.Options;

public sealed class FeatureFlagsOptions
{
    public const string SectionName = "Features";

    /// <summary>
    /// When false: single-department mode (no SuperAdmin / multi-faculty UI).
    /// Default department comes from <see cref="OrganizationOptions.DepartmentName"/>.
    /// </summary>
    public bool MultiTenant { get; set; }
}
