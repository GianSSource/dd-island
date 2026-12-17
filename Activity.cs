using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Isla {
    readonly MenuItem gameOption=new MenuItem(),privacyOption=new MenuItem(),usbOption=new MenuItem(),
        wifiOption=new MenuItem(),copyOption=new MenuItem();
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    static bool ExclusiveGame() {
        int state;
        return SHQueryUserNotificationState(out state)==0 && state==3;
    }
    void ActivityNotice(string glyph,string title,string detail,Brush tint) {
        if(dismiss.IsEnabled && showingApp) return;
        if(Notice(glyph,title,detail,tint,preview:true,activity:true)) {
            MoveScale(Get<TextBlock>("symbol"),new Point(.5,.5),.45,.45,320);
            Reveal(Get<TextBlock>("status"),40,6);
        }
    }
    void CopyActivity(string detail) {
        if(copyOption.IsChecked) ActivityNotice("\uE8C8","Archivo copiado",detail,Brushes.Plum);
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct UsbFilter {public int size,type,reserved;public Guid guid;public char name;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr RegisterDeviceNotification(IntPtr hwnd,ref UsbFilter filter,int flags);
    [DllImport("user32.dll")] static extern bool UnregisterDeviceNotification(IntPtr handle);
    IntPtr usbHandle;
    static readonly Guid usbGuid=new Guid("A5DCBF10-6530-11D2-901F-00C04FB951ED");
    IntPtr UsbMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled) {
        if(message!=0x219 || !usbOption.IsChecked || l==IntPtr.Zero || (w.ToInt64()!=0x8000 && w.ToInt64()!=0x8004)) return IntPtr.Zero;
        if(Marshal.ReadInt32(l)>=28 && Marshal.ReadInt32(l,4)==5 && (Guid)Marshal.PtrToStructure(IntPtr.Add(l,12),typeof(Guid))==usbGuid) {
            bool added=w.ToInt64()==0x8000;
            window.Dispatcher.BeginInvoke(new Action(delegate {
                if(usbOption.IsChecked) ActivityNotice("\uE88E","USB",added?"Conectado":"Desconectado",added?Brushes.Aquamarine:Brushes.LightGray);
            }));
        }
        return IntPtr.Zero;
    }
    static bool WifiUp() {
        foreach(var link in NetworkInterface.GetAllNetworkInterfaces())
            if(link.NetworkInterfaceType==NetworkInterfaceType.Wireless80211 && link.OperationalStatus==OperationalStatus.Up) return true;
        return false;
    }
    // Only compare current activity. Do not persist application identities.
    static HashSet<string> ActiveInputs(string kind) {
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using(var root=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\"+kind)) {
            if(root==null) return result;
            foreach(string name in root.GetSubKeyNames()) using(var key=root.OpenSubKey(name)) {
                if(key==null) continue;
                if(name=="NonPackaged") {
                    foreach(string app in key.GetSubKeyNames()) using(var sub=key.OpenSubKey(app))
                        if(InUse(sub)) result.Add(app);
                } else if(InUse(key)) result.Add(name);
            }
        }
        return result;
    }
    static bool InUse(RegistryKey key) {
        return key!=null && Convert.ToInt64(key.GetValue("LastUsedTimeStart",0L))>0 &&
            Convert.ToInt64(key.GetValue("LastUsedTimeStop",-1L))==0;
    }
    static int InputFlags(HashSet<string> mic,HashSet<string> camera,bool? mute) {
        return (mic.Count>0?1:0)|(camera.Count>0?2:0)|(mute==true?4:0)|(mic.Overlaps(camera)?8:0);
    }
    int inputs=-1;
    bool? wifi;
    bool sampling,activityClosed;
    readonly DispatcherTimer activityPoll=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
    void LayoutActivity() {
        var mark=Get<TextBlock>("activityMark");
        bool visible=privacyOption.IsChecked && inputs>0 && !Quiet;
        mark.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        if(!visible) return;
        mark.Margin=new Thickness(0,0,expanded?100:0,0);
        if(!expanded) Get<TextBlock>("power").Visibility=Visibility.Collapsed;
        bool muted=(inputs&4)!=0, camera=(inputs&2)!=0;
        mark.Text=(camera?"\uE714 ":"")+(muted?"\uE74F":(inputs&1)!=0?"\uE720":"");
        mark.Foreground=muted?Brushes.LightSalmon:Brushes.Aquamarine;
        mark.ToolTip=((inputs&8)!=0?"Posible videollamada · ":"")+(camera?"Cámara activa":"")+(camera && (inputs&5)!=0?" · ":"")+
            (muted?"Micrófono predeterminado silenciado":(inputs&1)!=0?"Micrófono en uso":"");
    }
    void ShowInputs(int next) {
        int old=inputs;inputs=next;
        ModeLayout();
        if(old<0 || old==next) return;
        if(((old^next)&8)!=0)
            ActivityNotice("\uE714","Posible videollamada",(next&8)!=0?"Cámara y micro":"Fin de uso conjunto",Brushes.Aquamarine);
        else if(((old^next)&2)!=0)
            ActivityNotice("\uE714","Cámara",(next&2)!=0?"En uso":"Inactiva",Brushes.Aquamarine);
        else if(((old^next)&4)!=0)
            ActivityNotice("\uE720","Micrófono",(next&4)!=0?"Silenciado":"Sin silencio",Brushes.LightSalmon);
        else ActivityNotice("\uE720","Micrófono",(next&1)!=0?"En uso":"Inactivo",Brushes.LightSkyBlue);
    }
    async void SampleActivity() {
        bool network=wifiOption.IsChecked,privacy=privacyOption.IsChecked;
        if(sampling || activityClosed || (!network && !privacy)) return;
        sampling=true;
        try {
            bool? connected=null;
            int next=-1;
            await System.Threading.Tasks.Task.Run(delegate {
                if(network) try {connected=WifiUp();} catch(NetworkInformationException) {}
                if(privacy) next=InputFlags(ActiveInputs("microphone"),ActiveInputs("webcam"),OutputAudio.MicMuted());
            });
            if(activityClosed) return;
            if(connected.HasValue && wifiOption.IsChecked) {
                if(wifi.HasValue && wifi!=connected) ActivityNotice("\uE701","Wi-Fi",connected.Value?"Conectado":"Desconectado",Brushes.LightSkyBlue);
                wifi=connected;UpdateWifiState();
            }
            if(next>=0 && privacyOption.IsChecked && next!=inputs) ShowInputs(next);
        } catch(Exception ex) {System.Diagnostics.Debug.WriteLine(ex.GetType().Name);}
        finally {sampling=false;}
    }
    void ActivitySetting(MenuItem item,string key,bool fallback) {
        item.IsChecked=(int)(Registry.GetValue(settings,key,fallback?1:0)??0)==1;
        item.Click+=delegate {
            Registry.SetValue(settings,key,item.IsChecked?1:0);
            if(item==privacyOption) {inputs=-1;ModeLayout();}
            if(item==wifiOption) wifi=null;
            if(item==gameOption) CheckFullscreen();
            SampleActivity();
        };
    }
    void SetupActivity() {
        ActivitySetting(gameOption,"ExclusiveGames",true);
        ActivitySetting(privacyOption,"InputIndicators",false);
        ActivitySetting(usbOption,"UsbEvents",true);
        ActivitySetting(wifiOption,"WifiEvents",true);
        ActivitySetting(copyOption,"ShelfFeedback",true);
        window.SourceInitialized+=delegate {
            var handle=new WindowInteropHelper(window).Handle;
            HwndSource.FromHwnd(handle).AddHook(UsbMessage);
            var filter=new UsbFilter{size=Marshal.SizeOf(typeof(UsbFilter)),type=5,guid=usbGuid};
            usbHandle=RegisterDeviceNotification(handle,ref filter,0);
            if(usbHandle==IntPtr.Zero) usbOption.IsEnabled=false;
        };
        activityPoll.Tick+=delegate {SampleActivity();};
        window.Loaded+=delegate {activityPoll.Start();SampleActivity();};
        window.Closing+=delegate {
            activityClosed=true;activityPoll.Stop();
            if(usbHandle!=IntPtr.Zero) UnregisterDeviceNotification(usbHandle);
        };
    }
    TextBlock wifiState;
    void UpdateWifiState() {
        if(wifiState!=null) wifiState.Text=!wifiOption.IsChecked?"Avisos desactivados":wifi==true?"Conectado":wifi==false?"Sin conexión Wi-Fi":"Consultando…";
    }
    void TestActivity() {
        bool wasOpen=expanded;
        privacyOption.IsChecked=true;
        inputs=11;Expand(false);
        if(Get<TextBlock>("activityMark").Visibility!=Visibility.Visible || Get<TextBlock>("power").Visibility!=Visibility.Collapsed)
            throw new Exception("Indicador compacto");
        inputs=-1;privacyOption.IsChecked=false;Expand(wasOpen);
        var a=new HashSet<string>{"A"};
        if(InputFlags(a,a,false)!=11 || InputFlags(a,new HashSet<string>{"B"},true)!=7)
            throw new Exception("Detección de llamada");
        ActivityNotice("\uE701","Wi-Fi","Prueba",Brushes.LightSkyBlue);
        if(!dismiss.IsEnabled || Get<TextBlock>("device").Text!="Wi-Fi") throw new Exception("Aviso de actividad");
        HideNotice();
    }
}
