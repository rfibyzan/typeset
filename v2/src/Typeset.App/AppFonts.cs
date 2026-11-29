using System.Runtime.InteropServices;

namespace Typeset.App;

/// <summary>Registers the bundled Geist files: copied to the per-user fonts folder, loaded privately, listed in HKCU.</summary>
internal static unsafe partial class AppFonts
{
    private const uint FR_PRIVATE = 0x10;
    private const nint HKEY_CURRENT_USER = unchecked((int)0x80000001);
    private const uint KEY_SET_VALUE = 0x0002;
    private const uint REG_SZ = 1;
    private const string FontsKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts";

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int AddFontResourceExW(string path, uint flags, nint reserved);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegCreateKeyExW(nint key, string subKey, uint reserved, nint cls, uint options, uint access, nint security, nint* result, uint* disposition);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int RegSetValueExW(nint key, string name, uint reserved, uint type, char* data, uint size);

    [LibraryImport("advapi32.dll")]
    private static partial int RegCloseKey(nint key);

    public static void Install(string exeDir)
    {
        try
        {
            string source = Path.Combine(exeDir, "assets", "fonts");
            if (!Directory.Exists(source))
                return;
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(localAppData))
                return;
            string userFonts = Path.Combine(localAppData, "Microsoft", "Windows", "Fonts");
            try { Directory.CreateDirectory(userFonts); } catch (Exception) { }

            foreach (string file in Directory.EnumerateFiles(source, "*.ttf"))
            {
                string name = Path.GetFileName(file);
                string dest = Path.Combine(userFonts, name);
                if (!File.Exists(dest))
                {
                    try { File.Copy(file, dest, overwrite: false); } catch (Exception) { }
                }
                if (!File.Exists(dest))
                    continue;
                try { AddFontResourceExW(dest, FR_PRIVATE, 0); } catch (Exception) { }
                try { WriteRegistry(name + " (TrueType)", dest); } catch (Exception) { }
            }
        }
        catch (Exception)
        {
        }
    }

    private static void WriteRegistry(string valueName, string path)
    {
        nint key;
        if (RegCreateKeyExW(HKEY_CURRENT_USER, FontsKey, 0, 0, 0, KEY_SET_VALUE, 0, &key, null) != 0)
            return;
        try
        {
            fixed (char* data = path)
                RegSetValueExW(key, valueName, 0, REG_SZ, data, (uint)((path.Length + 1) * sizeof(char)));
        }
        finally
        {
            RegCloseKey(key);
        }
    }
}
