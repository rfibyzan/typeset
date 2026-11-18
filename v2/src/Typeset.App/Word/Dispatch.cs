using System.Runtime.InteropServices;

namespace Typeset.App.Word;

/// <summary>
/// Late-bound IDispatch calls without <c>dynamic</c> or COM interop marshalling, so it survives NativeAOT.
/// Owns one reference. Use it on the thread that created it, and dispose it: an unreleased reference can keep Word alive.
/// </summary>
internal sealed unsafe class Dispatch : IDisposable
{
    private const ushort DISPATCH_METHOD = 1;
    private const ushort DISPATCH_PROPERTYGET = 2;
    private const ushort DISPATCH_PROPERTYPUT = 4;
    private const int DISPID_PROPERTYPUT = -3;

    [StructLayout(LayoutKind.Sequential)]
    private struct DispParams
    {
        public Variant* Args;
        public int* NamedArgs;
        public uint ArgCount;
        public uint NamedArgCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExcepInfo
    {
        public ushort Code;
        public ushort Reserved;
        public nint Source;
        public nint Description;
        public nint HelpFile;
        public uint HelpContext;
        public nint ReservedPtr;
        public nint DeferredFillIn;
        public int Scode;
    }

    private nint _ptr;
    private Dictionary<string, int>? _dispIds;

    private Dispatch(nint ptr) => _ptr = ptr;

    internal nint Pointer => _ptr != 0 ? _ptr : throw new ObjectDisposedException(nameof(Dispatch));

    /// <summary>Wraps a pointer the caller does not own; takes a new reference.</summary>
    internal static Dispatch FromBorrowed(nint ptr)
    {
        ComNative.AddRef(ptr);
        return new Dispatch(ptr);
    }

    /// <summary>Returns the running instance registered for <paramref name="progId"/>, or null when there is none.</summary>
    public static Dispatch? GetActive(string progId)
    {
        ComNative.EnsureSta();
        Guid clsid;
        if (ComNative.CLSIDFromProgID(progId, &clsid) < 0)
            return null;
        nint unknown;
        if (ComNative.GetActiveObject(&clsid, 0, &unknown) < 0 || unknown == 0)
            return null;
        try
        {
            Guid iid = ComNative.IID_IDispatch;
            nint disp;
            if (ComNative.QueryInterface(unknown, &iid, &disp) < 0 || disp == 0)
                return null;
            return new Dispatch(disp);
        }
        finally
        {
            ComNative.Release(unknown);
        }
    }

    public object? Get(string name, params object[] args) =>
        Invoke(name, DISPATCH_PROPERTYGET | DISPATCH_METHOD, args, isPut: false);

    public Dispatch GetObject(string name, params object[] args) =>
        Get(name, args) as Dispatch ?? throw new COMException($"{name} did not return an object.");

    public void Set(string name, object value) =>
        Invoke(name, DISPATCH_PROPERTYPUT, [value], isPut: true);

    public object? Call(string name, params object[] args) =>
        Invoke(name, DISPATCH_METHOD, args, isPut: false);

    private int DispId(string name)
    {
        _dispIds ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (_dispIds.TryGetValue(name, out int cached))
            return cached;

        nint self = Pointer;
        Guid iidNull = Guid.Empty;
        int id;
        int hr;
        fixed (char* pName = name)
        {
            char* names = pName;
            // IDispatch slot 5: GetIDsOfNames(riid, rgszNames, cNames, lcid, rgDispId)
            hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, char**, uint, uint, int*, int>)(*(void***)self)[5])(
                self, &iidNull, &names, 1, ComNative.LOCALE_USER_DEFAULT, &id);
        }
        if (hr < 0)
            throw new COMException($"Unknown member '{name}'.", hr);
        _dispIds[name] = id;
        return id;
    }

    private object? Invoke(string name, ushort flags, object[] args, bool isPut)
    {
        int dispId = DispId(name);
        nint self = Pointer;
        int count = args.Length;
        Variant* argv = stackalloc Variant[Math.Max(count, 1)];
        int built = 0;
        Variant result = default;
        ExcepInfo excep = default;
        try
        {
            // DISPPARAMS takes arguments right to left.
            for (; built < count; built++)
                argv[count - 1 - built] = Variant.From(args[built]);

            int namedPut = DISPID_PROPERTYPUT;
            DispParams dp = new()
            {
                Args = argv,
                NamedArgs = isPut ? &namedPut : null,
                ArgCount = (uint)count,
                NamedArgCount = isPut ? 1u : 0u,
            };
            Guid iidNull = Guid.Empty;
            uint argErr = 0;
            // IDispatch slot 6: Invoke(dispId, riid, lcid, wFlags, pDispParams, pVarResult, pExcepInfo, puArgErr)
            int hr = ((delegate* unmanaged[Stdcall]<nint, int, Guid*, uint, ushort, DispParams*, Variant*, ExcepInfo*, uint*, int>)(*(void***)self)[6])(
                self, dispId, &iidNull, ComNative.LOCALE_USER_DEFAULT, flags, &dp, isPut ? null : &result, &excep, &argErr);
            if (hr < 0)
                throw Failure(name, hr, ref excep);
            return result.ToObject();
        }
        finally
        {
            for (int i = 0; i < built; i++)
                ComNative.VariantClear(&argv[count - 1 - i]);
            ComNative.VariantClear(&result);
        }
    }

    private static COMException Failure(string name, int hr, ref ExcepInfo excep)
    {
        // Word returns some errors (e.g. Font.Size = -5, 0x800A16D3) as a bare HRESULT with no EXCEPINFO.
        if (hr != ComNative.DISP_E_EXCEPTION)
            return new COMException($"{name} failed (0x{hr:X8}).", hr);

        if (excep.DeferredFillIn != 0)
        {
            fixed (ExcepInfo* p = &excep)
                ((delegate* unmanaged[Stdcall]<ExcepInfo*, int>)excep.DeferredFillIn)(p);
        }
        string? description = ComNative.ReadBstr(excep.Description);
        ComNative.SysFreeString(excep.Source);
        ComNative.SysFreeString(excep.Description);
        ComNative.SysFreeString(excep.HelpFile);
        int code = excep.Scode != 0 ? excep.Scode : hr;
        return new COMException(string.IsNullOrWhiteSpace(description) ? $"{name} failed (0x{code:X8})." : description.Trim(), code);
    }

    public void Dispose()
    {
        nint p = _ptr;
        _ptr = 0;
        if (p != 0)
            ComNative.Release(p);
    }
}
