using System.Security.Claims;

using DiplomaManagementSystem.Application.Secretary.Contracts;
using DiplomaManagementSystem.Application.Secretary.Documents;
using DiplomaManagementSystem.Application.Secretary.Documents.Contracts;
using DiplomaManagementSystem.Application.Secretary.Documents.Dtos;
using DiplomaManagementSystem.Application.Secretary.Dtos;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Secretary.Controllers;
using DiplomaManagementSystem.Web.Areas.Secretary.Models;
using DiplomaManagementSystem.Web.Secretary;


using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Tests.Secretary;

public sealed class DocumentsControllerTests
{
    private static readonly Guid SessionId = Guid.NewGuid();
    private static readonly Guid GroupId = Guid.NewGuid();

    [Fact]
    public async Task TopicOrderGet_WithoutSelectedOrAccessibleSession_RedirectsToSessionPicker()
    {
        Assert.IsType<RedirectToActionResult>(await CreateController(new(), null).TopicOrder(CancellationToken.None));
        Assert.IsType<RedirectToActionResult>(await CreateController(new() { SessionId = SessionId }, false).TopicOrder(CancellationToken.None));
    }

    [Fact]
    public async Task TopicOrderGet_WithoutFormRedirectsToSessionPicker()
    {
        DocumentsController controller = CreateController(new() { SessionId = SessionId }, true, new FakeTopicOrderDocumentService());

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(await controller.TopicOrder(CancellationToken.None));

        Assert.Equal("Select", result.ActionName);
        Assert.Equal("Session", result.ControllerName);
    }

    [Fact]
    public async Task TopicOrderGet_MapsFormAndGroups()
    {
        FakeTopicOrderDocumentService service = new() { Form = Form() };
        DocumentsController controller = CreateController(new() { SessionId = SessionId }, true, service);

        ViewResult result = Assert.IsType<ViewResult>(await controller.TopicOrder(CancellationToken.None));
        TopicOrderViewModel model = Assert.IsType<TopicOrderViewModel>(result.Model);

        Assert.Equal(SessionId, model.SessionId);
        Assert.Equal("2026 — Бакалавр", model.SessionLabel);
        Assert.Equal(2026, model.Year);
        Assert.Collection(model.StudyGroups, group => Assert.Equal(GroupId, group.Id));
    }

    [Fact]
    public async Task TopicOrderPost_WhenValidationFailsReloadsSessionForm()
    {
        FakeTopicOrderDocumentService service = new() { Form = Form() };
        DocumentsController controller = CreateController(new() { SessionId = SessionId }, true, service);

        ViewResult result = Assert.IsType<ViewResult>(await controller.TopicOrder(
            new TopicOrderViewModel { OrderNumber = "12", SelectedStudyGroupIds = [] }, CancellationToken.None));
        TopicOrderViewModel model = Assert.IsType<TopicOrderViewModel>(result.Model);

        Assert.False(controller.ModelState.IsValid);
        Assert.Equal(SessionId, model.SessionId);
        Assert.Single(model.StudyGroups);
        Assert.Equal("2026 — Бакалавр", model.SessionLabel);
        Assert.Null(service.LastExportRequest);
    }

