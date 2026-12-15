using System.Text;

Console.OutputEncoding = Encoding.UTF8;
var output = Path.GetFullPath(args.FirstOrDefault() ?? "artifacts/tp4/validation");
Directory.CreateDirectory(output);
var databases = new ValidationDatabases();
await LinqValidation.RunAsync(databases, output);
