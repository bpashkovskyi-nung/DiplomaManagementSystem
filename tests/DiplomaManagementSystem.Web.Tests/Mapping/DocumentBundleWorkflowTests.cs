using DiplomaManagementSystem.Application.Documents.Dtos;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Web.Areas.Student.Models;
using DiplomaManagementSystem.Web.Mapping;

namespace DiplomaManagementSystem.Web.Tests.Mapping;

public sealed class DocumentBundleWorkflowTests
{
    [Fact]
    public void Map_Bundle_PreservesVersionsAndSeparatesReviewDocuments()
    {
        DiplomaDocumentDto work = new(Guid.NewGuid(), DiplomaDocumentKind.StudentWork, 2, "work.pdf", "/work", 123,
            DateTimeOffset.UnixEpoch, null);
        DiplomaDocumentDto review = new(Guid.NewGuid(), DiplomaDocumentKind.ExternalReview, 1, "review.pdf", "/review", 456,
            DateTimeOffset.UnixEpoch, Guid.NewGuid());
        DiplomaDocumentsViewModel model = DiplomaDocumentMapper.Map(new([work], null, review, null));

        Assert.Equal(work.Id, Assert.Single(model.StudentWorkVersions).Id);
        Assert.Equal(2, model.StudentWorkVersions[0].VersionNumber);
        Assert.Null(model.LatestSupervisorFeedback);
        Assert.Null(model.LatestAntiPlagiarismReport);
        Assert.Equal(review.Id, model.LatestExternalReview!.Id);
        Assert.Equal("/review", model.LatestExternalReview.ViewUrl);
        Assert.Equal(456, model.LatestExternalReview.SizeBytes);
    }

    [Fact]
    public void Map_NullBundle_ReturnsEmptyDocuments()
    {
        DiplomaDocumentsViewModel model = DiplomaDocumentMapper.Map(null);
        Assert.Empty(model.StudentWorkVersions);
        Assert.Null(model.LatestExternalReview);
    }
}
