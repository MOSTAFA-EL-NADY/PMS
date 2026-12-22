using System.Diagnostics;
using System.Text;

namespace PMS.Infrastructure.Desktop;

/// <summary>The result of a PostgreSQL tool run: its exit code and what it printed.</summary>
public sealed record ProcessResult(int ExitCode, string Output)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>
/// Runs PostgreSQL's command-line tools (initdb, pg_ctl, pg_dump, pg_restore). Arguments go as a
/// list, never one string, so nothing is split or interpreted by a shell. Passwords go in the
/// environment (<c>PGPASSWORD</c>) or a password file, never on the command line, and the output
/// is returned to the caller, which logs only the exit code.
/// </summary>
public static class ProcessRunner
{
    /// <param name="leavesChildRunning">
    /// True for a tool that starts a server and exits (<c>pg_ctl start</c>). On Windows the server
    /// inherits the tool's output pipes, so they never reach their end while the server runs: wait
    /// for the tool itself to exit, not for its output to end, and on a timeout stop the tool only,
    /// never the server it started.
    /// </param>
    public static async Task<ProcessResult> RunAsync(string executable, IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment, TimeSpan timeout, CancellationToken ct,
        bool leavesChildRunning = false)
    {
        var info = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        if (environment is not null)
            foreach (var (key, value) in environment) info.Environment[key] = value;

        using var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Exited += (_, _) => exited.TrySetResult();
        var output = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };

        try
        {
            if (!process.Start())
                return new ProcessResult(-1, $"Could not start {Path.GetFileName(executable)}.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // The tool isn't there (a broken install, or no PostgreSQL on a developer's PATH).
            return new ProcessResult(-1, $"{Path.GetFileName(executable)} was not found.");
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutSource.CancelAfter(timeout);
        try
        {
            if (leavesChildRunning)
                await exited.Task.WaitAsync(timeoutSource.Token);
            else
                await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: !leavesChildRunning); } catch (InvalidOperationException) { }
            if (ct.IsCancellationRequested) throw;
            return new ProcessResult(-1, $"{Path.GetFileName(executable)} did not finish within {timeout.TotalSeconds:0} s.");
        }

        // Let the output handlers drain (a tool that leaves a server running may never close its output).
        if (!leavesChildRunning) process.WaitForExit();
        lock (output) return new ProcessResult(process.ExitCode, output.ToString());
    }

    /// <summary>The tool's file name on this OS (<c>pg_ctl.exe</c> on Windows).</summary>
    public static string Tool(string binFolder, string name)
    {
        var withExtension = OperatingSystem.IsWindows() ? name + ".exe" : name;
        var inFolder = string.IsNullOrWhiteSpace(binFolder) ? withExtension : Path.Combine(binFolder, withExtension);
        // No folder configured (a developer's machine): the tool on the PATH.
        return File.Exists(inFolder) || string.IsNullOrWhiteSpace(binFolder) ? inFolder : withExtension;
    }
}