    [Fact]
    public async Task TopicOrderPost_WhenExportSucceeds_ReturnsDocxFile()
    {
        FakeTopicOrderDocumentService service = new() { Content = [1, 2, 3] };
        DocumentsController controller = CreateController(new() { SessionId = SessionId }, true, service);

        FileContentResult result = Assert.IsType<FileContentResult>(await controller.TopicOrder(
            new TopicOrderViewModel
            {
                OrderNumber = "  15/26  ",
                Year = 2026,
                SelectedStudyGroupIds = [GroupId],
            }, CancellationToken.None));

        Assert.Equal([1, 2, 3], result.FileContents);
        Assert.Equal("nakaz-temy-15/26.docx", result.FileDownloadName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.wordprocessingml.document", result.ContentType);
        Assert.Equal(SessionId, service.LastExportRequest!.SessionId);
    }

    [Fact]
    public async Task TopicOrderPost_WhenNoContentReturnsPreviewWarningsAndValidationError()
    {
        FakeTopicOrderDocumentService service = new()
        {
            Form = Form(),
            Content = [],
            Preview = Preview(["Група не має погоджених тем."]),
        };
        DocumentsController controller = CreateController(new() { SessionId = SessionId }, true, service);

        ViewResult result = Assert.IsType<ViewResult>(await controller.TopicOrder(
            new TopicOrderViewModel
            {
                OrderNumber = "26",
                Year = 2026,
                SelectedStudyGroupIds = [GroupId],
            }, CancellationToken.None));
        TopicOrderViewModel model = Assert.IsType<TopicOrderViewModel>(result.Model);

        Assert.Contains("Група не має погоджених тем.", model.Warnings);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage.Contains("Немає даних", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TopicOrderPost_WhenExportThrowsDomainErrorReloadsForm()
    {
        FakeTopicOrderDocumentService service = new()
        {
            Form = Form(),
            ExportException = new DomainException("Немає активних тем."),
        };
        DocumentsController controller = CreateController(new() { SessionId = SessionId }, true, service);

        ViewResult result = Assert.IsType<ViewResult>(await controller.TopicOrder(
            new TopicOrderViewModel { OrderNumber = "26", SelectedStudyGroupIds = [GroupId] },
            CancellationToken.None));
        TopicOrderViewModel model = Assert.IsType<TopicOrderViewModel>(result.Model);

        Assert.Single(model.StudyGroups);
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, error => error.ErrorMessage == "Немає активних тем.");
    }

    private static DocumentsController CreateController(
        FakeSessionService session,
        bool? canAccess,
        FakeTopicOrderDocumentService? service = null)
    {
        DefaultHttpContext httpContext = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())], "test")),
        };
        return new DocumentsController(session, new FakeSecretaryAccessService(canAccess), service ?? new FakeTopicOrderDocumentService(),
            new TopicOrderGenerateRequestValidator())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
    }

    private static TopicOrderFormDto Form() => new(
        SessionId,
        "2026 — Бакалавр",
        [new TopicOrderStudyGroupOptionDto(GroupId, "КН-26-1", 2)],
        2026);

    private static TopicOrderPreviewDto Preview(IReadOnlyList<string> warnings) => new(
        new TopicOrderDocumentDto("26", 2026, "", "", "", new("123", "Інформатика", "Факультет", "денна", "Кафедра"),
            [], [], null, null, warnings),
        false);

    private sealed class FakeSessionService : ISecretarySessionService
    {
        public Guid? SessionId { get; init; }
        public Guid? GetSelectedSessionId(HttpContext httpContext) => SessionId;
        public Task SetSelectedSessionAsync(HttpContext httpContext, Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeSecretaryAccessService(bool? canAccess) : ISecretaryAccessService
    {
        public Task<bool> IsSecretaryAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> CanAccessSessionAsync(Guid userId, Guid defenceSessionId, CancellationToken cancellationToken = default) => Task.FromResult(canAccess ?? false);
        public Task<IReadOnlyList<SecretarySessionOptionDto>> GetAccessibleSessionsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SecretarySessionOptionDto>>([]);
    }

    private sealed class FakeTopicOrderDocumentService : ITopicOrderDocumentService
    {
        public TopicOrderFormDto? Form { get; init; }
        public byte[]? Content { get; init; }
        public TopicOrderPreviewDto? Preview { get; init; }
        public Exception? ExportException { get; init; }
        public TopicOrderGenerateRequestDto? LastExportRequest { get; private set; }
        public Task<TopicOrderFormDto?> GetFormAsync(Guid sessionId, CancellationToken cancellationToken = default) => Task.FromResult(Form);
        public Task<TopicOrderPreviewDto?> BuildPreviewAsync(TopicOrderGenerateRequestDto request, CancellationToken cancellationToken = default) => Task.FromResult(Preview);
        public Task<byte[]?> ExportDocxAsync(TopicOrderGenerateRequestDto request, CancellationToken cancellationToken = default)
        {
            LastExportRequest = request;
            return ExportException is null ? Task.FromResult(Content) : throw ExportException;
        }
    }
}
