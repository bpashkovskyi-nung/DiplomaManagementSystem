using DiplomaManagementSystem.Application.Admin.Employees;
using DiplomaManagementSystem.Application.Admin.Employees.Dtos;
using DiplomaManagementSystem.Application.Identity;
using DiplomaManagementSystem.Application.Identity.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Application.Persistence.Contracts;
using DiplomaManagementSystem.Application.Security;
using DiplomaManagementSystem.Application.Tests.Departments;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Domain.Enums;
using DiplomaManagementSystem.Domain.Exceptions;
using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaManagementSystem.Application.Tests.Admin;

public sealed class EmployeeDepartmentBoundaryTests
{
    [Fact]
    public async Task UpdateAsync_EmployeeInAnotherDepartment_DoesNotChangeIdentity()
    {
        using ServiceProvider provider = CreateProvider();
        ApplicationDbContext db = provider.GetRequiredService<ApplicationDbContext>();
        Guid currentDepartment = await AdminDepartmentTestSupport.SeedDefaultDepartmentAsync(db);
        provider.GetRequiredService<TestDepartmentContext>().CurrentDepartmentId = currentDepartment;
        Guid otherDepartment = await AdminDepartmentTestSupport.SeedDefaultDepartmentAsync(db);
        Guid id = await SeedEmployeeAsync(db, otherDepartment);
        EmployeeAdminService service = provider.GetRequiredService<EmployeeAdminService>();

        Assert.Null(await service.GetForEditAsync(id));
        await Assert.ThrowsAsync<DomainException>(() =>
            service.UpdateAsync(id, new EmployeeFormDto(id, "Changed", "changed@example.invalid")));
        Assert.Equal("Teacher", (await db.Users.AsNoTracking().SingleAsync(user => user.Id == id)).FullName);
    }

    [Fact]
    public async Task DeleteAsync_EmployeeIsReviewer_PreservesMembershipAndIdentity()
    {
        using ServiceProvider provider = CreateProvider();
        ApplicationDbContext db = provider.GetRequiredService<ApplicationDbContext>();
        Guid department = await AdminDepartmentTestSupport.SeedDefaultDepartmentAsync(db);
        provider.GetRequiredService<TestDepartmentContext>().CurrentDepartmentId = department;
        Guid id = await SeedEmployeeAsync(db, department);
        db.Diplomas.Add(new Diploma
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            ReviewerId = id,
            DefenceSessionId = Guid.NewGuid(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
        EmployeeAdminService service = provider.GetRequiredService<EmployeeAdminService>();

        EmployeeDetailsDto? details = await service.GetDetailsAsync(id);
        Assert.NotNull(details);
        Assert.True(details.HasAssignments);
        await Assert.ThrowsAsync<DomainException>(() => service.DeleteAsync(id));
        Assert.True(await db.DepartmentEmployees.AnyAsync(employee => employee.UserId == id));
        Assert.True(await db.Users.AnyAsync(user => user.Id == id));
    }

    private static ServiceProvider CreateProvider()
    {
        ServiceCollection services = new();
        string database = Guid.NewGuid().ToString();
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(database));
        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());
        services.AddLogging();
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        AdminDepartmentTestSupport.RegisterDepartmentServices(services);
        services.AddSingleton(new EmailDomainValidator(Microsoft.Extensions.Options.Options.Create(new SecurityOptions())));
        services.AddScoped<IUserProvisioningService, UserProvisioningService>();
        services.AddScoped<EmployeeAdminService>();
        return services.BuildServiceProvider();
    }

    private static async Task<Guid> SeedEmployeeAsync(ApplicationDbContext db, Guid department)
    {
        Guid id = Guid.NewGuid();
        db.Users.Add(new ApplicationUser { Id = id, FullName = "Teacher", Email = "teacher@example.invalid", UserKind = UserKind.Employee });
        db.DepartmentEmployees.Add(new DepartmentEmployee
        {
            Id = Guid.NewGuid(),
            DepartmentId = department,
            UserId = id,
            FullName = "Teacher",
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }
}
