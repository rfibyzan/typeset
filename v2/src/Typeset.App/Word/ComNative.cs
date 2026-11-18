using System.Runtime.InteropServices;

namespace Typeset.App.Word;

/// <summary>The handful of ole32/oleaut32 entry points and IUnknown slots the IDispatch layer needs.</summary>
internal static unsafe partial class ComNative
{
    public const uint COINIT_APARTMENTTHREADED = 0x2;
    public const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);
    public const int DISP_E_EXCEPTION = unchecked((int)0x80020009);
    public const uint LOCALE_USER_DEFAULT = 0x0400;

    public static readonly Guid IID_IDispatch = new("00020400-0000-0000-C000-000000000046");

    [ThreadStatic]
    private static bool t_initialized;

    [LibraryImport("ole32.dll")]
    public static partial int CoInitializeEx(nint reserved, uint coInit);

    [LibraryImport("ole32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int CLSIDFromProgID(string progId, Guid* clsid);

    [LibraryImport("oleaut32.dll")]
    public static partial int GetActiveObject(Guid* clsid, nint reserved, nint* unknown);

    [LibraryImport("oleaut32.dll")]
    public static partial int VariantClear(Variant* variant);

    [LibraryImport("oleaut32.dll")]
    public static partial nint SysAllocStringLen(char* chars, uint length);

    [LibraryImport("oleaut32.dll")]
    public static partial void SysFreeString(nint bstr);

    /// <summary>Joins the calling thread to an STA once. A thread already in another apartment is left as is.</summary>
    public static void EnsureSta()
    {
        if (t_initialized)
            return;
        int hr = CoInitializeEx(0, COINIT_APARTMENTTHREADED);
        if (hr < 0 && hr != RPC_E_CHANGED_MODE)
            Marshal.ThrowExceptionForHR(hr);
        t_initialized = true;
    }

    public static string? ReadBstr(nint bstr) => bstr == 0 ? null : new string((char*)bstr, 0, *((int*)bstr - 1) / 2);

    public static nint AllocBstr(string s)
    {
        fixed (char* p = s)
        {
            nint b = SysAllocStringLen(p, (uint)s.Length);
            if (b == 0)
                throw new OutOfMemoryException();
            return b;
        }
    }

    // IUnknown vtable: 0 QueryInterface, 1 AddRef, 2 Release.
    public static int QueryInterface(nint unknown, Guid* iid, nint* result) =>
        ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)(*(void***)unknown)[0])(unknown, iid, result);

    public static uint AddRef(nint unknown) =>
        ((delegate* unmanaged[Stdcall]<nint, uint>)(*(void***)unknown)[1])(unknown);

    public static uint Release(nint unknown) =>
        ((delegate* unmanaged[Stdcall]<nint, uint>)(*(void***)unknown)[2])(unknown);
}
