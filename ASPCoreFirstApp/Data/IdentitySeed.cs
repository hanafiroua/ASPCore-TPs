using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Services;
using Microsoft.AspNetCore.Identity;

namespace ASPCoreFirstApp.Data;

public sealed class IdentitySeed(RoleManager<IdentityRole> roles, UserManager<ApplicationUser> users,
    RegistrationService registration, IConfiguration configuration)
{
    public async Task InitializeAsync()
    {
        foreach (var role in new[] { AppRoles.Admin, AppRoles.Customer })
        {
            if (!await roles.RoleExistsAsync(role))
            {
                var result = await roles.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded && !await roles.RoleExistsAsync(role))
                {
                    RequireSuccess(result, $"Création du rôle {role}");
                }
            }
        }

        var email = configuration["SeedAdmin:Email"]?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            return;
        }

        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await users.IsInRoleAsync(existing, AppRoles.Admin))
            {
                throw new InvalidOperationException("SeedAdmin:Email correspond déjà à un compte sans le rôle Admin.");
            }

            return;
        }

        var password = configuration["SeedAdmin:Password"];
        if (string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException("Configure SeedAdmin:Password pour créer le compte administrateur.");
        }

        var admin = new ApplicationUser { UserName = email, Email = email };
        RequireSuccess(await registration.RegisterAsync(admin, password, AppRoles.Admin), "Création de l’administrateur");
    }

    private static void RequireSuccess(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{operation} : {string.Join(", ", result.Errors.Select(error => error.Code))}");
        }
    }
}
