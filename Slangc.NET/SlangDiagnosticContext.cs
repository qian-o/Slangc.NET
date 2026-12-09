using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Slangc.NET;

internal sealed unsafe class SlangDiagnosticContext : IDisposable
{
    private readonly StringBuilder builder = new();
    private GCHandle handle;

    public SlangDiagnosticContext()
    {
        handle = GCHandle.Alloc(builder);
    }

    public void Register(SlangCompileRequest request)
    {
        ObjectDisposedException.ThrowIf(!handle.IsAllocated, this);

        request.SetDiagnosticCallback(&DiagnosticCallback, (void*)GCHandle.ToIntPtr(handle));
    }

    public override string ToString()
    {
        return builder.ToString();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void DiagnosticCallback(byte* message, void* userData)
    {
        GCHandle handle = GCHandle.FromIntPtr((nint)userData);

        if (handle.Target is StringBuilder builder)
        {
            builder.Append(Marshal.PtrToStringUTF8((nint)message));
        }
    }

    public void Dispose()
    {
        if (handle.IsAllocated)
        {
            handle.Free();
        }
    }
}