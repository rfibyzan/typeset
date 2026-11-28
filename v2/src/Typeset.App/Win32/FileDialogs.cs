using System.Runtime.InteropServices;
using static Typeset.App.Win32.NativeMethods;

namespace Typeset.App.Win32;

/// <summary>The common Save / Open dialogs through comdlg32. The struct is blittable, so NativeAOT needs no marshalling.</summary>
internal static unsafe partial class FileDialogs
{
    private const uint OFN_OVERWRITEPROMPT = 0x00000002;
    private const uint OFN_PATHMUSTEXIST = 0x00000800;
    private const uint OFN_FILEMUSTEXIST = 0x00001000;
    private const uint OFN_NOCHANGEDIR = 0x00000008;
    private const int PathChars = 1024;

    [StructLayout(LayoutKind.Sequential)]
    private struct OPENFILENAMEW
    {
        public uint lStructSize;
        public nint hwndOwner;
        public nint hInstance;
        public char* lpstrFilter;
        public char* lpstrCustomFilter;
        public uint nMaxCustFilter;
        public uint nFilterIndex;
        public char* lpstrFile;
        public uint nMaxFile;
        public char* lpstrFileTitle;
        public uint nMaxFileTitle;
        public char* lpstrInitialDir;
        public char* lpstrTitle;
        public uint Flags;
        public ushort nFileOffset;
        public ushort nFileExtension;
        public char* lpstrDefExt;
        public nint lCustData;
        public nint lpfnHook;
        public char* lpTemplateName;
        public nint pvReserved;
        public uint dwReserved;
        public uint FlagsEx;
    }

    [LibraryImport("comdlg32.dll", EntryPoint = "GetSaveFileNameW")]
    private static partial int GetSaveFileNameW(OPENFILENAMEW* ofn);

    [LibraryImport("comdlg32.dll", EntryPoint = "GetOpenFileNameW")]
    private static partial int GetOpenFileNameW(OPENFILENAMEW* ofn);

    /// <summary>The Save As dialog. <paramref name="filter"/> is like <c>JSON (*.json)</c>. Null when canceled.</summary>
    public static string? Save(nint owner, string defaultName, string filter) =>
        Show(owner, defaultName, filter, save: true);

    /// <summary>The Open dialog. <paramref name="filter"/> is like <c>JSON (*.json)</c>. Null when canceled.</summary>
    public static string? Open(nint owner, string filter) => Show(owner, "", filter, save: false);

    private static string? Show(nint owner, string name, string filter, bool save)
    {
        int open = filter.IndexOf('(');
        int close = filter.LastIndexOf(')');
        string pattern = open >= 0 && close > open ? filter[(open + 1)..close] : "*.*";
        string ext = pattern.StartsWith("*.", StringComparison.Ordinal) ? pattern[2..] : "";

        // "<description>\0<pattern>\0\0"
        string filterText = filter + "\0" + pattern + "\0";
        char* file = stackalloc char[PathChars];
        for (int i = 0; i < PathChars; i++)
            file[i] = '\0';
        int n = Math.Min(name.Length, PathChars - 1);
        for (int i = 0; i < n; i++)
            file[i] = name[i];

        fixed (char* filterPtr = filterText)
        fixed (char* extPtr = ext)
        {
            OPENFILENAMEW ofn = new()
            {
                lStructSize = (uint)sizeof(OPENFILENAMEW),
                hwndOwner = owner,
                lpstrFilter = filterPtr,
                nFilterIndex = 1,
                lpstrFile = file,
                nMaxFile = PathChars,
                lpstrDefExt = ext == "" ? null : extPtr,
                Flags = OFN_NOCHANGEDIR | (save ? OFN_OVERWRITEPROMPT | OFN_PATHMUSTEXIST : OFN_FILEMUSTEXIST),
            };
            int ok = save ? GetSaveFileNameW(&ofn) : GetOpenFileNameW(&ofn);
            return ok == 0 ? null : new string(file);
        }
    }
}
