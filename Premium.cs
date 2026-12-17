using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Web.Script.Serialization;

partial class Isla {
    readonly List<KeyValuePair<double,string>> lines=new List<KeyValuePair<double,string>>();
    int lyricVersion, lineIndex=-2;
    void ResetLyrics() {
        Get<TextBlock>("lyric").ToolTip=null;
        lyricVersion++;lines.Clear();lineIndex=-2;
        Get<TextBlock>("lyric").Text=hasTrack?"Busca la letra sincronizada de esta canción":"Sin reproducción";
        Get<TextBlock>("nextLine").Text=hasTrack?"Se enviarán título y artista":"";
        Get<Button>("findLyrics").IsEnabled=hasTrack;
    }
    void ParseLyrics(string lrc) {
        lines.Clear();lineIndex=-2;
        var tag=new Regex(@"\[(\d{1,3}):(\d\d)(?:[.:](\d{1,3}))?\]");
        foreach(string row in lrc.Split('\n')) {
            string words=tag.Replace(row,"").Trim();
            foreach(Match m in tag.Matches(row)) {
                double seconds=int.Parse(m.Groups[1].Value)*60+int.Parse(m.Groups[2].Value)+int.Parse(m.Groups[3].Value.PadRight(3,'0'))/1000.0;
                lines.Add(new KeyValuePair<double,string>(seconds,words));
            }
        }
        lines.Sort((a,b)=>a.Key.CompareTo(b.Key));
    }
    void SyncLyrics() {
        if(lines.Count==0) return;
        int lo=0,hi=lines.Count;
        while(lo<hi) {
            int mid=(lo+hi)/2;
            if(lines[mid].Key<=seek.Value) lo=mid+1; else hi=mid;
        }
        if(lineIndex==lo) return;
        lineIndex=lo;
        var current=Get<TextBlock>("lyric");
        current.Text=lo==0 || lines[lo-1].Value==""?"♫":lines[lo-1].Value;
        current.ToolTip=current.Text;
        Get<TextBlock>("nextLine").Text=lo<lines.Count?lines[lo].Value:"";
        if(current.IsVisible) Reveal(current,0,5);
    }
    async void FindLyrics() {
        int version=++lyricVersion;
        string song=Get<TextBlock>("song").Text,artist=Get<TextBlock>("artist").Text;
        var button=Get<Button>("findLyrics");
        button.IsEnabled=false;
        lines.Clear();
        var label=Get<TextBlock>("lyric");
        label.Text="Buscando…";label.ToolTip=null;
        Get<TextBlock>("nextLine").Text="";
        try {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            using(var client=new WebClient()) {
                client.Encoding=System.Text.Encoding.UTF8;
                client.Headers[HttpRequestHeader.UserAgent]="DDIsland/1.6 (https://github.com/GianSSource/dd-island)";
                var uri=new Uri("https://lrclib.net/api/search?track_name="+Uri.EscapeDataString(song)+"&artist_name="+Uri.EscapeDataString(artist));
                using(var timer=new System.Threading.Timer(delegate {client.CancelAsync();},null,10000,-1)) {
                    string json=await client.DownloadStringTaskAsync(uri);
                    if(version!=lyricVersion) return;
                    var rows=new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(json);
                    double best=Double.MaxValue;
                    string result=null;
                    foreach(var row in rows) {
                        object text,duration;
                        if(!row.TryGetValue("syncedLyrics",out text) || String.IsNullOrWhiteSpace(text as string)) continue;
                        double diff=length>0 && row.TryGetValue("duration",out duration)?Math.Abs(Convert.ToDouble(duration)-length):0;
                        if(diff<best && diff<=5) {best=diff;result=(string)text;}
                    }
                    if(result!=null) ParseLyrics(result);
                    if(lines.Count==0) label.Text="Sin letra sincronizada para esta versión.";
                    else SyncLyrics();
                }
            }
        } catch(Exception) {if(version==lyricVersion) label.Text="No se pudo consultar LRCLIB. Inténtalo otra vez.";}
        finally {if(version==lyricVersion) button.IsEnabled=hasTrack;}
    }
    void TintMedia() {
        RefreshHaze();
        var brush=albumAccent as SolidColorBrush;
        var bg=Get<Border>("albumTint");
        bg.Background=null;
        if(brush!=null && albumItem!=null && albumItem.IsChecked) {
            var c=brush.Color;
            bg.Background=new LinearGradientBrush(Color.FromArgb(85,c.R,c.G,c.B),Color.FromArgb(12,c.R,c.G,c.B),15);
        }
        progressWave.InvalidateVisual();
    }
    readonly ProgressWave progressWave=new ProgressWave();
    sealed class ProgressWave : FrameworkElement {
        readonly double[] peaks=new double[48];
        int next;
        public Slider slider;
        public void Reset() {
            Array.Clear(peaks,0,peaks.Length);
            next=0;
            InvalidateVisual();
        }
        public void Sample(double peak) {
            peaks[next]=Math.Sqrt(Clamp(peak,0,1));
            next=(next+1)%peaks.Length;
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc) {
            if(ActualWidth<=12 || slider==null) return;
            double width=ActualWidth-12,mid=ActualHeight/2;
            double cursor=6+width*slider.Value/slider.Maximum;
            double step=width/peaks.Length;
            for(int i=0;i<peaks.Length;i++) {
                double x=6+(i+.5)*step;
                double h=4+17*peaks[(next+i)%peaks.Length];
                dc.DrawRoundedRectangle(x<=cursor?slider.Foreground:Brushes.DimGray,null,
                    new Rect(x-step*.32,mid-h/2,step*.64,h),1.5,1.5);
            }
            if(slider.IsEnabled) {
                double w=slider.IsKeyboardFocused?4:3;
                dc.DrawRoundedRectangle(Brushes.White,null,new Rect(cursor-w/2,mid-11,w,22),2,2);
            }
        }
    }
    void SideMusic() {
        Get<StackPanel>("sideMusic").Visibility=hasTrack?Visibility.Visible:Visibility.Collapsed;
        foreach(string key in new[]{"sideMoon","sideBook"}) Get<Button>(key).Visibility=hasTrack?Visibility.Collapsed:Visibility.Visible;
        Get<Button>("sideOpen").Height=hasTrack?30:44;
    }
    void TestPremium() {
        double max=seek.Maximum,old=seek.Value;
        seek.Maximum=100;
        double previousLength=length;
        bool previousOpen=expanded,previousTrack=hasTrack;
        Track(true);Expand(true);
        length=100;dragging=true;
        for(int i=0;i<48;i++) progressWave.Sample((i%8)/8.0);
        foreach(double percent in new[]{0.0,75,25,100}) {
            window.UpdateLayout();
            if(progressWave.ActualWidth<100 || Math.Abs(progressWave.ActualWidth-seek.ActualWidth)>1)
                throw new Exception("Ancho de la onda");
            PreviewPosition(new Point(6+(progressWave.ActualWidth-12)*percent/100,10));
            if(Math.Abs(seek.Value-percent)>1) throw new Exception("Posición de la onda "+seek.Value+" / "+percent);
        }
        var controls=Get<Grid>("transport");
        double edge=0;
        foreach(string id in new[]{"mute","volume","prev","play","next","outputs"}) {
            var control=Get<FrameworkElement>(id);
            Point origin=control.TranslatePoint(new Point(),controls);
            if(origin.X<edge-1 || control.ActualWidth<20 || Math.Abs(origin.Y+control.ActualHeight/2-controls.ActualHeight/2)>1)
                throw new Exception("Fila de reproducción: "+id);
            edge=origin.X+control.ActualWidth;
        }
        if(edge>controls.ActualWidth+1) throw new Exception("Ancho del reproductor");
        progressWave.Reset();dragging=false;length=previousLength;
        Track(previousTrack);Expand(previousOpen);
        Widget(3);
        ParseLyrics("[00:01.20][00:06.300]Uno\n[00:04]Dos");
        seek.Value=4;SyncLyrics();
        if(Get<TextBlock>("lyric").Text!="Dos" || Get<TextBlock>("nextLine").Text!="Uno") throw new Exception("Avance de letra");
        seek.Value=1.5;SyncLyrics();
        if(Get<TextBlock>("lyric").Text!="Uno") throw new Exception("Retroceso de letra");
        seek.Value=0;SyncLyrics();
        if(lineIndex!=0) throw new Exception("Inicio de letra");
        ResetLyrics();Widget(0);seek.Maximum=max;seek.Value=old;
    }
    void SetupPremium() {
        progressWave.slider=seek;
        progressWave.IsHitTestVisible=false;
        Get<Grid>("waveHost").Children.Add(progressWave);
        seek.ValueChanged+=delegate {progressWave.InvalidateVisual();};
        seek.IsEnabledChanged+=delegate {progressWave.InvalidateVisual();};
        seek.IsKeyboardFocusedChanged+=delegate {progressWave.InvalidateVisual();};
        SideMusic();ResetLyrics();
        Get<Button>("sidePrev").Click+=delegate {Command(177);};
        Get<Button>("sidePlay").Click+=delegate {Command(179);};
        Get<Button>("sideNext").Click+=delegate {Command(176);};
        Get<Button>("lyricsTab").Click+=delegate {Widget(3);SyncLyrics();};
        Get<Button>("findLyrics").Click+=delegate {FindLyrics();};
        var row=Get<Grid>("mediaRow");
        Point start=new Point();
        row.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
            start=e.GetPosition(row);row.CaptureMouse();e.Handled=true;
        };
        row.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
            if(!row.IsMouseCaptured) return;
            var delta=e.GetPosition(row)-start;
            row.ReleaseMouseCapture();e.Handled=true;
            if(manager==null || Math.Abs(delta.X)<40 || Math.Abs(delta.Y)>Math.Abs(delta.X)) return;
            try {
                var sessions=manager.GetSessions();
                if(sessions.Count<2) {ListPlayers();popup.PlacementTarget=row;popup.IsOpen=true;return;}
                int index=0;
                for(int i=0;i<sessions.Count;i++) if(sessions[i]==active) index=i;
                SelectPlayer(sessions[(index+sessions.Count+(delta.X<0?1:-1))%sessions.Count]);
            } catch(Exception) {RefreshMedia();}
        };
    }
}
