using System.Runtime.InteropServices;

// Keep the native dependency beside this executable, never in the working directory.
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
static class NativeCore {
    const string Library="isla_core.dll";
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]
    internal static extern float isla_audio(uint command,float value);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]
    internal static extern void isla_stats([Out] double[] samples);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]
    internal static extern void isla_release_stats();
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]
    internal static extern int isla_palette([In] byte[] pixels,int length);
}
