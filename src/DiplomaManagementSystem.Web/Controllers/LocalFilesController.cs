using System.Security.Claims;

using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Web.AdminPreview;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Controllers;

[Authorize]
public sealed class LocalFilesController(
    IDiplomaDocumentDownloadService downloads,
    IAdminPreviewService preview) : Controller
{
    [HttpGet("/diploma-documents/{documentId:guid}/download")]
    public async Task<IActionResult> Download(Guid documentId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId))
        {
            return Forbid();
        }

        if (preview.IsActivePreview(HttpContext))
        {
            AdminPreviewMode mode = preview.GetMode(HttpContext);
            Guid? selectedUserId = preview.GetImpersonatedUserId(HttpContext);
            if (!preview.RequiresImpersonation(mode)
                || selectedUserId is null
                || selectedUserId != userId
                || !Guid.TryParse(User.FindFirstValue(AdminPreviewClaimTypes.OriginalUserId), out _))
            {
                return Forbid();
            }
        }

        DownloadedDiplomaDocument? document = await downloads.OpenAsync(userId, documentId, cancellationToken);
        if (document is null)
        {
            return NotFound();
        }

        return File(document.Content, document.MimeType, document.FileName);
    }
}
