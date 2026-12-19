using System.Security.Claims;

using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Application.Departments.Contracts;
using DiplomaManagementSystem.Application.Options;
using DiplomaManagementSystem.Domain.Entities;
using DiplomaManagementSystem.Infrastructure.Persistence;
using DiplomaManagementSystem.Web.Departments;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DiplomaManagementSystem.Web.Tests.Departments;

public sealed class ImpersonationDepartmentSelectionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Invoke_SelectedDepartment_OnlyRendersExistingDepartment(bool exists)
    {
        Guid faculty = Guid.NewGuid();
        Guid department = Guid.NewGuid();
        await using ApplicationDbContext db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Faculties.Add(new Faculty { Id = faculty, Name = "Факультет" });
        db.Departments.Add(new Department { Id = department, FacultyId = faculty, Name = "Кафедра" });
        await db.SaveChangesAsync();
        ImpersonationDepartmentViewComponent component = new(
            new Selection(exists ? department : Guid.NewGuid()), db,
            Options.Create(new FeatureFlagsOptions { MultiTenant = true }))
        {
            ViewComponentContext = new ViewComponentContext
            {
                ViewContext = new ViewContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, RoleNames.SuperAdmin)], "test")),
                    },
                },
            },
        };

        var result = await component.InvokeAsync();
        if (exists)
        {
            Assert.Equal("Факультет — Кафедра", Assert.IsType<ViewViewComponentResult>(result).ViewData!.Model);
        }
        else
        {
            Assert.Equal(string.Empty, Assert.IsType<ContentViewComponentResult>(result).Content);
        }
    }

    private sealed class Selection(Guid id) : IDepartmentContext
    {
        public Guid? CurrentDepartmentId => id;
        public bool IsSuperAdminImpersonating => true;
    }
}
