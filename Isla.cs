using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

partial class Isla {
    Window window;
    Border pill;
    StackPanel panel;
    Forms.NotifyIcon tray;
    bool expanded, running;
    int duration = 1500;
    double remaining = 1500;
    DateTime end;
    DispatcherTimer tick = new DispatcherTimer();
    [DllImport("user32.dll")]
    static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

    T Get<T>(string name) where T:FrameworkElement {
        return (T)window.FindName(name);
    }
    void Media(string name, byte key) {
        Get<Button>(name).Click += delegate {
            keybd_event(key,0,0,UIntPtr.Zero);
            keybd_event(key,0,2,UIntPtr.Zero);
        };
    }
    void Expand(bool open) {
        bool changed=expanded!=open;
        expanded=open;
        ModeLayout();
        ResizeIsland();
        if(changed) {
            panel.Visibility=Visibility.Visible;
            panel.IsHitTestVisible=open;
            if(open) RevealControls();
            var fade=new DoubleAnimation(open?1:0,MotionTime(open?190:105));
            fade.Completed+=delegate {if(!expanded) panel.Visibility=Visibility.Collapsed;};
            panel.BeginAnimation(UIElement.OpacityProperty,fade);
        }
        Update();
    }
    void Update() {
        if(lastDate!=DateTime.Today) {lastDate=DateTime.Today;DrawWeek(lastDate);}
        if (running) {
            remaining = Math.Max(0,(end-DateTime.UtcNow).TotalSeconds);
            if (remaining==0) {
                running=false;
                if(!Quiet) System.Media.SystemSounds.Exclamation.Play();
                if (!concealed && !Quiet && window.IsVisible) {Widget(2);Expand(true);}
                if (!concealed && !Quiet && tray!=null) tray.ShowBalloonTip(5000,"Isla","Terminaste los "+(duration/60)+" minutos. Tómate un descanso.",Forms.ToolTipIcon.Info);
            }
        }
        int seconds=(int)Math.Ceiling(remaining);
        string timer=String.Format("{0:00}:{1:00}",seconds/60,seconds%60);
        Get<TextBlock>("time").Text=timer;
        Get<Button>("minutes").IsEnabled=!running;
        Get<TextBlock>("miniTime").Text=timer;
        ArrangeMinis();
        Get<Button>("start").Content=running?"Pausar":remaining==0?"Otra vez":remaining<duration?"Continuar":"Iniciar";
        Get<TextBlock>("clock").Text=(!reading && !expanded && !MiniTimer && remaining<duration)?timer:DateTime.Now.ToString("HH:mm");
        Get<System.Windows.Shapes.Ellipse>("dot").Fill=running?System.Windows.Media.Brushes.Plum:System.Windows.Media.Brushes.MediumSpringGreen;
        var p=Forms.SystemInformation.PowerStatus;
        bool battery=(p.BatteryChargeStatus & Forms.BatteryChargeStatus.NoSystemBattery)==0 && p.BatteryLifePercent>=0 && p.BatteryLifePercent<=1;
        Battery(battery,p);
        if(CompactUsage(battery)) return;
        Get<TextBlock>("power").Text=battery?((p.PowerLineStatus==Forms.PowerLineStatus.Online?"⚡ ":"")+p.BatteryLifePercent.ToString("P0")):DateTime.Now.ToString("dd/MM");
    }
    void ToggleTimer() {
        if(lastDate!=DateTime.Today) {lastDate=DateTime.Today;DrawWeek(lastDate);}
        if (running) { Update(); running=false; }
        else {
            if (remaining<=0) remaining=duration;
            end=DateTime.UtcNow.AddSeconds(remaining);
            running=true;
        }
        Update();
    }
    void Show() { revealUntil=DateTime.UtcNow.AddSeconds(2); Conceal(false); Position(); window.Show(); Expand(FixedOpen); }
    void Init() {
#if RUST_CORE
        window=(Window)Application.LoadComponent(new Uri("/Isla.xaml",UriKind.Relative));
#else
        using(var stream=typeof(Isla).Assembly.GetManifestResourceStream("Isla.xaml"))
            window=(Window)XamlReader.Load(stream);
#endif
        pill=Get<Border>("pill");
#if RUST_CORE
        SeparateShadow();
#endif
        panel=Get<StackPanel>("panel");
        window.PreviewMouseDown+=PressFeedback;
        pill.MouseLeftButtonUp += delegate(object sender,System.Windows.Input.MouseButtonEventArgs e) {
            if(!e.Handled && !InControl(e.OriginalSource)) { hoverTimer.Stop(); if(!FixedOpen) Expand(!expanded); }
        };
        window.Deactivated += delegate { if(!FixedOpen && expanded && !popup.IsOpen && !shelfMenu) Expand(false); };
        Get<Button>("start").Click += delegate { ToggleTimer(); };
        Get<Button>("reset").Click += delegate { running=false; remaining=duration; Update(); };
        Media("mute",173); SetupPlayer(); InitWidgets(); InitPlacement();SetupVisuals();
        Update();
    }
    int Run(bool test) {
        var app=new Application();
        Init();
        if(test) {
            Configure(new ContextMenu()); Expand(true); ToggleTimer(); ToggleTimer();
            window.Measure(new Size(660,293));
            window.Arrange(new Rect(0,0,660,293));
            StartAlerts();
            Track(true);
            if(!(window.FindName("cover") is System.Windows.Media.ImageBrush)) return 3;
            var timeout=new DispatcherTimer {Interval=TimeSpan.FromSeconds(14)};
            timeout.Tick+=delegate {app.Shutdown(4);};
            timeout.Start();
            window.Dispatcher.BeginInvoke(new Action(async delegate {
                try {
                    TestNotifications();
                    AlertMenu(new ContextMenu());
                    alerts=true; window.Opacity=0; window.Show();
                    TestModes();
                    await TestMotion();
                    TestBadges();
                    TestActivity();
                    TestPanel();
                    TestWidgets();
                    TestPremium();
                    TestUsage();TestHub();TestProductivity();
                    if(Environment.GetEnvironmentVariable("ISLA_TEST_TINT")=="1") await TestTint();
                    AppBanner("Mensajes","Texto de prueba",1,false);
                    if(Get<TextBlock>("status").Text!="Nuevo aviso") throw new Exception("Error de privacidad");
                    await PreviewApp();
                    string exampleSource=Get<TextBlock>("device").Text;
                    bool logoLoaded=Get<Image>("appIcon").Source!=null;
                    if(logoLoaded && (!Get<Image>("appIcon").IsVisible || Get<TextBlock>("symbol").IsVisible)) throw new Exception("Icono de aplicación oculto");
                    await System.Threading.Tasks.Task.Delay(350);
                    if(!dismiss.IsEnabled || !Get<Grid>("notice").IsVisible) throw new Exception("Aviso no visible");
                    await System.Threading.Tasks.Task.Delay(3000);
                    if(dismiss.IsEnabled || !Get<Grid>("header").IsVisible) throw new Exception("El aviso no terminó");
                    AppBanner("Aplicaciones",null,2,false);
                    if(Get<Image>("appIcon").IsVisible || !Get<TextBlock>("symbol").IsVisible) throw new Exception("Icono anterior retenido");
                    HideNotice();
                    if(Environment.GetEnvironmentVariable("ISLA_TEST_BRIDGE")=="1") {
                        webToggle=new MenuItem{IsChecked=true};
                        ListenWeb();
                        for(int i=0;i<60 && lastSource!="example.org";i++) await System.Threading.Tasks.Task.Delay(100);
                        if(lastSource!="example.org") throw new Exception("No llegó la prueba web");
                        webToggle.IsChecked=false;
                        if(webPipe!=null) webPipe.Dispose();
                    }
                    var media=await Read(Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
                    media.GetCurrentSession(); manager=media; ListPlayers(); audio.Connect(); var devices=new ContextMenu(); audio.Populate(devices); audio.Peak();
                    if(Get<StackPanel>("wave").Children.Count!=6) throw new Exception("Medidor ausente");
                    if(devices.Items.Count==0) throw new Exception("No hay salidas");
                    foreach(var candidate in manager.GetSessions()) {
                        selected=candidate;
                        if(Resolve()!=candidate) throw new Exception("Selección inestable");
                    }
                    selected=null;
                    var session=Resolve();
                    if(session!=null) { Timeline(session); await LoadMedia(); if(!hasTrack || lastTrack==null || Get<TextBlock>("song").Text.Length==0) throw new Exception("Faltan metadatos"); }
                    if(session!=null && seek.IsEnabled && length>20) {
                        pill.BeginAnimation(FrameworkElement.WidthProperty,null);
                        pill.BeginAnimation(FrameworkElement.HeightProperty,null);
                        pill.Width=606; pill.Height=242;
                        window.Measure(new Size(660,293)); window.Arrange(new Rect(0,0,660,293)); window.UpdateLayout();
                        seek.Measure(new Size(224,24)); seek.Arrange(new Rect(0,0,224,24)); seek.UpdateLayout();
                        dragging=true;
                        PreviewPosition(new Point(seek.ActualWidth/2,8));
                        Timeline(session); Progress();
                        if(Math.Abs(seek.Value-length/2)>1) throw new Exception("Error en clic central "+seek.Value+" ancho "+seek.ActualWidth);
                        PreviewPosition(new Point(0,8));
                        if(seek.Value>1) throw new Exception("Error al retroceder");
                        PreviewPosition(new Point(seek.ActualWidth,8));
                        if(seek.Value<length-1) throw new Exception("Error al avanzar");
                        dragging=false;
                        Timeline(session);
                    }
                    System.IO.File.WriteAllText("isla-test.log","Salidas: "+devices.Items.Count+" Sesiones: "+(popup.Items.Count-1)+" Avance: "+seek.IsEnabled+" Icono: "+exampleSource+" "+logoLoaded+" Permiso: "+PermissionStatus()+" Bluetooth: "+watchers.FindAll(w=>w.Status==Windows.Devices.Enumeration.DeviceWatcherStatus.EnumerationCompleted).Count); if(audio.Level<0) throw new Exception("Audio no disponible");
                    app.Shutdown(!running && remaining>0 && expanded ? 0 : 1);
                } catch(Exception e) {System.IO.File.WriteAllText("test-error.txt",e.ToString()); app.Shutdown(5);}
            }));
            return app.Run();
        }
        var menu=new ContextMenu();
        SetupModes(menu);
        Configure(menu);
        if(String.IsNullOrEmpty(preferredDisplay)) SaveDisplay();
        SetupFullscreen(menu);
        AlertMenu(menu);
        NotificationMenu(menu);
        SetupActivity();
        SetupProfiles(menu);
        SetupPanel(menu);
        StartAlerts();
        var hide=new MenuItem{Header="Ocultar en la bandeja"};
        hide.Click+=delegate {window.Hide();};
        var quit=new MenuItem{Header="Salir"};
        quit.Click+=delegate {window.Close();};
        menu.Items.Add(hide); menu.Items.Add(quit); pill.ContextMenu=menu;
        using(var iconStream=typeof(Isla).Assembly.GetManifestResourceStream("Isla.ico"))
        using(var icon=new System.Drawing.Icon(iconStream,Forms.SystemInformation.SmallIconSize))
        using(var stop=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
            @"Local\DDIsland.Stop."+ownId))
        using(tray=new Forms.NotifyIcon()) {
            app.ShutdownMode=ShutdownMode.OnMainWindowClose;
            app.MainWindow=window;
            window.Closing+=delegate {tray.Visible=false;};
            app.Exit+=delegate {tray.Visible=false;};
            tray.Icon=icon;
            tray.Text="Isla · Clic para mostrar";
            tray.ContextMenu=new Forms.ContextMenu();
            tray.ContextMenu.MenuItems.Add("Panel de Isla",delegate {OpenPanel(0);});
            tray.ContextMenu.MenuItems.Add("Productividad",delegate {OpenPanel(5);});
            tray.ContextMenu.MenuItems.Add("Historial",delegate {OpenPanel(4);});
            tray.ContextMenu.MenuItems.Add("Mostrar",delegate {Show();});
            tray.ContextMenu.MenuItems.Add("Salir",delegate {window.Close();});
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left) Show();};
            tray.Visible=true;
            tick.Interval=TimeSpan.FromMilliseconds(500);
            tick.Tick+=delegate {
                CheckQuietTime();
                ++poll;
                if(running || poll%10==0 || DateTime.Now.Second==0) Update();
                if(poll%4==0 && !concealed && (!reading || expanded)) RefreshMedia();
            };
            tick.Start();visibilityTimer.Start();
            SystemParameters.StaticPropertyChanged+=delegate {window.Dispatcher.BeginInvoke(new Action(Position));};
#if RUST_CORE
            string readyName=Environment.GetEnvironmentVariable("DD_ISLAND_READY");
            if(readyName!=null && readyName.StartsWith(@"Local\DDIsland.Ready.",StringComparison.Ordinal)) {
                Environment.SetEnvironmentVariable("DD_ISLAND_READY",null);
                window.ContentRendered+=delegate {
                    System.Threading.EventWaitHandle ready;
                    if(System.Threading.EventWaitHandle.TryOpenExisting(readyName,out ready))
                        using(ready) ready.Set();
                };
            }
#endif
            Show();
#if RUST_CORE
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--expand")>=0) Expand(true);
#endif
            window.Dispatcher.BeginInvoke(new Action(RefreshMedia));
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--panel")>=0) window.Dispatcher.BeginInvoke(new Action(delegate {OpenPanel(0);}));
            var listener=System.Threading.ThreadPool.RegisterWaitForSingleObject(stop,delegate(object state,bool timedOut) {
                window.Dispatcher.BeginInvoke(new Action(window.Close));
            },null,System.Threading.Timeout.Infinite,true);
            try {return app.Run(window);}
            finally {
                listener.Unregister(null);
                tray.Visible=false;
            }
        }
    }
    [STAThread] static int Main(string[] args) {
#if RUST_CORE
        if(Array.IndexOf(args,"--wpf-auto")<0)
            System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
#endif
#if VISUAL_CHECK
        return new Isla().VisualCheck(args[0]);
#else
#if RUST_CORE
        if(!System.IO.File.Exists(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"isla_core.dll"))){
            MessageBox.Show("Coloca isla_core.dll junto al ejecutable de Isla.","Isla");return 3;
        }
#endif
        bool test=args.Length>0 && args[0]=="--test";
        bool first;
        using(var mutex=new System.Threading.Mutex(true,"IslaDesktopGian"+(test?"Test":""),out first)) {
            if(!first) return 0;
#if RUST_CORE
            using(var lab=new System.Threading.Mutex(true,@"Local\DDIslandRustLab04",out first)){
            if(!first) return 0;
#endif
            try {return new Isla().Run(test);}
            catch(Exception ex) {
                if(test) System.IO.File.WriteAllText("test-error.txt",ex.ToString());
                else MessageBox.Show(ex.Message,"Isla");
                return 2;
            }
#if RUST_CORE
            finally {NativeCore.isla_audio(5,0);NativeCore.isla_release_stats();}
            }
#endif
        }
#endif
    }
}
