using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPCoreFirstApp.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class UserManagementController(UserManagementService users) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index() => View(await users.GetUsersAsync());
}
