using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Media.Control;

partial class Isla {
#if VISUAL_CHECK
    static readonly string settings=@"HKEY_CURRENT_USER\Software\IslaFixture-"+Guid.NewGuid().ToString("N");
#else
    const string settings = @"HKEY_CURRENT_USER\Software\DDIsland";
#endif
    const string startup = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    int alignment=1, poll;
    bool hasTrack, busy;
    string lastTrack;
    GlobalSystemMediaTransportControlsSessionManager manager;
    DispatcherTimer hoverTimer=new DispatcherTimer();
    void Choice(ContextMenu menu,string key,string title,string[] choices,Action<int> apply,int fallback) {
        int current=(int)(Registry.GetValue(settings,key,fallback) ?? fallback);
        if(current<0 || current>=choices.Length) current=fallback;
        var group=new MenuItem{Header=title};
        choicesMenu[key]=group;
        menu.Items.Add(group);
        for(int i=0;i<choices.Length;i++) {
            int index=i;
            var item=new MenuItem{Header=choices[i],IsChecked=i==current};
            group.Items.Add(item);
            item.Click+=delegate {
                foreach(MenuItem other in group.Items) other.IsChecked=other==item;
                apply(index);
                if(key=="Shape" || key=="Dock") {
                    revealUntil=DateTime.UtcNow.AddSeconds(3);
                    CheckFullscreen();
                }
                Registry.SetValue(settings,key,index);
                if(key=="Dock" || key=="Position" || key=="Scale") SaveDisplay();
            };
        }
        apply(current);
    }
    void Configure(ContextMenu menu) {
        var hover=new MenuItem{Header="Expandir al pasar el cursor",IsCheckable=true,IsChecked=(int)(Registry.GetValue(settings,"Hover",1) ?? 1)==1};
        hover.Click+=delegate { Registry.SetValue(settings,"Hover",hover.IsChecked?1:0); };
        hoverOption=hover;
        menu.Items.Add(hover);
        hoverTimer.Tick+=delegate {
            hoverTimer.Stop();
            if(!prepared && !InlineVolume && !Get<StackPanel>("sideTools").IsMouseOver && !pinned && !reading && hover.IsChecked && !shelfMenu && !menu.IsOpen && !popup.IsOpen && !pill.IsMouseCaptureWithin && !Get<TextBox>("quickNote").IsKeyboardFocused && !Get<TextBox>("city").IsKeyboardFocused && !Get<TextBox>("dayEntry").IsKeyboardFocused && window.IsVisible && expanded!=pill.IsMouseOver) Expand(pill.IsMouseOver);
        };
        Action delay=delegate {
            hoverTimer.Stop();
            hoverTimer.Interval=TimeSpan.FromMilliseconds(pill.IsMouseOver?260:500);
            if(!prepared && !pinned && !reading && hover.IsChecked) hoverTimer.Start();
        };
        pill.MouseEnter+=delegate {delay();};
        pill.MouseLeave+=delegate {delay();};
        popup.Closed+=delegate {delay();}; menu.Closed+=delegate {delay();};
        Choice(menu,"Motion","Animaciones",new[]{"No","Suave","Normal","Rápida"},i=>{motion=i;SideMusic();ScrollSong();},2);
        Choice(menu,"Shape","Diseño",new[]{"Muesca","Cápsula"},SelectShape,0);
        PlacementMenu(menu);
        ConfigureHud(menu);
        SkinMenu(menu);
        Choice(menu,"Position","Posición",new[]{"Izquierda","Centro","Derecha"},i=>{alignment=i; Position();},1);
        Choice(menu,"Scale","Tamaño",new[]{"Pequeño","Normal","Grande"},i=>{
            scaleIndex=i; FitDisplay();Position();
        },1);
        SetupDisplays(menu);
        Choice(menu,"Color","Color",new[]{"Lavanda","Menta","Durazno"},i=>{
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(new[]{"#C5B8FF","#82EFC6","#FFB899"}[i]));
            theme=brush; Accent(brush);Get<Border>("widgetMarker").Background=PanelTint();
        },0);
        var auto=new MenuItem{Header="Iniciar con Windows",IsCheckable=true,IsChecked=Registry.GetValue(startup,"DDIsland",null)!=null};
        auto.Click+=delegate {
            try {
                if(auto.IsChecked) Registry.SetValue(startup,"DDIsland","\""+FormsPath()+"\"");
                else using(var run=Registry.CurrentUser.OpenSubKey(startup.Substring(@"HKEY_CURRENT_USER\".Length),true)) run.DeleteValue("DDIsland",false);
            } catch(Exception e) {auto.IsChecked=!auto.IsChecked; MessageBox.Show(e.Message,"Isla");}
        };
        startupOption=auto;
        menu.Items.Add(auto);
        menu.Items.Add(new Separator());
    }
    string FormsPath() {return System.Reflection.Assembly.GetExecutingAssembly().Location;}
    void Track(bool visible) {
        if(!visible && (hasTrack || albumAccent!=null)) {albumAccent=null;Accent(theme);}
        if(visible==hasTrack) return;
        hasTrack=visible;SideMusic();if(!visible) ResetLyrics();
        Get<DockPanel>("timeline").Visibility=Get<Grid>("track").Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        Get<TextBlock>("idle").Visibility=visible?Visibility.Collapsed:Visibility.Visible;
        if(!visible) {((ImageBrush)window.FindName("cover")).ImageSource=null;SetMini(null);}
        if(!expanded) ResizeIsland();
    }
    static System.Threading.Tasks.Task<T> Read<T>(Windows.Foundation.IAsyncOperation<T> op) {
        var result=new System.Threading.Tasks.TaskCompletionSource<T>();
        op.Completed=(operation,status)=>{
            try {result.TrySetResult(operation.GetResults());}
            catch(Exception ex) {result.TrySetException(ex);}
        };
        return result.Task;
    }
    async void RefreshMedia() {await LoadMedia();}
    async System.Threading.Tasks.Task LoadMedia() {
        if(busy) return;
        busy=true;
        try {
            if(manager==null) manager=await Read(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            var session=Resolve();
            if(active!=session) CancelSeek();
            active=session;
            Get<Button>("outputs").ToolTip=session==null?"Opciones de audio":"Audio · "+SourceName(session);
            var playback=session==null?null:session.GetPlaybackInfo();
            playing=playback!=null && playback.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if(Get<Button>("play").Tag as string!=(playing?"pause":"play")) {
                string icon=playing?"pause":"play";
                Get<Button>("play").Tag=icon;
                IconButton("play",icon);IconButton("sidePlay",icon);
            }
            if(session==null) {Track(false);lastTrack=null;return;}
            var info=await Read(session.TryGetMediaPropertiesAsync());
            if(active!=session) return;
            Track(info!=null);

            if(!hasTrack) {lastTrack=null;return;}
            string id=session.SourceAppUserModelId+"|"+info.Title+"|"+info.Artist;
            if(lastTrack!=id) CancelSeek();
            Timeline(session);
            if(lastTrack==id) return;
            lastTrack=id;ResetLyrics();progressWave.Reset();
            if(expanded) Reveal(Get<Grid>("track"),0,9);
            else if(!VerticalSide) MoveScale(Get<StackPanel>("wave"),new Point(.5,.5),1,.4,320);
            Get<TextBlock>("song").Text=info.Title;ScrollSong();
            Get<TextBlock>("song").ToolTip=info.Title;
            Get<TextBlock>("artist").Text=String.IsNullOrWhiteSpace(info.Artist) || info.Artist=="Unknown Artist"?System.IO.Path.GetFileNameWithoutExtension(SourceName(session)):info.Artist;
            var art=(ImageBrush)window.FindName("cover");
            art.ImageSource=null; SetMini(null); albumAccent=null; Accent(theme);
            if(info.Thumbnail!=null) {
                using(var raw=await Read(info.Thumbnail.OpenReadAsync()))
                using(var reader=new Windows.Storage.Streams.DataReader(raw)) {
                    if(raw.Size>8000000) return;
                    var bytes=new byte[await Read(reader.LoadAsync((uint)raw.Size))];
                    reader.ReadBytes(bytes);
#if RUST_CORE
                    using(var stream=new ImageInput(bytes)) {
#else
                    using(var stream=new MemoryStream(bytes)) {
#endif
                    var bitmap=new BitmapImage();
                    bitmap.BeginInit(); bitmap.CacheOption=BitmapCacheOption.OnLoad;
                    bitmap.DecodePixelWidth=140; bitmap.StreamSource=stream; bitmap.EndInit();
                    if(active==session && lastTrack==id) {
                        art.ImageSource=bitmap;
                        SetMini(bitmap);
                        Palette(bitmap);
                        RevealArt();
                    }
                    }
                }
            }
        } catch(Exception e) {
            System.Diagnostics.Debug.WriteLine(e);
            if(lastTrack==null) Track(false);
        } finally {busy=false;}
    }
}
