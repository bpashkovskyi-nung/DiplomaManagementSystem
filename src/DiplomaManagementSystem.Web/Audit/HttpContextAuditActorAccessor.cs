using System.Security.Claims;

using DiplomaManagementSystem.Application.Audit.Contracts;

namespace DiplomaManagementSystem.Web.Audit;

internal sealed class HttpContextAuditActorAccessor(IHttpContextAccessor httpContextAccessor)
    : IAuditActorAccessor
{
    public Guid? CurrentActorId
    {
        get
        {
            HttpContext? httpContext = httpContextAccessor.HttpContext;
            string? value = httpContext?.User.FindFirstValue("AdminPreview:OriginalUserId")
                            ?? httpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(value, out Guid actorId)
                ? actorId
                : null;
        }
    }

    public string? CurrentActorName =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Name);
}
