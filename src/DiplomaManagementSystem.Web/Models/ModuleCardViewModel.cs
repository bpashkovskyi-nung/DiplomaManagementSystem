using DiplomaManagementSystem.Web.AdminPreview;

namespace DiplomaManagementSystem.Web.Models;

public sealed record ModuleCardViewModel(
    string Title,
    string Description,
    string Icon,
    string Area,
    string Controller,
    AdminPreviewMode? PreviewMode = null);
