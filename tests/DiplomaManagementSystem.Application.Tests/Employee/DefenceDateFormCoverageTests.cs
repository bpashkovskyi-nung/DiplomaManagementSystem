using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Tests.Workflow;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DefenceDateFormCoverageTests
{
    [Theory]
    [InlineData(DefenceSessionStatus.Active, DiplomaLifecycleStatus.Admitted, true)]
    [InlineData(DefenceSessionStatus.Archived, DiplomaLifecycleStatus.Admitted, false)]
    [InlineData(DefenceSessionStatus.Active, DiplomaLifecycleStatus.WorkInProgressByStudent, false)]
    public async Task GetFormForStudentAsync_ValidOptions_OrdersDatesAndReflectsEligibility(
        DefenceSessionStatus status, DiplomaLifecycleStatus admission, bool canRequest)
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid student = Guid.NewGuid();
        DefenceSession session = new() { Id = Guid.NewGuid(), Status = status };
        db.Diplomas.Add(new Diploma
        {
            Id = Guid.NewGuid(),
            StudentId = student,
            DefenceSession = session,
            LifecycleStatus = admission,
        });
        DateOnly early = new(2027, 5, 1);
        DateOnly late = new(2027, 5, 9);
        db.DefenceDateOptions.AddRange(
            new DefenceDateOption { Id = Guid.NewGuid(), DefenceSession = session, Date = late },
            new DefenceDateOption { Id = Guid.NewGuid(), DefenceSession = session, Date = early });
        await db.SaveChangesAsync();
        IUserDisplayQueries users = WorkflowBoundaryTests.Stub.Make<IUserDisplayQueries>((method, _) =>
            method.Name == nameof(IUserDisplayQueries.LoadUsersAsync)
                ? Task.FromResult(new Dictionary<Guid, ApplicationUser>
                {
                    [student] = new() { Id = student, FullName = "Student Name" },
                })
                : throw new InvalidOperationException(method.Name));
        var form = await new DefenceDateRequestService(db, null!, null!, users, null!, null!, null!)
            .GetFormForStudentAsync(student);
        Assert.NotNull(form);
        Assert.Equal(canRequest, form.CanRequest);
        Assert.Equal("Student Name", form.StudentFullName);
        Assert.Equal(new[] { early, late }, form.AvailableDates.Select(date => date.Date));
    }
}
