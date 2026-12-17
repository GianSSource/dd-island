using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Isla {
    readonly DispatcherTimer dismiss=new DispatcherTimer {Interval=TimeSpan.FromSeconds(3)};
    readonly List<DeviceWatcher> watchers=new List<DeviceWatcher>();
    bool? plugged;
    bool alerts=true;
    void ResizeIsland() {
        IEasingFunction ease=expanded?(IEasingFunction)new BackEase{Amplitude=0.36,EasingMode=EasingMode.EaseOut}:new CubicEase{EasingMode=EasingMode.EaseOut};
        var duration=TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?(expanded?330:230):0);
        Corners();
        if(placement==3) Position();
        ArrangeMinis();
        double width=VerticalSide?48:expanded?606:reading?126:dismiss.IsEnabled?312:hasTrack?228:192;
        double height=VerticalSide?242:expanded?242:reading?34:42;
        if(VerticalSide) duration=TimeSpan.Zero;
        pill.BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(width,duration){EasingFunction=ease});
        pill.BeginAnimation(FrameworkElement.HeightProperty,new DoubleAnimation(height,duration){EasingFunction=ease});
    }
    void HideNotice() {
        dismiss.Stop();
        Get<Grid>("notice").Visibility=Visibility.Collapsed;
        Get<Grid>("header").Visibility=Visibility.Visible;
        ResizeIsland();
    }
    void Notice(string glyph,string title,string detail,Brush color,bool fromApp=false,ImageSource icon=null) {
        if(Quiet || (!fromApp && !alerts) || !window.IsVisible) return;
        if(glyph!="\uE81C") RecordAlert(title,icon);
        if(concealed) return;
        showingApp=fromApp;
        var logo=Get<Image>("appIcon");
        logo.Source=icon;
        logo.Visibility=icon==null?Visibility.Collapsed:Visibility.Visible;
        Get<TextBlock>("symbol").Visibility=icon==null?Visibility.Visible:Visibility.Collapsed;
        Get<TextBlock>("symbol").Text=glyph;
        Get<TextBlock>("symbol").Foreground=Get<TextBlock>("status").Foreground=color;
        Get<TextBlock>("device").Text=title;
        Get<TextBlock>("status").Text=detail;
        Get<Grid>("header").Visibility=Visibility.Hidden;
        var banner=Get<Grid>("notice");
        banner.Visibility=Visibility.Visible;
        dismiss.Stop(); dismiss.Start();
        ResizeIsland();
        if(SystemParameters.ClientAreaAnimation)
            banner.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(220)));
    }
    void Battery(bool present,Forms.PowerStatus p) {
        if(!present || p.PowerLineStatus==Forms.PowerLineStatus.Unknown) {plugged=null; return;}
        bool online=p.PowerLineStatus==Forms.PowerLineStatus.Online;
        if(plugged.HasValue && plugged.Value!=online)
            Notice(online?"\uE945":"\uE83F",online?"Cargador conectado":"Usando batería",p.BatteryLifePercent.ToString("P0"),online?Brushes.Aquamarine:Brushes.PeachPuff);
        plugged=online;
    }
    void WatchBluetooth(string selector) {
        var watcher=DeviceInformation.CreateWatcher(selector,new string[0],DeviceInformationKind.AssociationEndpoint);
        var names=new Dictionary<string,string>();
        bool ready=false;
        watcher.Added+=delegate(DeviceWatcher sender,DeviceInformation device) {
            string id=device.Id, name=String.IsNullOrWhiteSpace(device.Name)?"Bluetooth":device.Name;
            window.Dispatcher.BeginInvoke(new Action(delegate {
                if(ready && !names.ContainsKey(id)) Notice("\uE702",name,"Conectado",Brushes.LightSkyBlue);
                names[id]=name;
            }));
        };
        watcher.EnumerationCompleted+=delegate {window.Dispatcher.BeginInvoke(new Action(delegate {ready=true;}));};
        watcher.Removed+=delegate(DeviceWatcher sender,DeviceInformationUpdate change) {
            string id=change.Id;
            window.Dispatcher.BeginInvoke(new Action(delegate {
                string name;
                if(ready && names.TryGetValue(id,out name)) Notice("\uE702",name,"Desconectado",Brushes.LightGray);
                names.Remove(id);
            }));
        };
        watcher.Updated+=delegate {};
        watcher.Start();
        watchers.Add(watcher);
    }
    void StartAlerts() {
        try {WatchBluetooth(BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));}
        catch(Exception e) {System.Diagnostics.Debug.WriteLine(e);}
        try {WatchBluetooth(BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));}
        catch(Exception e) {System.Diagnostics.Debug.WriteLine(e);}
    }
    void AlertMenu(ContextMenu menu) {
        dismiss.Tick+=delegate {HideNotice();};
        alerts=(int)(Registry.GetValue(settings,"Alerts",1)??1)==1;
        var toggle=new MenuItem{Header="Avisos de Bluetooth y batería",IsCheckable=true,IsChecked=alerts};
        toggle.Click+=delegate {
            alerts=toggle.IsChecked;
            if(!alerts && !showingApp) HideNotice();
            Registry.SetValue(settings,"Alerts",alerts?1:0);
        };
        alertOption=toggle;
        menu.Items.Add(toggle);
        var preview=new MenuItem{Header="Probar aviso"};
        preview.Click+=delegate {Notice("\uE702","Vista previa","Bluetooth",Brushes.LightSkyBlue);};
        menu.Opened+=delegate {preview.IsEnabled=alerts;};
        menu.Items.Add(preview);
        window.Closed+=delegate {
            foreach(var watcher in watchers) {
                if(watcher.Status==DeviceWatcherStatus.Started || watcher.Status==DeviceWatcherStatus.EnumerationCompleted) watcher.Stop();
            }
        };
    }
}
