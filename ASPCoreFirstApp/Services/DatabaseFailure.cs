using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace ASPCoreFirstApp.Services;

internal static class DatabaseFailure
{
    public static bool IsDatabaseFailure(Exception exception) =>
        exception is DbException or DbUpdateException or TimeoutException
            or InvalidOperationException { InnerException: DbException or TimeoutException };
}
