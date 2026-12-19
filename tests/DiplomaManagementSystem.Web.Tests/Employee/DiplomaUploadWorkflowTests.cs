using System.Reflection;
using System.Security.Claims;

using DiplomaManagementSystem.Application.Documents.Contracts;
using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Application.Storage;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Web.Areas.Employee.Controllers;
using DiplomaManagementSystem.Web.Tests.Support;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace DiplomaManagementSystem.Web.Tests.Employee;

public sealed class DiplomaUploadWorkflowTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task UploadReviewDocument_FileAndServiceOutcome_RedirectsToDetails(int scenario)
    {
        Guid actor = Guid.NewGuid();
        Guid diploma = Guid.NewGuid();
        IDiplomaDocumentService service = DispatchProxy.Create<IDiplomaDocumentService, UploadProxy>();
        UploadProxy proxy = (UploadProxy)(object)service;
        proxy.Actor = actor;
        proxy.Diploma = diploma;
        proxy.Fail = scenario == 3;
        using MemoryStream stream = new(scenario == 1 ? [] : [1, 2, 3]);
        IFormFile? file = scenario == 0 ? null : new FormFile(stream, 0, stream.Length, "document", "review.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf",
        };
        DefaultHttpContext context = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
        };
        DiplomasController controller = new(service, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context },
            TempData = new TempDataDictionary(context, new InMemoryTempDataProvider()),
        };

        RedirectToActionResult result = Assert.IsType<RedirectToActionResult>(
            await controller.UploadReviewDocument(diploma, AdmissionStep.ExternalReview, file, CancellationToken.None));

        Assert.Equal(nameof(DiplomasController.Details), result.ActionName);
        Assert.Equal(diploma, result.RouteValues!["id"]);
        Assert.Equal(scenario >= 2, proxy.Called);
        string message = Assert.IsType<string>(controller.TempData[scenario == 2 ? "Success" : "Error"]);
        Assert.Equal(scenario switch
        {
            0 => "Оберіть файл документа.",
            1 => "Файл не обрано.",
            2 => "Документ завантажено.",
            _ => "denied",
        }, message);
    }

    public class UploadProxy : DispatchProxy
    {
        public Guid Actor { get; set; }
        public Guid Diploma { get; set; }
        public bool Fail { get; set; }
        public bool Called { get; private set; }

        protected override object Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IDiplomaDocumentService.UploadReviewDocumentAsync), method!.Name);
            Assert.Equal(Actor, args![0]);
            Assert.Equal(Diploma, args[1]);
            Assert.Equal(AdmissionStep.ExternalReview, args[2]);
            UploadFileContent file = Assert.IsType<UploadFileContent>(args[3]);
            Assert.Equal("review.pdf", file.FileName);
            Assert.Equal("application/pdf", file.ContentType);
            Assert.Equal(3, file.Length);
            Assert.Equal(1, file.Content.ReadByte());
            Called = true;
            return Fail
                ? Task.FromException<DiplomaDocumentDto>(new DomainException("denied"))
                : Task.FromResult<DiplomaDocumentDto>(null!);
        }
    }
}
