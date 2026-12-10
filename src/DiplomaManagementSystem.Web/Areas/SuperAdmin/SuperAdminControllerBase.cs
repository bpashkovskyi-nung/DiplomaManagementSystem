using DiplomaManagementSystem.Application.Constants;
using DiplomaManagementSystem.Web.Areas.SuperAdmin.Filters;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DiplomaManagementSystem.Web.Areas.SuperAdmin;

[Area("SuperAdmin")]
[Authorize(Roles = RoleNames.SuperAdmin)]
[ServiceFilter(typeof(MultiTenantRequiredFilter))]
public abstract class SuperAdminControllerBase : Controller;
