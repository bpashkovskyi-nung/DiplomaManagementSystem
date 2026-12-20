using DiplomaManagementSystem.Application.Departments;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Import;
using DiplomaManagementSystem.Application.Import.Contracts;
using DiplomaManagementSystem.Application.Import.Models;
using DiplomaManagementSystem.Application.Import.Validation;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Security;
using DiplomaManagementSystem.Application.Tests.Identity;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Services;

namespace DiplomaManagementSystem.Application.Tests.Import;

public sealed class ImportServiceBoundaryTests
{
    [Fact]
    public async Task ImportStudentsAsync_MixedRows_CreatesDiplomasAndReportsSkippedRows()
    {
        using ProvisioningTestScope scope = new();
        await scope.Seeder("admin@example.invalid").StartAsync(CancellationToken.None);
        Guid session = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        scope.Db.DefenceSessions.Add(new DefenceSession { Id = session, DepartmentId = department, Status = DefenceSessionStatus.Active });
        scope.Db.Specialties.Add(new Specialty { Id = Guid.NewGuid(), DepartmentId = department, IsActive = true });
        await scope.Db.SaveChangesAsync();
        IImportFileParser parser = WorkflowBoundaryTests.Stub.Make<IImportFileParser>((method, _) => method.Name switch
        {
            nameof(IImportFileParser.CanParse) => true,
            nameof(IImportFileParser.ParseStudentsAsync) => Task.FromResult(new ImportParseResult<StudentImportRow>
            {
                Rows =
                [
                    new("Student One", "one@example.invalid", "Group"),
                    new("Student Two", "two@example.invalid", "Group"),
                    new("Duplicate", "one@example.invalid", "Group"),
                    new("", "invalid@example.invalid", "Group")
                ],
                ParseErrors = ["malformed row"]
            }),
            _ => throw new InvalidOperationException(method.Name)
        });
        StudentImportService service = new(scope.Db, parser, new StudentImportRowValidator(), scope.Provisioning,
            new DiplomaCreationService(), new ImportRowProcessor(new EmailDomainValidator(
                Microsoft.Extensions.Options.Options.Create(new SecurityOptions())), Microsoft.Extensions.Logging.Abstractions.NullLogger<ImportRowProcessor>.Instance));

        ImportResult result = await service.ImportAsync(session, Stream.Null, "students.csv");

        Assert.Equal(5, result.TotalRows);
        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(3, result.SkippedCount);
        Assert.Equal(3, result.Errors.Count);
        Assert.Single(scope.Db.StudyGroups);
        Assert.Equal(2, scope.Db.Diplomas.Count());
        Assert.All(scope.Db.Diplomas, diploma => Assert.Equal(session, diploma.DefenceSessionId));
        Assert.Equal(2, scope.Db.Users.Count(user => user.UserKind == UserKind.Student));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportStudentsAsync_MissingOrArchivedSession_DoesNotParse(bool archived)
    {
        using ProvisioningTestScope scope = new();
        Guid session = Guid.NewGuid();
        if (archived)
        {
            scope.Db.DefenceSessions.Add(new DefenceSession { Id = session, Status = DefenceSessionStatus.Archived });
            await scope.Db.SaveChangesAsync();
        }

        IImportFileParser parser = WorkflowBoundaryTests.Stub.Make<IImportFileParser>((method, _) =>
            throw new InvalidOperationException(method.Name));
        StudentImportService service = new(scope.Db, parser, null!, null!, null!, null!);

        ImportResult result = await service.ImportAsync(session, Stream.Null, "students.csv");

        Assert.Equal(0, result.TotalRows);
        Assert.Single(result.Errors);
        Assert.Empty(scope.Db.Diplomas);
    }

    [Fact]
    public async Task ImportEmployeesAsync_MixedRows_AssignsDepartmentAndRank()
    {
        using ProvisioningTestScope scope = new();
        await scope.Seeder("admin@example.invalid").StartAsync(CancellationToken.None);
        Guid department = Guid.NewGuid();
        IDepartmentContext context = WorkflowBoundaryTests.Stub.Make<IDepartmentContext>((method, _) =>
            method.Name == "get_CurrentDepartmentId" ? department : throw new InvalidOperationException(method.Name));
        CurrentDepartmentResolver resolver = new(context, null!, scope.Db);
        IImportFileParser parser = WorkflowBoundaryTests.Stub.Make<IImportFileParser>((method, _) => method.Name switch
        {
            nameof(IImportFileParser.CanParse) => true,
            nameof(IImportFileParser.ParseEmployeesAsync) => Task.FromResult(new ImportParseResult<EmployeeImportRow>
            {
                Rows =
                [
                    new(" Employee One ", "one@example.invalid", "доцент", " E. One "),
                    new("Employee Two", "two@example.invalid"),
                    new("Bad", "bad@example.invalid", "unknown")
                ]
            }),
            _ => throw new InvalidOperationException(method.Name)
        });
        EmployeeImportService service = new(scope.Db, parser, new EmployeeImportRowValidator(), scope.Provisioning,
            new ImportRowProcessor(new EmailDomainValidator(Microsoft.Extensions.Options.Options.Create(new SecurityOptions())), Microsoft.Extensions.Logging.Abstractions.NullLogger<ImportRowProcessor>.Instance), resolver);

        ImportResult result = await service.ImportAsync(Stream.Null, "employees.csv");

        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal(2, scope.Db.DepartmentEmployees.Count());
        DepartmentEmployee employee = Assert.Single(scope.Db.DepartmentEmployees.Where(e => e.AcademicRank != null));
        Assert.Equal(department, employee.DepartmentId);
        Assert.Equal(EmployeeAcademicRank.AssociateProfessor, employee.AcademicRank);
        Assert.Equal("E. One", employee.ShortDisplayName);
        Assert.Equal("Employee One", employee.FullName);
        Assert.True(employee.IsActive);
    }

    [Fact]
    public async Task ImportEmployeesAsync_UnsupportedFile_DoesNotResolveDepartment()
    {
        IImportFileParser parser = WorkflowBoundaryTests.Stub.Make<IImportFileParser>((method, _) =>
            method.Name == nameof(IImportFileParser.CanParse) ? false : throw new InvalidOperationException(method.Name));
        EmployeeImportService service = new(null!, parser, null!, null!, null!, null!);

        ImportResult result = await service.ImportAsync(Stream.Null, "bad.exe");

        Assert.Equal(0, result.TotalRows);
        Assert.Single(result.Errors);
    }
}
