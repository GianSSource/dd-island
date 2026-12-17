using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

partial class Isla {
    OutputAudio audio=new OutputAudio();
    ContextMenu popup=new ContextMenu();
    Session selected,active;
    Slider seek,volume;
    bool syncing,playing;
    Brush theme,accent;
    double position,length,rate;
    DateTime sampled;
    long origin;
    DispatcherTimer pulse=new DispatcherTimer();
    bool InControl(object source) {
        var node=source as DependencyObject;
        while(node!=null && node!=pill) {
            if(node is Slider || node is Button) return true;
            if(!(node is Visual)) break;
            node=VisualTreeHelper.GetParent(node);
        }
        return false;
    }
    void Accent(Brush value) {
        accent=value;
        Get<Button>("start").Background=Get<TextBlock>("label").Foreground=Get<TextBlock>("power").Foreground=value;
        foreach(Border bar in Get<StackPanel>("wave").Children) bar.Background=value;
    }
    void Palette(BitmapSource bitmap) {
        var pixels=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
        int stride=pixels.PixelWidth*4;
        byte[] data=new byte[stride*pixels.PixelHeight];
        pixels.CopyPixels(data,stride,0);
        double r=0,g=0,b=0,sum=0;
        for(int i=0;i<data.Length;i+=4) {
            double weight=(1+Math.Max(data[i],Math.Max(data[i+1],data[i+2]))-Math.Min(data[i],Math.Min(data[i+1],data[i+2])))*data[i+3];
            r+=data[i+2]*weight;g+=data[i+1]*weight;b+=data[i]*weight;sum+=weight;
        }
        if(sum>0) Accent(new SolidColorBrush(Color.FromRgb((byte)(110+145*r/(255*sum)),(byte)(110+145*g/(255*sum)),(byte)(110+145*b/(255*sum)))));
    }
    string SourceName(Session s) {
        string id=s.SourceAppUserModelId;
        return id.Split('!')[0].Split('_')[0];
    }
    void ListPlayers() {
        popup.Items.Clear();
        var automatic=new MenuItem{Header="Automático",IsChecked=selected==null};
        automatic.Click+=delegate {SelectPlayer(null);};
        popup.Items.Add(automatic);
        if(manager==null) return;
        foreach(var entry in manager.GetSessions()) {
            Session session=entry;
            var item=new MenuItem{Header=SourceName(session),IsChecked=session==selected};
            item.Click+=delegate {SelectPlayer(session);};
            popup.Items.Add(item);
            LabelSession(session,item);
        }
    }
    async void LabelSession(Session session,MenuItem item) {
        try {
            var info=await Read(session.TryGetMediaPropertiesAsync());
            if(info!=null && info.Title.Length>0) item.Header=SourceName(session)+" · "+info.Title.Substring(0,Math.Min(48,info.Title.Length));
        } catch(Exception) {}
    }
    void SelectPlayer(Session s) {
        selected=s; active=null;lastTrack=null;Track(false);RefreshMedia();
    }
    Session Resolve() {
        if(selected!=null) {
            foreach(var s in manager.GetSessions()) if(s==selected) return selected;
            selected=null;
        }
        return manager.GetCurrentSession();
    }
    async void Command(int key) {
        try {
            var s=manager==null?null:Resolve();
            if(s==null || selected==null && s.GetPlaybackInfo()==null) {
                keybd_event((byte)key,0,0,UIntPtr.Zero); keybd_event((byte)key,0,2,UIntPtr.Zero);return;
            }
            bool ok=await Read(key==177?s.TrySkipPreviousAsync():key==176?s.TrySkipNextAsync():s.TryTogglePlayPauseAsync());
            if(!ok && selected==null && s==manager.GetCurrentSession()) {
                keybd_event((byte)key,0,0,UIntPtr.Zero);keybd_event((byte)key,0,2,UIntPtr.Zero);
            }
            RefreshMedia();
        } catch(Exception) {RefreshMedia();}
    }
    string Stamp(double seconds) {
        var t=TimeSpan.FromSeconds(Math.Max(0,seconds));
        return t.ToString(t.TotalHours>=1?@"h\:mm\:ss":@"mm\:ss");
    }
    void Timeline(Session s) {
        var info=s.GetPlaybackInfo();
        var t=s.GetTimelineProperties();
        if(t==null || info==null) {
            length=0; seek.IsEnabled=false; Get<TextBlock>("total").Text="—"; Progress(); return;
        }
        origin=t.StartTime.Ticks;
        length=(t.EndTime-t.StartTime).TotalSeconds;
        if(length<=0 || length>864000) length=0;
        rate=playing?(info.PlaybackRate??1):0;
        position=(t.Position-t.StartTime).TotalSeconds;
        sampled=t.LastUpdatedTime.UtcDateTime;
        if(sampled.Year<2000) sampled=DateTime.UtcNow;
        seek.IsEnabled=length>0 && info.Controls.IsPlaybackPositionEnabled;
        seek.Maximum=Math.Max(1,length);
        Get<TextBlock>("total").Text=length>0?Stamp(length):"En vivo";
        Progress();
    }
    void Progress() {
        if(!seek.IsMouseCaptureWithin) seek.Value=Math.Min(length,Math.Max(0,position+(DateTime.UtcNow-sampled).TotalSeconds*rate));
        Get<TextBlock>("elapsed").Text=Stamp(seek.Value);
    }
    async void Seek() {
        if(active==null || !seek.IsEnabled) return;
        try {
            position=seek.Value;sampled=DateTime.UtcNow;
            await Read(active.TryChangePlaybackPositionAsync(origin+TimeSpan.FromSeconds(position).Ticks));
        } catch(Exception) {}
        RefreshMedia();
    }
    void SetupPlayer() {
        seek=Get<Slider>("seek");volume=Get<Slider>("volume");
        seek.AddHandler(UIElement.MouseLeftButtonUpEvent,new System.Windows.Input.MouseButtonEventHandler(delegate {Seek();}),true);
        seek.KeyUp+=delegate {Seek();};
        volume.ValueChanged+=delegate {
            if(!syncing) audio.Level=volume.Value;
            Get<TextBlock>("percent").Text=Math.Round(volume.Value)+"%";
        };
        Get<Button>("players").Click+=delegate {
            try {ListPlayers();} catch(Exception) {selected=null;}
            popup.PlacementTarget=Get<Button>("players");popup.IsOpen=true;
        };
        Get<Button>("outputs").Click+=delegate {
            popup.Items.Clear();
            try {audio.Populate(popup);} catch(Exception) {}
            var settingsItem=new MenuItem{Header="Ajustes de sonido…"};
            settingsItem.Click+=delegate {System.Diagnostics.Process.Start("ms-settings:sound");};
            popup.Items.Add(settingsItem);
            popup.PlacementTarget=Get<Button>("outputs");popup.IsOpen=true;
        };
        Get<Button>("prev").Click+=delegate {Command(177);};
        Get<Button>("next").Click+=delegate {Command(176);};
        Get<Button>("play").Click+=delegate {Command(179);};
        var bars=Get<StackPanel>("wave").Children;
        for(int i=0;i<6;i++) bars.Add(new Border{Width=2,Height=2,Margin=new Thickness(1,0,1,0),CornerRadius=new CornerRadius(1),VerticalAlignment=VerticalAlignment.Center});
        int frame=0;
        pulse.Interval=TimeSpan.FromMilliseconds(65);
        pulse.Tick+=delegate {
            if(!window.IsVisible) return;
            if(frame++%15==0) audio.Connect();
            double level=audio.Peak();
            for(int i=bars.Count-1;i>0;i--) ((Border)bars[i]).Height=((Border)bars[i-1]).Height;
            ((Border)bars[0]).Height=2+18*Math.Sqrt(Math.Max(0,level));
            if(!expanded) return;
            if(hasTrack) Progress();
            if(frame%4==0 && !volume.IsMouseCaptureWithin) {
                double v=audio.Level; syncing=true;
                volume.IsEnabled=v>=0; volume.Value=Math.Max(0,v);syncing=false;
                Get<TextBlock>("percent").Text=v<0?"—":Math.Round(v)+"%";
            }
        };
        pulse.Start();
    }
}
