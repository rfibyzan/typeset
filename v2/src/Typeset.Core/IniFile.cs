using System.Runtime.InteropServices;
using System.Text;

namespace Typeset.Core;

/// <summary>Thin wrapper over the Win32 private-profile API. No caching: every call hits the file.</summary>
public sealed class IniFile(string path)
{
    private const int BufferChars = 32767;

    public string Path { get; } = path;

    public bool Exists => File.Exists(Path);

    public string Read(string section, string key, string fallback = "")
    {
        var sb = new StringBuilder(BufferChars);
        uint n = GetPrivateProfileStringW(section, key, fallback, sb, (uint)sb.Capacity, Path);
        return sb.ToString(0, (int)n).Trim();
    }

    public IReadOnlyList<KeyValuePair<string, string>> ReadSection(string section)
    {
        var buf = new char[BufferChars];
        uint n = GetPrivateProfileSectionW(section, buf, (uint)buf.Length, Path);
        var result = new List<KeyValuePair<string, string>>();
        int start = 0;
        for (int i = 0; i < n; i++)
        {
            if (buf[i] != '\0') continue;
            if (i > start)
            {
                var entry = new string(buf, start, i - start);
                int eq = entry.IndexOf('=');
                if (eq > 0)
                    result.Add(new(entry[..eq].Trim(), entry[(eq + 1)..].Trim()));
            }
            start = i + 1;
        }
        return result;
    }

    public void Write(string section, string key, string value)
    {
        if (!WritePrivateProfileStringW(section, key, value, Path))
            throw new IOException($"WritePrivateProfileString failed for '{Path}'", Marshal.GetLastWin32Error());
    }

    public void DeleteKey(string section, string key)
    {
        if (!WritePrivateProfileStringW(section, key, null, Path))
            throw new IOException($"WritePrivateProfileString failed for '{Path}'", Marshal.GetLastWin32Error());
    }

    public void DeleteSection(string section)
    {
        if (!WritePrivateProfileStringW(section, null, null, Path))
            throw new IOException($"WritePrivateProfileString failed for '{Path}'", Marshal.GetLastWin32Error());
    }

    /// <summary>Creates a file holding only the UTF-16 LE BOM so the profile API keeps it Unicode. No-op if it exists.</summary>
    public void CreateEmptyUtf16()
    {
        if (Exists) return;
        File.WriteAllBytes(Path, [0xFF, 0xFE]);
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetPrivateProfileStringW(string section, string key, string def, StringBuilder ret, uint size, string file);

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetPrivateProfileSectionW(string section, char[] ret, uint size, string file);

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileStringW(string section, string? key, string? value, string file);
}
