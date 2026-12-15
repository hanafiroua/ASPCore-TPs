using System.Collections.Concurrent;
using System.Diagnostics;

internal sealed class ValidationApp : IAsyncDisposable
{
    private readonly Process _process;

    private ValidationApp(Process process, Uri baseAddress)
    {
        _process = process;
        BaseAddress = baseAddress;
    }

    public Uri BaseAddress { get; }

    public static async Task<ValidationApp> StartAsync(ValidationDatabases databases, string adminEmail,
        string adminPassword, string? assembly = null)
    {
        var project = Path.GetFullPath("ASPCoreFirstApp");
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("TP4_DOTNET_EXE") ?? "dotnet")
        {
            WorkingDirectory = project,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(assembly ?? Path.Combine(project, "bin", "Debug", "net10.0", "ASPCoreFirstApp.dll"));
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add("http://127.0.0.1:0");
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment.Remove("ASPNETCORE_HTTPS_PORT");
        start.Environment["ConnectionStrings__DefaultConnection"] = databases.Connection("Catalog");
        start.Environment["ConnectionStrings__DefaultConnection2"] = databases.Connection("Rental");
        start.Environment["ConnectionStrings__IdentityConnection"] = databases.Connection("Identity");
        start.Environment["MongoDb__ConnectionString"] = Environment.GetEnvironmentVariable("TP4_MONGO_URI")
            ?? "mongodb://127.0.0.1:27017/?serverSelectionTimeoutMS=3000";
        start.Environment["MongoDb__Database"] = $"CinemaTP4_{Guid.NewGuid():N}";
        start.Environment["SeedAdmin__Email"] = adminEmail;
        start.Environment["SeedAdmin__Password"] = adminPassword;
        start.Environment["Logging__LogLevel__Microsoft.EntityFrameworkCore"] = "Warning";
        start.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";

        var ready = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        var messages = new ConcurrentQueue<string>();
        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, message) => ReadLine(message.Data);
        process.ErrorDataReceived += (_, message) => ReadLine(message.Data);
        process.Exited += (_, _) => ready.TrySetException(new InvalidOperationException("L’application locale s’est arrêtée."));
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            return new ValidationApp(process, await ready.Task.WaitAsync(TimeSpan.FromSeconds(40)));
        }
        catch (Exception exception)
        {
            await StopAsync(process);
            throw new InvalidOperationException(string.Join(Environment.NewLine, messages), exception);
        }

        void ReadLine(string? line)
        {
            if (line is null)
            {
                return;
            }

            messages.Enqueue(line);
            const string listening = "Now listening on: ";
            var index = line.IndexOf(listening, StringComparison.Ordinal);
            if (index >= 0 && Uri.TryCreate(line[(index + listening.Length)..], UriKind.Absolute, out var uri))
            {
                ready.TrySetResult(uri);
            }
        }
    }

    public ValueTask DisposeAsync() => new(StopAsync(_process));

    private static async Task StopAsync(Process process)
    {
        using (process)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
        }
    }
}
