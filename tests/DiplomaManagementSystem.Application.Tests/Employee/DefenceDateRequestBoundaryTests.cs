using DiplomaManagementSystem.Application.Common;
using DiplomaManagementSystem.Application.Employee;
using DiplomaManagementSystem.Application.Employee.Dtos;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace DiplomaManagementSystem.Application.Tests.Employee;

public sealed class DefenceDateRequestBoundaryTests
{
    [Fact]
    public async Task RequestAsStudentAsync_OtherStudent_RejectsWithoutSaving()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid diplomaId = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            StudentId = Guid.NewGuid(),
            DefenceSession = new DefenceSession { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active },
        });
        await db.SaveChangesAsync();
        DefenceDateRequestService service = new(db, new ArchiveGuard(), null!, null!, null!, null!, null!);
        await Assert.ThrowsAsync<DomainException>(() =>
            service.RequestAsStudentAsync(Guid.NewGuid(), new RequestDefenceDateDto(diplomaId, Guid.NewGuid())));
        Assert.Empty(db.DefenceDatePreferences);
    }

    [Fact]
    public async Task RequestAsStudentAsync_DateFromOtherSession_RejectsWithoutSaving()
    {
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Guid studentId = Guid.NewGuid();
        Guid diplomaId = Guid.NewGuid();
        db.Diplomas.Add(new Diploma
        {
            Id = diplomaId,
            StudentId = studentId,
            DefenceSession = new DefenceSession { Id = Guid.NewGuid(), Status = DefenceSessionStatus.Active },
        });
        await db.SaveChangesAsync();
        DefenceDateRequestService service = new(db, new ArchiveGuard(), null!, null!, null!, null!, null!);
        DomainException error = await Assert.ThrowsAsync<DomainException>(() =>
            service.RequestAsStudentAsync(studentId, new RequestDefenceDateDto(diplomaId, Guid.NewGuid())));
        Assert.Contains("not available", error.Message);
        Assert.Empty(db.DefenceDatePreferences);
    }
}
