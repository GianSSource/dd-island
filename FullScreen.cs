using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Isla {
    bool autoHide, concealed;
    MenuItem fullOption;
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds {public int left,top,right,bottom;}
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int max);
    readonly int ownId=System.Diagnostics.Process.GetCurrentProcess().Id;
    static bool Covers(Bounds r,System.Drawing.Rectangle screen) {
        return r.left<=screen.Left+1 && r.top<=screen.Top+1 && r.right>=screen.Right-1 && r.bottom>=screen.Bottom-1;
    }
    bool InFullScreen() {
        IntPtr h=GetForegroundWindow();
        if(h==IntPtr.Zero || h==GetShellWindow() || IsIconic(h)) return false;
        uint pid; GetWindowThreadProcessId(h,out pid);
        if(pid==ownId) return false;
        Bounds rect;
        if(!GetWindowRect(h,out rect) || !Covers(rect,Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).Bounds)) return false;
        var name=new System.Text.StringBuilder(128);
        GetClassName(h,name,name.Capacity);
        switch(name.ToString()) {
            case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd": return false;
        }
        const int caption=0x00C00000;
        return !IsZoomed(h) || (GetWindowLong(h,-16)&caption)!=caption;
    }
    void Conceal(bool hide) {
        if(concealed==hide) return;
        concealed=hide;
        hoverTimer.Stop();
        if(dismiss.IsEnabled) HideNotice();
        if(expanded) Expand(false);
        pill.Visibility=hide?Visibility.Hidden:Visibility.Visible;
        if(hide) {pulse.Stop();volumeHud.Hide();}
        else if(!reading) pulse.Start();
    }
    void CheckFullscreen() {
        if(window.IsVisible && !popup.IsOpen && !pill.ContextMenu.IsOpen) Conceal(autoHide && InFullScreen());
    }
    void SetupFullscreen(ContextMenu menu) {
        autoHide=(int)(Registry.GetValue(settings,"AutoHide",1)??1)==1;
        fullOption=new MenuItem{Header="Ocultar en pantalla completa",IsCheckable=true,IsChecked=autoHide};
        fullOption.Click+=delegate {
            autoHide=fullOption.IsChecked;
            Registry.SetValue(settings,"AutoHide",autoHide?1:0);
            if(!autoHide) Conceal(false);
        };
        menu.Items.Add(fullOption);
    }
}
