using ASPCoreFirstApp.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ASPCoreFirstApp.Repositories;

public sealed class IdentityRegistrationRepository(AppIdentityDbContext context)
{
    public Task<IDbContextTransaction> BeginAsync() => context.Database.BeginTransactionAsync();

    public Task<bool> HasUserAsync(string userId) => context.Users.AsNoTracking()
        .AnyAsync(user => user.Id == userId);
}
