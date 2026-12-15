using System.Text;

Console.OutputEncoding = Encoding.UTF8;
var output = Path.GetFullPath(args.FirstOrDefault() ?? "artifacts/tp4/validation");
Directory.CreateDirectory(output);
await LinqValidation.RunAsync(new ValidationDatabases(), output);
if (!args.Contains("--linq-only"))
{
    var databases = new ValidationDatabases();
    await databases.MigrateAsync();
    await HttpValidation.RunAsync(databases, output);
    await IntegrityValidation.RunAsync(databases, output);
    await SchemaValidation.RunAsync(databases, output);
}
