using System.Runtime.InteropServices;

namespace Slangc.NET;

/// <summary>
/// Provides static methods for compiling Slang shader code using the Slang compiler.
/// This is the main entry point for the Slangc.NET library.
/// </summary>
public static unsafe class SlangCompiler
{
    /// <summary>
    /// Shared Slang session instance used for all compilation requests.
    /// </summary>
    private static readonly ThreadLocal<SlangSession> session = new(() => new());

    static SlangCompiler()
    {
        nint slangCompiler;

        string architecture = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

        if (OperatingSystem.IsWindows())
        {
            slangCompiler = Load(Path.Combine(AppContext.BaseDirectory, "runtimes", $"win-{architecture}", "native", "slang-compiler.dll"),
                                 Path.Combine(AppContext.BaseDirectory, "slang-compiler.dll"),
                                 "slang-compiler.dll");
        }
        else if (OperatingSystem.IsLinux())
        {
            slangCompiler = Load(Path.Combine(AppContext.BaseDirectory, "runtimes", $"linux-{architecture}", "native", "libslang-compiler.so"),
                                 Path.Combine(AppContext.BaseDirectory, "libslang-compiler.so"),
                                 "libslang-compiler.so");
        }
        else if (OperatingSystem.IsMacOS())
        {
            slangCompiler = Load(Path.Combine(AppContext.BaseDirectory, "runtimes", $"osx-{architecture}", "native", "libslang-compiler.dylib"),
                                 Path.Combine(AppContext.BaseDirectory, "libslang-compiler.dylib"),
                                 "libslang-compiler.dylib");
        }
        else
        {
            throw new PlatformNotSupportedException("Slangc.NET is not supported on this platform.");
        }

        NativeLibrary.SetDllImportResolver(typeof(SlangCompiler).Assembly, (_, _, _) => slangCompiler);

        static nint Load(params string[] paths)
        {
            foreach (string path in paths)
            {
                if (File.Exists(path) && NativeLibrary.TryLoad(path, out nint handle))
                {
                    return handle;
                }
            }

            return 0;
        }
    }

    /// <summary>
    /// Compiles a Slang shader from one or more source files specified through the command line arguments.
    /// </summary>
    /// <param name="args">Command line arguments for the Slang compiler (e.g., source file paths, target profiles, entry points, etc.).</param>
    /// <returns>The compiled shader bytecode as a byte array.</returns>
    /// <exception cref="Exception">Thrown when compilation fails, with the Slang diagnostic messages as the exception message.</exception>
    public static byte[] Compile(params ReadOnlySpan<string> args)
    {
        using SlangDiagnosticContext diagnostics = new();
        using SlangCompileRequest request = session.Value!.CreateCompileRequest();

        diagnostics.Register(request);

        Compile(request, args, diagnostics);

        return request.GetResult();
    }

    /// <summary>
    /// Compiles a Slang shader from one or more source files and returns reflection information.
    /// </summary>
    /// <param name="args">Command line arguments for the Slang compiler (e.g., source file paths, target profiles, entry points, etc.).</param>
    /// <param name="reflection">Outputs reflection information about the compiled shader including parameters and entry points.</param>
    /// <returns>The compiled shader bytecode as a byte array.</returns>
    /// <exception cref="Exception">Thrown when compilation fails, with the Slang diagnostic messages as the exception message.</exception>
    public static byte[] CompileWithReflection(ReadOnlySpan<string> args, out SlangReflection reflection)
    {
        using SlangDiagnosticContext diagnostics = new();
        using SlangCompileRequest request = session.Value!.CreateCompileRequest();

        diagnostics.Register(request);

        Compile(request, args, diagnostics);

        reflection = new(request.Handle);

        return request.GetResult();
    }

    /// <summary>
    /// Compiles a Slang shader from an in-memory source string with the specified command line arguments.
    /// </summary>
    /// <param name="slang">The Slang shader source code to compile.</param>
    /// <param name="args">Command line arguments for the Slang compiler (e.g., target profiles, entry points, etc.).
    /// Source file path arguments are not required since the source is provided directly.</param>
    /// <returns>The compiled shader bytecode as a byte array.</returns>
    /// <exception cref="Exception">Thrown when compilation fails, with the Slang diagnostic messages as the exception message.</exception>
    public static byte[] Compile(string slang, params ReadOnlySpan<string> args)
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.slang");
        File.WriteAllText(path, slang);

        try
        {
            return Compile([path, .. args]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Compiles a Slang shader from an in-memory source string with the specified command line arguments
    /// and returns reflection information.
    /// </summary>
    /// <param name="slang">The Slang shader source code to compile.</param>
    /// <param name="args">Command line arguments for the Slang compiler (e.g., target profiles, entry points, etc.).
    /// Source file path arguments are not required since the source is provided directly.</param>
    /// <param name="reflection">Outputs reflection information about the compiled shader including parameters and entry points.</param>
    /// <returns>The compiled shader bytecode as a byte array.</returns>
    /// <exception cref="Exception">Thrown when compilation fails, with the Slang diagnostic messages as the exception message.</exception>
    public static byte[] CompileWithReflection(string slang, ReadOnlySpan<string> args, out SlangReflection reflection)
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.slang");
        File.WriteAllText(path, slang);

        try
        {
            return CompileWithReflection([path, .. args], out reflection);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Configures the compile request from command line arguments and executes the compilation. Diagnostic
    /// messages produced by the Slang compiler are collected and surfaced through the thrown exception when
    /// an error occurs.
    /// </summary>
    /// <param name="request">The compile request to use for compilation.</param>
    /// <param name="args">Command line arguments to pass to the compiler.</param>
    /// <param name="diagnostics">The diagnostic context used to collect compiler messages.</param>
    /// <exception cref="Exception">Thrown when command line processing or compilation fails.</exception>
    private static void Compile(SlangCompileRequest request, ReadOnlySpan<string> args, SlangDiagnosticContext diagnostics)
    {
        if (request.ProcessCommandLineArguments(args) is not 0)
        {
            throw new Exception(diagnostics.ToString());
        }

        if (request.Compile() is not 0)
        {
            throw new Exception(diagnostics.ToString());
        }
    }
}
