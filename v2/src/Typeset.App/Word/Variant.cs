using System.Runtime.InteropServices;

namespace Typeset.App.Word;

/// <summary>An x64 VARIANT (24 bytes). Only the types Typeset sends to or reads from Word are mapped.</summary>
[StructLayout(LayoutKind.Explicit, Size = 24)]
internal unsafe struct Variant
{
    public const ushort VT_EMPTY = 0;
    public const ushort VT_NULL = 1;
    public const ushort VT_I2 = 2;
    public const ushort VT_I4 = 3;
    public const ushort VT_R4 = 4;
    public const ushort VT_R8 = 5;
    public const ushort VT_BSTR = 8;
    public const ushort VT_DISPATCH = 9;
    public const ushort VT_BOOL = 11;

    [FieldOffset(0)] public ushort Vt;
    [FieldOffset(8)] public short I2;
    [FieldOffset(8)] public int I4;
    [FieldOffset(8)] public float R4;
    [FieldOffset(8)] public double R8;
    [FieldOffset(8)] public short Bool;
    [FieldOffset(8)] public nint Ptr;

    /// <summary>Builds an owned VARIANT. The caller releases it with VariantClear.</summary>
    public static Variant From(object? value)
    {
        Variant v = default;
        switch (value)
        {
            case null:
                break;
            case int i:
                v.Vt = VT_I4;
                v.I4 = i;
                break;
            case float f:
                v.Vt = VT_R8;
                v.R8 = f;
                break;
            case double d:
                v.Vt = VT_R8;
                v.R8 = d;
                break;
            case bool b:
                v.Vt = VT_BOOL;
                v.Bool = b ? (short)-1 : (short)0;
                break;
            case string s:
                v.Vt = VT_BSTR;
                v.Ptr = ComNative.AllocBstr(s);
                break;
            case Dispatch disp:
                v.Vt = VT_DISPATCH;
                v.Ptr = disp.Pointer;
                ComNative.AddRef(v.Ptr);
                break;
            default:
                throw new ArgumentException($"Unsupported COM argument type {value.GetType().Name}.", nameof(value));
        }
        return v;
    }

    /// <summary>Converts to a managed value. A returned Dispatch holds its own reference; the VARIANT still needs VariantClear.</summary>
    public readonly object? ToObject() => Vt switch
    {
        VT_EMPTY or VT_NULL => null,
        VT_I2 => (int)I2,
        VT_I4 => I4,
        VT_R4 => R4,
        VT_R8 => R8,
        VT_BOOL => Bool != 0,
        VT_BSTR => ComNative.ReadBstr(Ptr) ?? string.Empty,
        VT_DISPATCH => Ptr == 0 ? null : Dispatch.FromBorrowed(Ptr),
        _ => throw new NotSupportedException($"Unsupported COM result type VT {Vt}."),
    };
}
