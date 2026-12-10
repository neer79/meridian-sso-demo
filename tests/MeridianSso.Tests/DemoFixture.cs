using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Xunit;

namespace MeridianSso.Tests;

public sealed class DemoFixture : IAsyncLifetime
{
    private readonly List<Process> processes = [];
    private readonly ConcurrentQueue<string> logs = [];
    private readonly string data = Path.Combine(Path.GetTempPath(), "meridian-tests-" + Guid.NewGuid().ToString("N"));
    public static HttpClient Browser(CookieContainer? cookies = null, bool redirects = true) => new(new HttpClientHandler
    { CookieContainer = cookies ?? new CookieContainer(), AllowAutoRedirect = redirects }) { Timeout = TimeSpan.FromSeconds(20) };

    public async Task InitializeAsync()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "MeridianSso.sln"))) root = root.Parent;
        if (root is null) throw new InvalidOperationException("Run tests from the solution checkout.");
        using var probe = Browser();
        foreach (var (name, port) in new[] { ("IdentityHost", 5100), ("Atlas.Projects", 5101), ("Beacon.Benefits", 5102) })
        {
            try
            {
                using var existing = await probe.GetAsync($"http://localhost:{port}/health");
                throw new InvalidOperationException($"Port {port} is already in use. Stop the demo before running tests.");
            }
            catch (HttpRequestException) { }
            var project = Path.Combine(root.FullName, "src", name);
            var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
            var start = new ProcessStartInfo("dotnet")
            { WorkingDirectory = project, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(Path.Combine(project, "bin", configuration, "net10.0", name + ".dll"));
            start.ArgumentList.Add("--DataDirectory");
            start.ArgumentList.Add(Path.Combine(data, name));
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            var process = Process.Start(start)!;
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) logs.Enqueue(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) logs.Enqueue(e.Data); };
            process.BeginOutputReadLine(); process.BeginErrorReadLine();
            processes.Add(process);
            var ready = false;
            for (var attempt = 0; attempt < 100; attempt++)
            {
                if (process.HasExited) break;
                try { using var response = await probe.GetAsync($"http://localhost:{port}/health"); ready = response.IsSuccessStatusCode; } catch (HttpRequestException) { }
                if (ready) break;
                await Task.Delay(200);
            }
            if (!ready) throw new InvalidOperationException($"{name} failed to start.\n{string.Join('\n', logs)}");
        }
    }

    public Task DisposeAsync()
    {
        foreach (var process in processes)
        {
            if (!process.HasExited) { process.Kill(entireProcessTree: true); process.WaitForExit(5000); }
            process.Dispose();
        }
        // This directory is created exclusively by the fixture, with a random identifier.
        if (Directory.Exists(data)) Directory.Delete(data, recursive: true);
        return Task.CompletedTask;
    }
}
