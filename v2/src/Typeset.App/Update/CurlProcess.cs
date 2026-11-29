using System.Diagnostics;
using System.Text;

namespace Typeset.App.Update;

/// <summary>
/// Runs the system curl.exe, so the network stack stays out of Typeset's process (memory budget, no HttpClient).
/// A missing curl.exe or a failed start returns null; nothing here throws to the caller.
/// </summary>
internal static class CurlProcess
{
    public static string ExePath => Path.Combine(Environment.SystemDirectory, "curl.exe");

    private const int CheckTimeoutMs = 15_000;

    /// <summary>
    /// Fetches <paramref name="url"/> and returns its body, or null on any failure (curl missing, non-zero exit,
    /// body over <paramref name="maxChars"/>). Blocks: call it from a background thread only.
    /// </summary>
    public static string? Fetch(string url, int maxChars, string protocols)
    {
        Process? p = Start(["-L", "--fail", "--silent", "--show-error", "--proto", protocols, "--proto-redir", protocols,
            "--max-time", "8", url], redirectOutput: true);
        if (p is null)
            return null;
        using (p)
        {
            try
            {
                var sb = new StringBuilder();
                var buffer = new char[4096];
                int n;
                while ((n = p.StandardOutput.Read(buffer, 0, buffer.Length)) > 0)
                {
                    sb.Append(buffer, 0, n);
                    if (sb.Length > maxChars)
                    {
                        Kill(p);
                        return null;
                    }
                }
                if (!p.WaitForExit(CheckTimeoutMs))
                {
                    Kill(p);
                    return null;
                }
                return p.ExitCode == 0 ? sb.ToString() : null;
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                Kill(p);
                return null;
            }
        }
    }

    /// <summary>
    /// Starts curl writing <paramref name="url"/> to <paramref name="file"/>, refusing anything larger than
    /// <paramref name="maxSize"/> (64 MB when that is 0). The caller owns the process.
    /// </summary>
    public static Process? StartDownload(string url, string file, long maxSize, string protocols)
    {
        var args = new List<string> { "-L", "--fail", "--silent", "--show-error", "--proto", protocols, "--proto-redir", protocols };
        // No size in the manifest: still cap the download at 64 MB.
        long cap = maxSize > 0 ? maxSize : 64L * 1024 * 1024;
        args.Add("--max-filesize");
        args.Add(cap.ToString(System.Globalization.CultureInfo.InvariantCulture));
        args.AddRange(["-o", file, url]);
        return Start(args, redirectOutput: false);
    }

    /// <summary>Completes with the exit code once the process has exited, or -1 when it cannot be read. Never faults.</summary>
    public static async Task<int> ExitCodeAsync(Process p)
    {
        try
        {
            await p.WaitForExitAsync().ConfigureAwait(false);
            return p.ExitCode;
        }
        catch
        {
            // Reported as a failed download; the caller must still hear about it.
            return -1;
        }
    }

    /// <summary>Kills the process and its children; a process that already exited is ignored.</summary>
    public static void Kill(Process p)
    {
        try
        {
            p.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
        }
    }

    private static Process? Start(IEnumerable<string> args, bool redirectOutput)
    {
        string exe = ExePath;
        if (!File.Exists(exe))
            return null;
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = redirectOutput,
        };
        if (redirectOutput)
            info.StandardOutputEncoding = new UTF8Encoding(false);
        foreach (string a in args)
            info.ArgumentList.Add(a);
        try
        {
            return Process.Start(info);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }
}
