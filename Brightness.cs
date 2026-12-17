using System;
using System.Runtime.InteropServices;
public static class MonitorLight {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Physical {
        public IntPtr handle;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string description;
    }

    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr h,out uint count);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h,uint count,[Out]Physical[] monitors);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint count,Physical[] monitors);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h,out uint low,out uint current,out uint high);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h,uint value);
    public static int Target(int current,int delta,int? absolute) {
        return Math.Max(0,Math.Min(100,absolute??(current+delta)));
    }
    public static int Adjust(IntPtr h,int delta,int? absolute) {
        if(h==IntPtr.Zero) return -1;
        uint count;
        if(!GetNumberOfPhysicalMonitorsFromHMONITOR(h,out count) || count!=1) return -1;
        Physical[] monitors=new Physical[count];
        if(!GetPhysicalMonitorsFromHMONITOR(h,count,monitors)) return -1;
        try {
            uint low,current,high;
            IntPtr device=monitors[0].handle;
            if(!GetMonitorBrightness(device,out low,out current,out high) || high<=low || current<low || current>high) return -1;
            int percent=(int)Math.Round((current-low)*100.0/(high-low));
            int target=Target(percent,delta,absolute);
            if(target==percent) return percent;
            uint raw=low+(uint)Math.Round((high-low)*target/100.0);
            if(!SetMonitorBrightness(device,raw)) return -1;
            return (int)Math.Round((raw-low)*100.0/(high-low));
        } finally {DestroyPhysicalMonitors(count,monitors);}
    }
}

partial class Isla {
    bool lightBusy,showingLight;
    int lightDelta;
    int? lightTarget;
    bool LightVisible {get {return showingLight && (InlineVolume || volumeHud.IsVisible);}}
    async void ChangeLight(int delta,int? absolute=null) {
        if(absolute.HasValue) {lightTarget=absolute;lightDelta=0;}
        else if(lightTarget.HasValue) lightTarget=MonitorLight.Target(lightTarget.Value,delta,null);
        else lightDelta+=delta;
        if(lightBusy) return;
        lightBusy=true;
        try {
            while(lightDelta!=0 || lightTarget.HasValue) {
                int step=lightDelta;
                int? target=lightTarget;
                lightDelta=0;lightTarget=null;
                var monitor=DisplayHandle;
                int level=await System.Threading.Tasks.Task.Run(()=>MonitorLight.Adjust(monitor,step,target));
                if(monitor!=DisplayHandle) continue;
                if(level<0) {
                    lightDelta=0;lightTarget=null;
                    if(!Quiet && !concealed) Notice("\uE706","Brillo no disponible","Revisa DDC/CI",System.Windows.Media.Brushes.Wheat);
                    return;
                }
                if(window.IsVisible && !concealed && !Quiet && hudOption.IsChecked &&
                    (LightVisible || (!sideLevel.IsMouseCaptured && !volumeHud.IsMouseCaptureWithin))) {
                    DrawLevel(level,true);
                    DisplayLevel();
                }
            }
        } finally {lightBusy=false;}
    }
    void LevelWheel(object sender,System.Windows.Input.MouseWheelEventArgs e) {
        if(sideLevel.IsMouseCaptured || volumeHud.IsMouseCaptureWithin) {e.Handled=true;return;}
        int step=Math.Sign(e.Delta);
        if((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift)!=0) {
            ChangeLight(3*step);
        } else {
            double value=audio.Level;
            if(value<0) return;
            value=Clamp(value+2*step,0,100);
            audio.Level=value;
            if(LightVisible) DrawLevel(value);
        }
        e.Handled=true;
    }
}
