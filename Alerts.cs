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
    int? lastPercent;
    bool alerts=true;
    void ResizeIsland() {
        var ease=new BackEase{Amplitude=expanded ? .52 : .32,EasingMode=EasingMode.EaseOut};
        var duration=MotionTime(expanded?355:270);
        Corners();
        if(placement==3) Position();
        ArrangeMinis();
        double width=VerticalSide?48:expanded?606:reading?126:dismiss.IsEnabled?312:hasTrack?228:192;
        double height=VerticalSide?242:expanded?242:reading?34:42;
        OrientIsland();
        if(VerticalSide || moving) duration=TimeSpan.Zero;
        pill.BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(width,duration){EasingFunction=ease});
        pill.BeginAnimation(FrameworkElement.HeightProperty,new DoubleAnimation(height,duration){EasingFunction=ease});
    }
    void HideNotice() {
        dismiss.Stop();
        ResetBadges();
        Get<Grid>("notice").Visibility=Visibility.Collapsed;
        Get<Grid>("header").Visibility=Visibility.Visible;
        ResizeIsland();
    }
    bool Notice(string glyph,string title,string detail,Brush color,bool fromApp=false,ImageSource icon=null,bool preview=false,bool activity=false) {
        if(Quiet || (!fromApp && !activity && !alerts) || !window.IsVisible) return false;
        if(!preview && glyph!="\uE81C") RecordAlert(title,icon);
        if(concealed) return false;
        ResetBadges();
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
        var tint=color as SolidColorBrush;
        if(tint!=null) {
            var c=tint.Color;
            banner.Background=new LinearGradientBrush(Color.FromArgb(30,c.R,c.G,c.B),Colors.Transparent,0);
        }
        if(fromApp && icon!=null) MoveScale(logo,new Point(.5,.5),.7,.7,320);
        if(fromApp) Reveal(Get<TextBlock>("device"),25,5);
        dismiss.Stop(); dismiss.Start();
        ResizeIsland();
        if(Animate)
            banner.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,MotionTime(220)));
        return true;
    }
    static bool LowCrossing(int? previous,int percent) {
        return (previous>20 && percent<=20) || (previous>10 && percent<=10);
    }
    void ResetBadges() {
        foreach(string id in new[]{"batteryBadge","radioBadge"}) {
            var badge=Get<Grid>(id);
            badge.BeginAnimation(UIElement.OpacityProperty,null);
            badge.Visibility=Visibility.Collapsed;
        }
        var wave=Get<System.Windows.Shapes.Ellipse>("radioWave");
        wave.BeginAnimation(UIElement.OpacityProperty,null);
        wave.RenderTransform=Transform.Identity;
        Get<Border>("batteryFill").RenderTransform=Transform.Identity;
    }
    void PowerNotice(bool online,int percent,bool low,bool preview=false) {
        Brush tint=online?Brushes.Aquamarine:percent<=20?Ink("#FF606D"):Brushes.PeachPuff;
        string label=online?"Cargador conectado":low?(percent<=10?"Batería crítica":"Batería baja"):"Usando batería";
        if(!Notice("",label,percent+" %",tint,preview:preview)) return;
        Get<TextBlock>("symbol").Visibility=Visibility.Collapsed;
        var badge=Get<Grid>("batteryBadge");
        badge.Visibility=Visibility.Visible;
        Get<System.Windows.Shapes.Path>("chargeBolt").Visibility=online?Visibility.Visible:Visibility.Collapsed;
        var fill=Get<Border>("batteryFill");
        fill.Background=tint;
        double fraction=percent/100.0;
        var scale=new ScaleTransform(fraction,1);
        fill.RenderTransform=scale;
        if(!Animate) return;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(online?0:1,fraction,MotionTime(750)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        if(low) badge.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,.45,MotionTime(450)){
            AutoReverse=true,RepeatBehavior=new RepeatBehavior(3)});
    }
    void RadioNotice(string name,bool connected,bool preview=false) {
        Brush tint=connected?Ink("#7BC0FF"):Brushes.LightGray;
        if(!Notice("",name,connected?"Conectado":"Desconectado",tint,preview:preview)) return;
        Get<TextBlock>("symbol").Visibility=Visibility.Collapsed;
        Get<Grid>("radioBadge").Visibility=Visibility.Visible;
        Get<System.Windows.Shapes.Ellipse>("radioDisc").Fill=tint;
        Get<System.Windows.Shapes.Path>("radioSlash").Visibility=connected?Visibility.Collapsed:Visibility.Visible;
        var wave=Get<System.Windows.Shapes.Ellipse>("radioWave");
        wave.Stroke=tint;wave.Opacity=0;
        if(!Animate) return;
        var scale=new ScaleTransform();
        wave.RenderTransform=scale;
        var duration=MotionTime(connected?740:520);
        var count=new RepeatBehavior(connected?3:1);
        var ripple=new DoubleAnimation(connected?.72:1,connected?1:.72,duration){RepeatBehavior=count};
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,ripple);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,ripple);
        wave.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,0,duration){RepeatBehavior=count});
    }
    void TestBadges() {
        if(LowCrossing(null,9) || LowCrossing(20,19) || !LowCrossing(21,20) || !LowCrossing(12,9))
            throw new Exception("Umbrales de batería");
        PowerNotice(true,63,false,true);
        if(!Get<Grid>("batteryBadge").IsVisible || !Get<System.Windows.Shapes.Path>("chargeBolt").IsVisible)
            throw new Exception("Indicador de carga");
        PowerNotice(false,10,true,true);
        if(Get<System.Windows.Shapes.Path>("chargeBolt").IsVisible) throw new Exception("Batería sin cargador");
        RadioNotice("Prueba",true,true);
        if(Get<Grid>("batteryBadge").IsVisible || !Get<Grid>("radioBadge").IsVisible) throw new Exception("Cambio de aviso");
        RadioNotice("Prueba",false,true);
        if(!Get<System.Windows.Shapes.Path>("radioSlash").IsVisible) throw new Exception("Desconexión Bluetooth");
        HideNotice();
    }
    void Battery(bool present,Forms.PowerStatus p) {
        if(!present || p.PowerLineStatus==Forms.PowerLineStatus.Unknown) {plugged=null;lastPercent=null;return;}
        bool online=p.PowerLineStatus==Forms.PowerLineStatus.Online;
        int percent=(int)Math.Round(p.BatteryLifePercent*100);
        if(plugged.HasValue && plugged.Value!=online)
            PowerNotice(online,percent,false);
        else if(!online && LowCrossing(lastPercent,percent))
            PowerNotice(false,percent,true);
        plugged=online;lastPercent=percent;
    }
    void WatchBluetooth(string selector) {
        var watcher=DeviceInformation.CreateWatcher(selector,new string[0],DeviceInformationKind.AssociationEndpoint);
        var names=new Dictionary<string,string>();
        bool ready=false;
        watcher.Added+=delegate(DeviceWatcher sender,DeviceInformation device) {
            string id=device.Id, name=String.IsNullOrWhiteSpace(device.Name)?"Bluetooth":device.Name;
            window.Dispatcher.BeginInvoke(new Action(delegate {
                if(ready && !names.ContainsKey(id)) RadioNotice(name,true);
                names[id]=name;
            }));
        };
        watcher.EnumerationCompleted+=delegate {window.Dispatcher.BeginInvoke(new Action(delegate {ready=true;}));};
        watcher.Removed+=delegate(DeviceWatcher sender,DeviceInformationUpdate change) {
            string id=change.Id;
            window.Dispatcher.BeginInvoke(new Action(delegate {
                string name;
                if(ready && names.TryGetValue(id,out name)) RadioNotice(name,false);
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
        Action<string,Action> add=delegate(string label,Action show) {
            var entry=new MenuItem{Header=label};
            entry.Click+=delegate {show();};
            preview.Items.Add(entry);
        };
        add("Videollamada",()=>ActivityNotice("\uE714","Posible videollamada","Cámara y micro",Brushes.Aquamarine));
        add("Archivo copiado",()=>ActivityNotice("\uE8C8","Archivo copiado","Portapapeles",Brushes.Plum));
        add("Cargador conectado",()=>PowerNotice(true,63,false,true));
        add("Usando batería",()=>PowerNotice(false,62,false,true));
        add("Batería baja",()=>PowerNotice(false,15,true,true));
        add("Bluetooth conectado",()=>RadioNotice("Auriculares",true,true));
        add("Bluetooth desconectado",()=>RadioNotice("Auriculares",false,true));
        menu.Opened+=delegate {preview.IsEnabled=alerts && !Quiet;};
        menu.Items.Add(preview);
        window.Closed+=delegate {
            foreach(var watcher in watchers) {
                if(watcher.Status==DeviceWatcherStatus.Started || watcher.Status==DeviceWatcherStatus.EnumerationCompleted) watcher.Stop();
            }
        };
    }
}
