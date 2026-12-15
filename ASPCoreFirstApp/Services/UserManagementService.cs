using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Services;

public sealed class UserManagementService(UserManager<ApplicationUser> users)
{
    public Task<List<UserListItemVm>> GetUsersAsync() => users.Users.AsNoTracking()
        .OrderBy(user => user.Email)
        .Select(user => new UserListItemVm(user.Email, user.City))
        .ToListAsync();
}
