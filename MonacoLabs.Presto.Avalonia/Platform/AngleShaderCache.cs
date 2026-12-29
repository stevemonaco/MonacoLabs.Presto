using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.OpenGL.Egl;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;

namespace MonacoLabs.Presto.Platform;

/// <summary>
/// Gives ANGLE, which Avalonia draws through on Windows, a <see cref="ShaderCacheFiles"/> for the shaders it compiles, through
/// <c>EGL_ANDROID_blob_cache</c>. ANGLE's keys cover its own version, the GPU and the driver's version.
/// </summary>
internal static unsafe class AngleShaderCache
{
    private const string ContextManager = "Avalonia.Rendering.PlatformRenderInterfaceContextManager, Avalonia.Base";
    private const string ServerCompositor = "Avalonia.Rendering.Composition.Server.ServerCompositor, Avalonia.Base";

    private static volatile ShaderCacheFiles? s_files;
    private static bool s_attached;

    /// <summary>Caches in <paramref name="directory"/> from now on. Without ANGLE, or where Avalonia's internals have moved, it does nothing.</summary>
    public static void Use(string directory)
    {
        if (!OperatingSystem.IsWindows())
            return;
        s_files = new ShaderCacheFiles(directory);
        if (s_attached)
            return;
        try
        {
            if (GetService(CurrentLocator(null), typeof(Avalonia.Rendering.Composition.Compositor)) is not Avalonia.Rendering.Composition.Compositor compositor)
                return;
            Attach(compositor);
            s_attached = true;
        }
        catch (Exception e) when (e is MissingMemberException or TypeLoadException)
        {
        }
    }

    /// <summary>Hooks the GPU context of <paramref name="compositor"/> and each that replaces it when the device is lost.</summary>
    internal static void Attach(Avalonia.Rendering.Composition.Compositor compositor)
    {
        var manager = RenderInterface(Server(compositor));
        AddContextCreated(manager, _ => Hook(GpuContext(manager)));
        Hook(GpuContext(manager));
    }

    private static void Hook(IPlatformGraphicsContext? context)
    {
        if (context is not EglContext egl)
            return;
        var set = (delegate* unmanaged[Stdcall]<nint, delegate* unmanaged[Cdecl]<void*, nint, void*, nint, void>, delegate* unmanaged[Cdecl]<void*, nint, void*, nint, nint>, void>)
            egl.GlInterface.GetProcAddress("eglSetBlobCacheFuncsANDROID");
        // A display takes the functions once and ignores a second call.
        if (set != null)
            set(egl.Display.Handle, &SetBlob, &GetBlob);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void SetBlob(void* key, nint keySize, void* value, nint valueSize) =>
        s_files?.Write(new(key, (int)keySize), new(value, (int)valueSize));

    /// <returns>The size of the value, copied into <paramref name="value"/> when it fits, or 0 when there is none.</returns>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint GetBlob(void* key, nint keySize, void* value, nint valueSize)
    {
        if (s_files?.Read(new(key, (int)keySize)) is not { } blob)
            return 0;
        if (valueSize >= blob.Length)
            blob.CopyTo(new Span<byte>(value, blob.Length));
        return blob.Length;
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "get_CurrentMutable")]
    private static extern AvaloniaLocator CurrentLocator(AvaloniaLocator? type);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetService")]
    private static extern object? GetService(AvaloniaLocator locator, Type service);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Server")]
    [return: UnsafeAccessorType(ServerCompositor)]
    private static extern object Server(Avalonia.Rendering.Composition.Compositor compositor);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_RenderInterface")]
    [return: UnsafeAccessorType(ContextManager)]
    private static extern object RenderInterface([UnsafeAccessorType(ServerCompositor)] object server);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_GpuContext")]
    private static extern IPlatformGraphicsContext? GpuContext([UnsafeAccessorType(ContextManager)] object manager);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "add_ContextCreated")]
    private static extern void AddContextCreated([UnsafeAccessorType(ContextManager)] object manager, Action<IPlatformRenderInterfaceContext> created);
}
