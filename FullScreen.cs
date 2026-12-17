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
    bool pinned, smartHide;
    bool FixedOpen {get {return pinned && !reading;}}
    MenuItem pinOption, smartOption;
    IntPtr lastExternal;
    DateTime revealUntil, edgeSince;
    readonly System.Windows.Threading.DispatcherTimer visibilityTimer=new System.Windows.Threading.DispatcherTimer();
    static bool Intersects(Bounds a,Bounds b) {
        return a.left<b.right && a.right>b.left && a.top<b.bottom && a.bottom>b.top;
    }
    Bounds Footprint(Bounds host) {
        // Use the resting size, not the temporary hover or notification animation.
        double scale=(host.right-host.left)/660.0;
        int half=(int)Math.Ceiling((FixedOpen?606:Side?48:reading?126:hasTrack?228:192)*scale/2);
        int center=host.left+(host.right-host.left)/2;

        if(placement==1) center=host.left+half;
        if(placement==2) center=host.right-half;
        int top=host.top+(int)Math.Round(TopInset*scale);
        return new Bounds{left=center-half,right=center+half,top=top,bottom=top+(int)Math.Ceiling((FixedOpen || Side?242:reading?34:42)*scale)};
    }
    bool ExternalBounds(IntPtr own,out Bounds rect,out bool fullscreen) {
        rect=new Bounds();fullscreen=false;
        IntPtr h=GetForegroundWindow();
        if(h==own) h=lastExternal;
        if(h==IntPtr.Zero || h==GetShellWindow() || IsIconic(h) || !IsWindowVisible(h)) return false;
        uint pid; GetWindowThreadProcessId(h,out pid);
        if(pid==ownId || !GetWindowRect(h,out rect)) return false;
        var name=new System.Text.StringBuilder(128);
        GetClassName(h,name,name.Capacity);
        switch(name.ToString()) {
            case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd": return false;
        }
        lastExternal=h;
        if(!Intersects(rect,new Bounds{left=display.Bounds.Left,right=display.Bounds.Right,top=display.Bounds.Top,bottom=display.Bounds.Bottom})) return false;
        const int caption=0x00C00000;
        fullscreen=Covers(rect,display.Bounds) &&
            (!IsZoomed(h) || (GetWindowLong(h,-16)&caption)!=caption);
        return true;
    }
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    void Conceal(bool hide) {
        if(concealed==hide) return;
        concealed=hide;
        if(hide) RestoreSideTools();
        ArrangeMinis();
        hoverTimer.Stop();
        if(dismiss.IsEnabled) HideNotice();
        if(hide) {
            pill.Visibility=Visibility.Hidden;
            if(expanded && !FixedOpen) Expand(false);
            pulse.Stop();volumeHud.Hide();
        } else {
            pill.Visibility=Visibility.Visible;
            Expand(FixedOpen);
        }
    }
    bool ShouldHide(bool full,bool overlap,bool interaction,bool edge,DateTime now) {
        if(full && autoHide) {edgeSince=DateTime.MinValue;return true;}
        if(pinned || !smartHide || !overlap || full) {edgeSince=DateTime.MinValue;return false;}
        if(interaction) revealUntil=now.AddMilliseconds(650);
        if(!edge) edgeSince=DateTime.MinValue;
        else {
            if(edgeSince==DateTime.MinValue) edgeSince=now;
            if((now-edgeSince).TotalMilliseconds>=220) revealUntil=now.AddMilliseconds(1300);
        }
        return now>=revealUntil;
    }
    void CheckFullscreen() {
        if(prepared || !window.IsVisible || popup.IsOpen || shelfMenu || pill.ContextMenu==null || pill.ContextMenu.IsOpen) return;
        if(!autoHide && !smartHide && !gameOption.IsChecked) {Conceal(false);return;}
        var own=new WindowInteropHelper(window).Handle;
        Bounds rect,host;bool full;
        if(!ExternalBounds(own,out rect,out full) || !GetWindowRect(own,out host)) {
            edgeSince=DateTime.MinValue;Conceal(false);return;
        }
        if(gameOption.IsChecked && !pinned && full && ExclusiveGame()) {Conceal(true);return;}
        var footprint=Footprint(host);
        var mouse=Forms.Cursor.Position;
        bool edge=mouse.Y>=host.top && mouse.Y<host.top+6 && mouse.X>=footprint.left && mouse.X<footprint.right;
        if(Side) edge=mouse.Y>=footprint.top && mouse.Y<footprint.bottom && (placement==1?mouse.X>=host.left && mouse.X<host.left+6:mouse.X<host.right && mouse.X>=host.right-6);
        if(placement==3) edge=concealed && mouse.X>=footprint.left && mouse.X<footprint.right && mouse.Y>=footprint.top && mouse.Y<footprint.bottom;
        bool usingIsland=!concealed && (Get<System.Windows.Controls.Canvas>("satellites").IsMouseOver || pill.IsMouseOver || pill.IsMouseCaptureWithin || volumeHud.IsMouseOver);
        Conceal(ShouldHide(full,Intersects(rect,footprint),usingIsland,edge,DateTime.UtcNow));
    }
    void Pin(bool value,bool save=true) {
        pinned=value;
        edgeSince=revealUntil=DateTime.MinValue;
        if(pinned && concealed) Conceal(false);
        pinOption.IsChecked=value;
        if(save) Registry.SetValue(settings,"Pinned",pinned?1:0);
        var button=Get<Button>("pin");
        button.Background=pinned?Ink("#82EFC6"):Ink("#27272C");
        button.Foreground=pinned?System.Windows.Media.Brushes.Black:System.Windows.Media.Brushes.White;
        button.ToolTip=pinned?"Desfijar isla":"Fijar isla abierta";
        System.Windows.Automation.AutomationProperties.SetName(button,(string)button.ToolTip);
        hoverTimer.Stop();
        if(!reading && !concealed && window.IsVisible) Expand(pinned);
    }
    void TestVisibility() {
        var host=new Bounds{left=0,top=0,right=660,bottom=293};
        var other=new Bounds{left=60,top=100,right=600,bottom=600};
        var now=DateTime.UtcNow;
        bool saveSmart=smartHide,saveFull=autoHide;
        smartHide=autoHide=true;
        Pin(false,false);
        if(Intersects(Footprint(host),other)) throw new Exception("Solapamiento compacto");
        Pin(true,false);
        if(!expanded || !Intersects(Footprint(host),other)) throw new Exception("Fijación");
        if(ShouldHide(false,true,false,false,now)) throw new Exception("La ocultación inteligente anuló la chincheta");
        if(!ShouldHide(true,true,false,false,now)) throw new Exception("Pantalla completa independiente");
        Pin(false,false);
        if(!smartHide || !ShouldHide(false,true,false,false,now)) throw new Exception("No se reanudó la ocultación inteligente");
        Conceal(true);
        if(!concealed || pulse.IsEnabled) throw new Exception("Ocultación sin fijar");
        if(!ShouldHide(false,true,false,true,now) || ShouldHide(false,true,false,true,now.AddMilliseconds(300)))
            throw new Exception("Reaparición en el borde");
        Conceal(false);
        if(ShouldHide(false,true,true,false,now.AddSeconds(2)) || !ShouldHide(false,true,false,false,now.AddSeconds(3)))
            throw new Exception("Espera tras interacción");
        if(ShouldHide(false,false,false,false,now) || !ShouldHide(true,true,true,true,now))
            throw new Exception("Pantalla completa");
        Conceal(true);
        Pin(true,false);
        if(concealed || !expanded || !pill.IsVisible) throw new Exception("Fijar desde el panel");
        SetModes(false,true,0,false);
        if(expanded || !pinned) throw new Exception("Pausa de fijación");
        SetModes(false,false,0,false);
        if(!expanded) throw new Exception("Restauración tras lectura");
        Pin(false,false);smartHide=saveSmart;autoHide=saveFull;
        revealUntil=DateTime.MinValue;
    }
    void SetupFullscreen(ContextMenu menu) {
        autoHide=(int)(Registry.GetValue(settings,"AutoHide",1)??1)==1;
        smartHide=Preference("SmartHide");
        pinOption=new MenuItem{Header="Fijar isla abierta",IsCheckable=true};
        pinOption.Click+=delegate {Pin(pinOption.IsChecked);};
        Get<Button>("pin").Click+=delegate {Pin(!pinned);};
        Pin(Preference("Pinned"),false);
        smartOption=new MenuItem{Header="Ocultación inteligente",IsCheckable=true,IsChecked=smartHide};
        smartOption.Click+=delegate {
            smartHide=smartOption.IsChecked;
            Registry.SetValue(settings,"SmartHide",smartHide?1:0);
            visibilityTimer.Interval=TimeSpan.FromMilliseconds(smartHide?125:500);
            CheckFullscreen();
        };
        fullOption=new MenuItem{Header="Ocultar en pantalla completa",IsCheckable=true,IsChecked=autoHide};
        fullOption.Click+=delegate {
            autoHide=fullOption.IsChecked;
            Registry.SetValue(settings,"AutoHide",autoHide?1:0);
            CheckFullscreen();
        };
        menu.Items.Add(pinOption);menu.Items.Add(smartOption);menu.Items.Add(fullOption);
        visibilityTimer.Interval=TimeSpan.FromMilliseconds(smartHide?125:500);
        visibilityTimer.Tick+=delegate {CheckFullscreen();};
        window.Closed+=delegate {visibilityTimer.Stop();};
    }
}
