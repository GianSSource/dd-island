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
    Border seekArea;
    bool syncing,playing;
    Brush theme,accent;
    double position,length,rate;
    DateTime sampled;
    long origin;
    DispatcherTimer pulse=new DispatcherTimer();
    bool remainingTime;
    readonly DispatcherTimer closeSound=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(260)};
    void SetupSoundFlyout() {
        var flyout=Get<Border>("soundRow");
        var speaker=Get<Button>("mute");
        Action show=delegate {
            closeSound.Stop();
            if(!expanded || flyout.Visibility==Visibility.Visible) return;
            flyout.Visibility=Visibility.Visible;
            if(!saverOption.IsChecked) Reveal(flyout,0,5);
        };
        Action delay=delegate {closeSound.Stop();closeSound.Start();};
        closeSound.Tick+=delegate {
            closeSound.Stop();
            if(!speaker.IsMouseOver && !flyout.IsMouseOver && !volume.IsMouseCaptureWithin &&
               !(volume.IsKeyboardFocused && System.Windows.Input.InputManager.Current.MostRecentInputDevice is System.Windows.Input.KeyboardDevice)) flyout.Visibility=Visibility.Collapsed;
        };
        foreach(FrameworkElement target in new FrameworkElement[]{speaker,flyout}) {
            target.MouseEnter+=delegate {show();};
            target.MouseLeave+=delegate {delay();};
            target.GotKeyboardFocus+=delegate {show();};
            target.LostKeyboardFocus+=delegate {delay();};
            target.MouseWheel+=delegate(object sender,System.Windows.Input.MouseWheelEventArgs e) {
                if(volume.IsEnabled) volume.Value=Clamp(volume.Value+Math.Sign(e.Delta)*2,0,100);
                e.Handled=true;
            };
        }
        speaker.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e) {
            if(e.Key==System.Windows.Input.Key.Up || e.Key==System.Windows.Input.Key.Down) {
                show();volume.Focus();
                if(volume.IsEnabled) volume.Value=Clamp(volume.Value+(e.Key==System.Windows.Input.Key.Up?2:-2),0,100);
                e.Handled=true;
            }
        };
        volume.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e) {
            if(e.Key!=System.Windows.Input.Key.Escape) return;
            speaker.Focus();closeSound.Stop();
            flyout.Visibility=Visibility.Collapsed;e.Handled=true;
        };
        speaker.KeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e) {
            if(e.Key==System.Windows.Input.Key.Escape) {flyout.Visibility=Visibility.Collapsed;e.Handled=true;}
        };
        volume.LostMouseCapture+=delegate {delay();};
        speaker.IsVisibleChanged+=delegate {
            if(!speaker.IsVisible) {closeSound.Stop();flyout.Visibility=Visibility.Collapsed;}
        };
        Get<Button>("durationToggle").Click+=delegate {remainingTime=!remainingTime;Progress();};
    }
    void StyleAudioItems(ItemsControl list) {
        foreach(MenuItem item in list.Items) {
            item.Style=(Style)window.FindResource("AudioItem");
            if(item.HasItems) StyleAudioItems(item);
        }
    }
    void ShowAudioMenu(FrameworkElement target) {
        StyleAudioItems(popup);
        popup.Template=(ControlTemplate)window.FindResource("AudioMenu");
        popup.PlacementTarget=target;
        popup.IsOpen=true;
    }
    bool InControl(object source) {
        var node=source as DependencyObject;
        while(node!=null && node!=pill) {
            if(node==Get<Grid>("widgets") || node==seekArea || node==Get<Border>("soundRow") || node is Slider || node is Button) return true;
            if(!(node is Visual)) break;
            node=VisualTreeHelper.GetParent(node);
        }
        return false;
    }
    void Accent(Brush value) {
        if(albumItem!=null && albumItem.IsChecked && albumAccent!=null) value=albumAccent;
        accent=value;TintMedia();
        UpdateGlow();
        Get<Slider>("seek").Foreground=value;
        Get<Button>("start").Background=Get<TextBlock>("label").Foreground=Get<TextBlock>("power").Foreground=value;
        foreach(Border bar in Get<StackPanel>("wave").Children) bar.Background=value;
    }
    void Palette(BitmapSource bitmap) {
        var pixels=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
        int stride=pixels.PixelWidth*4;
        byte[] data=new byte[stride*pixels.PixelHeight];
        pixels.CopyPixels(data,stride,0);
#if RUST_CORE
        int rgb=NativeCore.isla_palette(data,data.Length);
        if(rgb>=0) albumAccent=new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
#else
        double r=0,g=0,b=0,sum=0;
        for(int i=0;i<data.Length;i+=4) {
            double weight=(1+Math.Max(data[i],Math.Max(data[i+1],data[i+2]))-Math.Min(data[i],Math.Min(data[i+1],data[i+2])))*data[i+3];
            r+=data[i+2]*weight;g+=data[i+1]*weight;b+=data[i]*weight;sum+=weight;
        }
        if(sum>0) albumAccent=new SolidColorBrush(Color.FromRgb((byte)(110+145*r/(255*sum)),(byte)(110+145*g/(255*sum)),(byte)(110+145*b/(255*sum))));
#endif
        Accent(theme);
    }
    string SourceName(Session s) {
        string id=s.SourceAppUserModelId;
        return id.Split('!')[0].Split('_')[0];
    }
    void ListPlayers(ItemsControl list=null) {
        if(list==null) list=popup;
        list.Items.Clear();
        var automatic=new MenuItem{Header="Automático",IsChecked=selected==null};
        automatic.Click+=delegate {SelectPlayer(null);};
        list.Items.Add(automatic);
        if(manager==null) return;
        foreach(var entry in manager.GetSessions()) {
            Session session=entry;
            var item=new MenuItem{Header=SourceName(session),IsChecked=session==selected};
            item.Click+=delegate {SelectPlayer(session);};
            list.Items.Add(item);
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
        CancelSeek(); selected=s; active=null;lastTrack=null;Track(false);RefreshMedia();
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
    bool dragging,keyboardSeek;
    int seekVersion;
    DateTime holdUntil,noticeUntil,previousSample;
    string seekNotice;
    void CancelSeek() {
        seekVersion++;
        dragging=keyboardSeek=false;
        holdUntil=noticeUntil=DateTime.MinValue;
        if(seekArea.IsMouseCaptured) seekArea.ReleaseMouseCapture();
    }
    void Timeline(Session s) {
        if(dragging || keyboardSeek) return;
        var info=s.GetPlaybackInfo();
        var t=s.GetTimelineProperties();
        if(DateTime.UtcNow<holdUntil && (t==null || t.LastUpdatedTime.UtcDateTime<=previousSample)) return;
        holdUntil=DateTime.MinValue;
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
        seekArea.ToolTip=seek.IsEnabled?null:"El reproductor no permite cambiar de posición";
        ToolTipService.SetShowOnDisabled(seek,true);
        seek.Maximum=Math.Max(1,length);
        Progress();
    }
    void Progress() {
        if(!dragging && !keyboardSeek) seek.Value=Math.Min(length,Math.Max(0,position+(DateTime.UtcNow-sampled).TotalSeconds*rate));
        SyncLyrics();
        Get<TextBlock>("elapsed").Text=Stamp(seek.Value);
        Get<TextBlock>("total").Text=DateTime.UtcNow<noticeUntil?seekNotice:length>0?(remainingTime?"−"+Stamp(length-seek.Value):Stamp(length)):"En vivo";
    }
    void PreviewPosition(Point point) {
        var track=seek.Template.FindName("PART_Track",seek) as System.Windows.Controls.Primitives.Track;
        if(track==null || track.ActualWidth<=0) return;
        double thumb=track.Thumb==null?0:track.Thumb.ActualWidth;
        double x=seek.TranslatePoint(point,track).X;
        double value=length*(x-thumb/2)/Math.Max(1,track.ActualWidth-thumb);
        if(!Double.IsNaN(value)) seek.Value=Math.Max(0,Math.Min(length,value));
        Progress();
    }
    async void Seek() {
        if(active==null || !seek.IsEnabled) return;
        int version=++seekVersion;
        previousSample=DateTime.UtcNow;
        position=seek.Value; sampled=previousSample;
        holdUntil=sampled.AddSeconds(4);
        noticeUntil=DateTime.MinValue;
        bool ok=false;
        try {
            ok=await Read(active.TryChangePlaybackPositionAsync(origin+TimeSpan.FromSeconds(position).Ticks));
        } catch(Exception ex) {System.Diagnostics.Debug.WriteLine(ex);}
        if(version!=seekVersion) return;
        if(!ok) holdUntil=DateTime.MinValue;
        if(!ok) {
            seekNotice="No disponible"; noticeUntil=DateTime.UtcNow.AddSeconds(3);
            RefreshMedia();
        }
    }
    void SetupPlayer() {
        seekArea=Get<Border>("seekArea");
        seek=Get<Slider>("seek");volume=Get<Slider>("volume");
        var stampTip=new ToolTip{PlacementTarget=seekArea,Placement=System.Windows.Controls.Primitives.PlacementMode.Relative,
            VerticalOffset=-32,Background=Ink("#262937"),Foreground=Brushes.White,BorderThickness=new Thickness(0)};
        seekArea.MouseMove+=delegate(object sender,System.Windows.Input.MouseEventArgs e) {
            if(!seek.IsEnabled || length<=0) {stampTip.IsOpen=false;return;}
            double x=Clamp(e.GetPosition(seekArea).X,0,seekArea.ActualWidth);
            stampTip.HorizontalOffset=x-24;
            stampTip.Content=Stamp(length*Clamp((x-6)/Math.Max(1,seekArea.ActualWidth-12),0,1));
            stampTip.IsOpen=true;
        };
        seekArea.MouseLeave+=delegate {stampTip.IsOpen=false;};
        seekArea.IsVisibleChanged+=delegate {if(!seekArea.IsVisible) stampTip.IsOpen=false;};
        seekArea.PreviewMouseLeftButtonDown+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e) {
            e.Handled=true;
            if(!seek.IsEnabled) return;
            seek.Focus();
            dragging=seekArea.CaptureMouse();
            if(dragging) PreviewPosition(e.GetPosition(seek));
        };
        seekArea.PreviewMouseMove+=delegate(object sender,System.Windows.Input.MouseEventArgs e) {
            if(dragging) {e.Handled=true; PreviewPosition(e.GetPosition(seek));}
        };
        seekArea.PreviewMouseLeftButtonUp+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e) {
            if(!dragging) return;
            e.Handled=true;
            PreviewPosition(e.GetPosition(seek));
            dragging=false;
            seekArea.ReleaseMouseCapture();
            Seek();
        };
        seekArea.LostMouseCapture+=delegate {dragging=false;};
        seek.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e) {
            switch(e.Key) {
                case System.Windows.Input.Key.Left: case System.Windows.Input.Key.Right:
                case System.Windows.Input.Key.Up: case System.Windows.Input.Key.Down:
                case System.Windows.Input.Key.Home: case System.Windows.Input.Key.End:
                case System.Windows.Input.Key.PageUp: case System.Windows.Input.Key.PageDown:
                    keyboardSeek=true; break;
            }
        };
        seek.SmallChange=5;
        seek.KeyUp+=delegate {if(keyboardSeek) {keyboardSeek=false;Seek();}};
        seek.LostKeyboardFocus+=delegate {keyboardSeek=false;};
        volume.ValueChanged+=delegate {
            if(!syncing) audio.Level=volume.Value;
            Get<TextBlock>("volumeLabel").Text=Math.Round(volume.Value)+"%";
        };
        SetupSoundFlyout();
        popup.Closed+=delegate {popup.ClearValue(Control.TemplateProperty);};
        Get<Button>("outputs").Click+=delegate {
            popup.Items.Clear();
            var players=new MenuItem{Header="Reproductor"};
            var devices=new MenuItem{Header="Salida de audio"};
            try {ListPlayers(players);} catch(Exception) {players.IsEnabled=false;}
            try {audio.Populate(devices);} catch(Exception) {}
            devices.IsEnabled=devices.Items.Count>0;
            popup.Items.Add(players);
            popup.Items.Add(devices);
            var mixer=new MenuItem{Header="Mezclador de volumen…"};
            mixer.Click+=delegate {System.Diagnostics.Process.Start("ms-settings:apps-volume");};
            popup.Items.Add(mixer);
            var settingsItem=new MenuItem{Header="Ajustes de sonido…"};
            settingsItem.Click+=delegate {System.Diagnostics.Process.Start("ms-settings:sound");};
            popup.Items.Add(settingsItem);
            ShowAudioMenu(Get<Button>("outputs"));
        };
        Get<Button>("prev").Click+=delegate {Command(177);};
        Get<Button>("next").Click+=delegate {Command(176);};
        Get<Button>("play").Click+=delegate {Command(179);};
        var bars=Get<StackPanel>("wave").Children;
        for(int i=0;i<6;i++) bars.Add(new Border{Width=2,Height=2,Margin=new Thickness(1,0,1,0),CornerRadius=new CornerRadius(1),VerticalAlignment=VerticalAlignment.Center});
        int frame=0,silent=0;
        var fast=TimeSpan.FromMilliseconds(65);
        var idle=TimeSpan.FromMilliseconds(195);
        pulse.Interval=fast;
        pulse.Tick+=delegate {
            if(!window.IsVisible) return;
            if(frame%15==0) audio.Connect();
            double level=audio.Peak();
            silent=level>0 || expanded?0:Math.Min(15,silent+1);
            // Keep the HUD and device checks on the same 3/15-tick boundaries.
            bool slow=(silent==15 || saverOption.IsChecked) && frame%3==0;
            var interval=slow?idle:fast;
            if(pulse.Interval!=interval) pulse.Interval=interval;
            frame=(frame+(slow?3:1))%60;
            if(!expanded && silent<15) {
                for(int i=bars.Count-1;i>0;i--) ((Border)bars[i]).Height=((Border)bars[i-1]).Height;
                ((Border)bars[0]).Height=2+18*Math.Sqrt(Math.Max(0,level));
            }
            if(frame%3==0) CheckVolumeHud();
            if(!expanded) return;
            if(hasTrack && playing && Animate && !dragging && !keyboardSeek) progressWave.Sample(level);
            if(hasTrack) Progress();
            if((slow || frame%4==0) && !volume.IsMouseCaptureWithin) {
                double v=audio.Level; syncing=true;
                var mute=Get<Button>("mute");
                bool muted=audio.Muted;
                string glyph=muted?"volume-muted":v<50?"volume-1":"volume-2";
                if(!Equals(mute.Tag,glyph)) {
                    mute.Tag=glyph;
                    IconButton("mute",glyph);
                    mute.ToolTip=muted?"Activar sonido":"Silenciar";
                    System.Windows.Automation.AutomationProperties.SetName(mute,mute.ToolTip.ToString());
                }
                volume.IsEnabled=v>=0; volume.Value=Math.Max(0,v);syncing=false;
                Get<TextBlock>("volumeLabel").Text=v<0?"—":Math.Round(v)+"%";
            }
        };
        pulse.Start();
    }
}
