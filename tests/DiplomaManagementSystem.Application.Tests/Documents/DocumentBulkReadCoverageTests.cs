using DiplomaManagementSystem.Application.Documents;

namespace DiplomaManagementSystem.Application.Tests.Documents;

public sealed class DocumentBulkReadCoverageTests
{
    [Fact]
    public async Task GetLatestStudentWorkByDiplomaIdsAsync_EmptyInput_DoesNotQueryStorage()
    {
        DiplomaDocumentService service = new(null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<DiplomaDocumentService>.Instance);
        Assert.Empty(await service.GetLatestStudentWorkByDiplomaIdsAsync([]));
    }
}
