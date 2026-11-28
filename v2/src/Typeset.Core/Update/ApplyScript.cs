using System.Text;

namespace Typeset.Core.Update;

public static class ApplyScript
{
    private const string Forbidden = "\"%&^|<>!";

    /// <summary>
    /// Builds the install .bat: wait for the process to exit, copy the payload over the install folder
    /// (never *.ini), relaunch, self-delete. The caller writes it as UTF-8; chcp 65001 makes cmd read it so.
    /// </summary>
    public static string Build(int waitPid, string sourceDir, string installDir, string exePath)
    {
        Check(sourceDir); Check(installDir); Check(exePath);

        var sb = new StringBuilder();
        void L(string s) => sb.Append(s).Append("\r\n");
        L("@echo off");
        L("chcp 65001>nul");
        L("setlocal");
        L(":waitloop");
        L($"tasklist /FI \"PID eq {waitPid}\" 2>nul | find \"{waitPid}\" >nul");
        L("if not errorlevel 1 (timeout /t 1 /nobreak >nul & goto waitloop)");
        L($"robocopy \"{sourceDir}\" \"{installDir}\" /E /XF *.ini /NFL /NDL /NJH /NJS >nul 2>&1");
        L($"start \"\" \"{exePath}\"");
        L("(goto) 2>nul & del \"%~f0\"");
        return sb.ToString();
    }

    private static void Check(string path)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException($"Path must be absolute: {path}");
        if (path.IndexOfAny(Forbidden.ToCharArray()) >= 0 || path.Any(char.IsControl))
            throw new ArgumentException($"Path contains a character that is unsafe in a batch file: {path}");
    }
}
