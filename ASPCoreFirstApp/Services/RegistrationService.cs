using ASPCoreFirstApp.Models;
using ASPCoreFirstApp.Repositories;
using Microsoft.AspNetCore.Identity;

namespace ASPCoreFirstApp.Services;

public sealed class RegistrationService(UserManager<ApplicationUser> users, CustomerService customers,
    IdentityRegistrationRepository registrations, IConfiguration configuration, ILogger<RegistrationService> logger)
{
    public async Task<IdentityResult> RegisterAsync(ApplicationUser user, string password, string role = AppRoles.Customer)
    {
        var reservedEmail = configuration["SeedAdmin:Email"]?.Trim();
        if (role == AppRoles.Customer && reservedEmail is not null &&
            users.NormalizeEmail(user.Email) == users.NormalizeEmail(reservedEmail))
        {
            return IdentityResult.Failed(new IdentityError { Description = "Cette adresse n’est pas disponible." });
        }

        var customerWriteStarted = false;
        IdentityResult failure;
        try
        {
            await using var transaction = await registrations.BeginAsync();
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                return created;
            }

            customerWriteStarted = true;
            user.CustomerId = await customers.CreateForAccountAsync(user.Id, user.Email!);
            var assigned = await users.AddToRoleAsync(user, role);
            if (assigned.Succeeded)
            {
                await transaction.CommitAsync();
                return IdentityResult.Success;
            }

            failure = assigned;
        }
        catch (Exception exception) when (DatabaseFailure.IsDatabaseFailure(exception) || exception is InvalidOperationException)
        {
            logger.LogWarning(exception, "L’inscription du compte {UserId} a échoué.", user.Id);
            failure = IdentityResult.Failed(new IdentityError
            {
                Description = "L’inscription a échoué. Réessaie dans quelques instants."
            });
        }

        if (customerWriteStarted)
        {
            try
            {
                // La transaction Identity est terminée. Vérifier un éventuel commit avant la compensation.
                if (await registrations.HasUserAsync(user.Id))
                {
                    return IdentityResult.Success;
                }

                await customers.RemoveForAccountAsync(user.Id);
            }
            catch (Exception exception) when (DatabaseFailure.IsDatabaseFailure(exception))
            {
                logger.LogError(exception, "Compensation de l’inscription à vérifier pour le compte {UserId}.", user.Id);
            }
        }

        return failure;
    }
}
