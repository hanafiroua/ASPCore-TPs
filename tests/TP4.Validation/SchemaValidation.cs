using System.Data.Common;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;

internal static class SchemaValidation
{
    public static async Task RunAsync(ValidationDatabases databases, string output)
    {
        await using var identity = databases.Identity();
        await using var catalog = databases.Catalog();
        await using var rental = databases.Rental();
        var connection = identity.Database.GetDbConnection();
        await connection.OpenAsync();
        const string findTables = "SELECT name FROM sys.tables WHERE name LIKE 'AspNet%' ORDER BY name;";
        const string findColumns = """
            SELECT c.name, TYPE_NAME(c.user_type_id) AS data_type, c.max_length, c.is_nullable
            FROM sys.columns AS c
            WHERE c.object_id = OBJECT_ID(N'dbo.AspNetUsers') AND c.name IN ('City', 'CustomerId')
            ORDER BY c.name;
            """;
        var tables = await QueryAsync(connection, findTables);
        var columns = await QueryAsync(connection, findColumns);
        ValidationTrace.Require(tables.Count >= 7 && tables.Any(row => row[0] == "AspNetUsers") &&
            columns.Any(row => row.SequenceEqual(["City", "nvarchar", "200", "False"])) &&
            columns.Any(row => row.SequenceEqual(["CustomerId", "int", "4", "True"])),
            $"SQL Server : {tables.Count} tables AspNet*, City nvarchar(100) obligatoire, CustomerId int nullable.");

        var catalogMigrations = await catalog.Database.GetAppliedMigrationsAsync();
        var rentalMigrations = await rental.Database.GetAppliedMigrationsAsync();
        var identityMigrations = await identity.Database.GetAppliedMigrationsAsync();
        var trace = new StringBuilder($"Base SQL Server : {connection.Database}\n\n{findTables}\n");
        trace.AppendJoin('\n', tables.Select(row => row[0]));
        trace.Append($"\n\n{findColumns}\nNom | type | longueur en octets | nullable\n");
        trace.AppendJoin('\n', columns.Select(row => string.Join(" | ", row)));
        trace.Append("\n\nMigrations Catalogue\n").AppendJoin('\n', catalogMigrations);
        trace.Append("\n\nMigrations Locations\n").AppendJoin('\n', rentalMigrations);
        trace.Append("\n\nMigrations Identity\n").AppendJoin('\n', identityMigrations);
        File.WriteAllText(Path.Combine(output, "14-schema-identity.txt"), trace.AppendLine().ToString());

        var database = WebUtility.HtmlEncode(connection.Database);
        File.WriteAllText(Path.Combine(output, "schema.html"), $$"""
            <!doctype html><html lang="fr"><meta charset="utf-8"><title>Schéma Identity</title>
            <style>
            body { font: 17px 'Segoe UI',sans-serif; color: #192733; background: white; margin: 0; }
            section { padding: 24px; width: 760px; }
            h1 { font-size: 23px; margin: 0 0 8px; }
            p { margin: 0 0 18px; } pre { font-size: 14px; background: #f2f5f7; padding: 12px; }
            table { border-collapse: collapse; width: 100%; } td, th { padding: 6px 10px; text-align: left; border: 1px solid #becbd2; }
            th { background: #eef2f4; }
            </style>
            <section id="tables"><h1>Tables Identity sur SQL Server LocalDB</h1><p>{{database}}</p>
            <pre>{{WebUtility.HtmlEncode(findTables)}}</pre>
            <table><thead><tr><th>Nom de la table</th></tr></thead><tbody>{{Rows(tables)}}</tbody></table></section>
            <section id="columns"><h1>Colonnes personnalisées de dbo.AspNetUsers</h1><p>{{database}}</p>
            <pre>{{WebUtility.HtmlEncode(findColumns)}}</pre>
            <table><thead><tr><th>Nom</th><th>Type</th><th>Taille (octets)</th><th>Nullable</th></tr></thead>
            <tbody>{{Rows(columns)}}</tbody></table></section></html>
            """);
    }

    private static async Task<List<string[]>> QueryAsync(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string[]>();
        while (await reader.ReadAsync())
        {
            rows.Add(Enumerable.Range(0, reader.FieldCount).Select(index => reader[index].ToString() ?? "").ToArray());
        }

        return rows;
    }

    private static string Rows(List<string[]> rows) => string.Concat(rows.Select(row =>
        "<tr>" + string.Concat(row.Select(cell => $"<td>{WebUtility.HtmlEncode(cell)}</td>")) + "</tr>"));
}
