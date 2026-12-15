using System.Data.Common;
using ASPCoreFirstApp.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

internal sealed class ValidationDatabases
{
    private readonly string _prefix = $"ASPCoreTP4_{Guid.NewGuid():N}";

    public string Connection(string suffix) => new SqlConnectionStringBuilder
    {
        DataSource = Environment.GetEnvironmentVariable("TP4_SQL_SERVER") ?? @"(localdb)\MSSQLLocalDB",
        InitialCatalog = $"{_prefix}_{suffix}",
        IntegratedSecurity = true,
        TrustServerCertificate = true
    }.ConnectionString;

    public ApplicationDbContext Catalog(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(Connection("Catalog"))
            .AddInterceptors(interceptors).Options);

    public RentalDbContext Rental(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<RentalDbContext>().UseSqlServer(Connection("Rental"))
            .AddInterceptors(interceptors).Options);
}

internal sealed class SqlReaderCounter : DbCommandInterceptor
{
    public int Count { get; private set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Count++;
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
