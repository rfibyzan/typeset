using System.Text;

namespace Typeset.Core.Update;

public static class ApplyScript
{
    private const string Forbidden = "\"%&^|<>!";

    /// <summary>
    /// Builds the install .bat: wait for the process to exit, copy the payload over the install folder
    /// (never *.ini), relaunch, self-delete. The caller must write it as UTF-8 without BOM; chcp 65001 makes cmd read it so.
    /// </summary>
    public static string Build(int waitPid, string sourceDir, string installDir, string exePath)
    {
        Check(sourceDir); Check(installDir); Check(exePath);

        sourceDir = TrimSeparators(sourceDir);
        installDir = TrimSeparators(installDir);

        var sb = new StringBuilder();
        void L(string s) => sb.Append(s).Append("\r\n");
        L("@echo off");
        L("chcp 65001>nul");
        L("setlocal");
        L("set /a n=0");
        L(":waitloop");
        L($"tasklist /FI \"PID eq {waitPid}\" 2>nul | find \"{waitPid}\" >nul");
        L("if errorlevel 1 goto copy");
        L("set /a n+=1");
        L("if %n% GEQ 60 goto done");
        L("timeout /t 1 /nobreak >nul");
        L("goto waitloop");
        L(":copy");
        L($"robocopy \"{sourceDir}\" \"{installDir}\" /E /XF *.ini /R:2 /W:1 /NFL /NDL /NJH /NJS >nul 2>&1");
        L($"start \"\" \"{exePath}\"");
        L(":done");
        L("(goto) 2>nul & del \"%~f0\"");
        return sb.ToString();
    }

    // A trailing backslash before the closing quote would be read by robocopy as an escaped quote.
    private static string TrimSeparators(string path)
    {
        var t = path.TrimEnd('\\', '/');
        return t.Length == 2 && t[1] == ':' ? t + "\\." : t;
    }

    private static void Check(string path)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException($"Path must be absolute: {path}");
        if (path.IndexOfAny(Forbidden.ToCharArray()) >= 0 || path.Any(char.IsControl))
            throw new ArgumentException($"Path contains a character that is unsafe in a batch file: {path}");
    }
}
