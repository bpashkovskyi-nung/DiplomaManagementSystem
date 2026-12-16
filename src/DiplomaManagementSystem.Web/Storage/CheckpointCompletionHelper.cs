using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Domain;
using DiplomaManagementSystem.Web.Areas.Employee.Models;

namespace DiplomaManagementSystem.Web.Storage;

internal static class CheckpointCompletionHelper
{
    public static bool TryGetRequiredDocument(
        CompleteCheckpointViewModel model,
        out UploadFileContent? content,
        out string? errorMessage)
    {
        if (model.Document is null || model.Document.Length == 0)
        {
            content = null;
            errorMessage = RequiresDocumentUpload(model)
                ? "Обов'язково додайте файл (PDF, DOCX або ODT)."
                : null;
            return errorMessage is null;
        }

        content = UploadFileMapper.ToUploadContent(model.Document);
        errorMessage = null;
        return true;
    }

    public static bool RequiresDocumentUpload(CompleteCheckpointViewModel model) =>
        model.RequiresDocumentFile && CheckpointOutcomeRules.RequiresDocument(model.Outcome);
}
