using System.Runtime.InteropServices;

// Keep the native dependency beside this executable, never in the working directory.
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
static class NativeCore {
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int AcceptRow(System.IntPtr text,int length);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]
    internal static extern int isla_usage_tail(Microsoft.Win32.SafeHandles.SafeFileHandle stream,AcceptRow accept);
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


partial class Isla {
    System.Windows.Controls.Grid shadowLayer;
    System.Windows.Controls.Border shadowPlate;
    // Only the shell casts a shadow. Changing the waveform should not blur every
    // pixel of the entire playback panel on each frame.
    void UpdateShadowLayer() {
        // On translucent surfaces the media changes the alpha of the shadow.
        bool separate=skin!=2 && baseOpacity==100 && pill.Opacity==1;
        if(separate==(shadowLayer!=null)) return;
        if(separate) { SeparateShadow(); return; }
        var root=(System.Windows.Controls.Grid)pill.Child;
        root.Children.Remove(shadowLayer);
        pill.Effect=shadowLayer.Effect;
        pill.Background=shadowPlate.Background;
        for(int i=shadowLayer.Children.Count-1;i>=1;i--){
            var child=shadowLayer.Children[i];
            shadowLayer.Children.RemoveAt(i);
            root.Children.Insert(0,child);
        }
        System.Windows.Data.BindingOperations.ClearBinding(shadowPlate,System.Windows.Controls.Border.CornerRadiusProperty);
        shadowLayer=null;
        shadowPlate=null;
    }
    void SeparateShadow() {
        var root=(System.Windows.Controls.Grid)pill.Child;
        shadowLayer=new System.Windows.Controls.Grid{Effect=pill.Effect};
        shadowPlate=new System.Windows.Controls.Border{Background=pill.Background};
        shadowPlate.SetBinding(System.Windows.Controls.Border.CornerRadiusProperty,
            new System.Windows.Data.Binding("CornerRadius"){Source=pill});
        pill.Effect=null;
        pill.Background=System.Windows.Media.Brushes.Transparent;
        shadowLayer.Children.Add(shadowPlate);
        foreach(var name in new[]{"earLeft","earRight","rim"}){
            var item=Get<System.Windows.FrameworkElement>(name);
            root.Children.Remove(item);
            shadowLayer.Children.Add(item);
        }
        root.Children.Insert(0,shadowLayer);
    }
}
