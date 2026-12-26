// Compiled only into the two off-screen verification executables.
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Isla {
    static void Capture(Window host,string path) {
        var root=(FrameworkElement)host.Content;
        int width=(int)host.Width,height=(int)host.Height;
        root.Measure(new Size(width,height));
        root.Arrange(new Rect(0,0,width,height)); root.UpdateLayout();
        var frame=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        frame.Render(root);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(frame));
        using(var file=File.Create(path+".png")) png.Save(file);
    }
    void FixtureSize(bool open) {
        expanded=open; ModeLayout(); ResizeIsland();
        pill.BeginAnimation(FrameworkElement.WidthProperty,null);
        pill.BeginAnimation(FrameworkElement.HeightProperty,null);
        pill.Width=VerticalSide?48:open?606:reading?126:hasTrack?228:192;
        pill.Height=VerticalSide||open?242:reading?34:42;
        panel.BeginAnimation(UIElement.OpacityProperty,null);
        panel.Visibility=open?Visibility.Visible:Visibility.Collapsed;panel.Opacity=open?1:0;
        Get<TextBlock>("clock").Text="10:28";Get<TextBlock>("power").Text="18/12";
    }
    string CheckLocalAgents(string home) {
        string projects=Directory.CreateDirectory(Path.Combine(home,"projects")).FullName;
        string claude=Path.Combine(projects,"test.jsonl");
        string gemini=Path.Combine(home,"session-fixture.json");
        string now=DateTime.UtcNow.ToString("o");
        string stamp="\"timestamp\":\""+now+"\"";
        string a="{"+stamp+",\"type\":\"assistant\",\"message\":{\"id\":\"same\",\"usage\":{\"input_tokens\":8,\"output_tokens\":4,\"cache_read_input_tokens\":7,\"cache_creation_input_tokens\":2}}}";
        string g="{"+stamp+",\"type\":\"gemini\",\"tokens\":{\"total\":43}}";
        try {
            using(var w=new StreamWriter(claude)){
                w.WriteLine(a);w.WriteLine(a);
                for(int i=0;i<900;i++)w.WriteLine("{\"type\":\"user\",\"content\":\""+new string('a',2048)+"\"}");
            }
            File.WriteAllText(gemini,"{\"messages\":["+g+","+g+"]}");
            var domain=AppDomain.CurrentDomain;
            long before=domain.MonitoringTotalAllocatedMemorySize;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<5;i++){
                var c=ReadLocal(1,home,true);var m=ReadLocal(2,home,true);
                if(c.partial||m.partial||c.days[DateKey(1,DateTime.Today)]!=21||m.days[DateKey(2,DateTime.Today)]!=86)
                    throw new Exception("Invalid local totals");
            }
            timer.Stop();
            long bytes=domain.MonitoringTotalAllocatedMemorySize-before;
            File.AppendAllText(claude,"{\"usage\":\n");
            if(!ReadLocal(1,home,true).partial)throw new Exception("Partial JSONL file");
            return "Claude + Gemini: "+bytes+" bytes / "+timer.ElapsedMilliseconds+" ms";
        }finally{File.Delete(claude);File.Delete(gemini);Directory.Delete(projects);}
    }
    int MeasureScan() {
        // An isolated, generated fixture. Never fall back to the user's home.
        string home=Path.Combine(Environment.CurrentDirectory,"scan-"+Guid.NewGuid().ToString("N"));
        string folder=Directory.CreateDirectory(Path.Combine(home,"sessions")).FullName;
        Environment.SetEnvironmentVariable("CODEX_HOME",home);
        string file=Path.Combine(folder,"rollout-test.jsonl");
        try {
            using(var output=new StreamWriter(file)){
                string line=new string('a',1024);
                for(int i=0;i<2048;i++)output.WriteLine(line);
                output.WriteLine("{\"timestamp\":\"2025-05-03T10:00:00Z\",\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"info\":{\"total_token_usage\":{\"total_tokens\":321}}}}");
                output.WriteLine("{\"timestamp\":\"bad\",\"type\":\"token_count\"");
            }
            AppDomain.MonitoringIsEnabled=true;
            var first=LocalUsage(true);
            if(first==null || first.payload.info.total_token_usage.total_tokens!=321 || first!=LocalUsage(false))
                throw new Exception("Registro de prueba incorrecto");
            var domain=AppDomain.CurrentDomain;
            long before=domain.MonitoringTotalAllocatedMemorySize;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<20;i++)if(LocalUsage(true)==null)throw new Exception("Escaneo");
            clock.Stop();
            long bytes=domain.MonitoringTotalAllocatedMemorySize-before;
            File.WriteAllText("scan.txt",bytes+" bytes / "+clock.ElapsedMilliseconds+" ms · "+CheckLocalAgents(home));
            return 0;
        } finally {
            File.Delete(file); Directory.Delete(folder);Directory.Delete(home);
        }
    }
    // Store premultiplied layers, never a captured desktop or user data.
    void CompactAtlas(string dir) {
        var root=(FrameworkElement)window.Content;
        var clock=Get<TextBlock>("clock");var power=Get<TextBlock>("power");
        var mini=Get<Border>("mini");
        using(var output=File.Create(Path.Combine(dir,"compact.bin"))) {
            Action<int,int,int,int> layer=(x,y,w,h)=>{
                root.Measure(new Size(660,293));root.Arrange(new Rect(0,0,660,293));root.UpdateLayout();
                var frame=new RenderTargetBitmap(660,64,96,96,PixelFormats.Pbgra32);
                frame.Render(root);
                var pixels=new byte[w*h*4];frame.CopyPixels(new Int32Rect(x,y,w,h),pixels,w*4,0);
                output.Write(pixels,0,pixels.Length);
            };
            placement=0;clock.Opacity=power.Opacity=mini.Opacity=0;
            for(int shape=0;shape<2;shape++)for(int mode=0;mode<3;mode++){
                Track(mode!=0);Shape(shape);FixtureSize(false);
                mini.Visibility=mode==2?Visibility.Visible:Visibility.Collapsed;
                layer(198,0,264,54);
            }
            mini.Visibility=Visibility.Collapsed;clock.Opacity=power.Opacity=1;
            for(int i=0;i<1440;i++){
                clock.Text=String.Format("{0:00}:{1:00}",i/60,i%60);
                layer(247,18,40,24);
            }
            for(int i=0;i<372+202;i++){
                power.Text=i<372?String.Format("{0:00}/{1:00}",1+i%31,1+i/31):
                    (i>=473?"⚡ ":"")+((i-372)%101/100.0).ToString("P0");
                layer(368,18,64,24);
            }
        }
    }
    int VisualCheck(string dir) {
        try {
            if(dir=="--scan") return MeasureScan();
            var app=new Application();
            Init();
            var menu=new ContextMenu();
            SetupModes(menu);Configure(menu);SetupFullscreen(menu);
            motion=0; tick.Stop(); pulse.Stop();
            Get<Grid>("stage").LayoutTransform=Transform.Identity;
            window.Width=660;window.Height=293;
            if(dir=="--measure" || dir=="--measure-wave") {
                Widget(5);FixtureSize(true);
                var waveTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
                int frames=0;
                if(dir=="--measure-wave"){
                    Track(true);length=252;seek.Maximum=252;
                    Get<TextBlock>("song").Text="Somebody Else";Get<TextBlock>("artist").Text="The 1975";
                    waveTimer.Tick+=delegate{
                        frames++;progressWave.Sample(0.5+0.5*Math.Sin(frames*0.47));
                        seek.Value=84+frames*0.065;
                    };
                    waveTimer.Start();
                }
                var host=new Window{Width=660,Height=293,WindowStyle=WindowStyle.None,
                    AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,
                    ShowInTaskbar=false,IsHitTestVisible=false,WindowStartupLocation=WindowStartupLocation.CenterScreen};
                var content=window.Content;window.Content=null;host.Content=content;
                var stop=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(9)};
                stop.Tick+=delegate{stop.Stop();waveTimer.Stop();if(dir=="--measure-wave")File.WriteAllText(Array.IndexOf(Environment.GetCommandLineArgs(),"--wpf-auto")>=0?"auto.txt":"software.txt",frames.ToString());app.Shutdown();};stop.Start();
                return app.Run(host);
            }
            counterOption=new MenuItem();webToggle=new MenuItem();enabledItem=new MenuItem();
            titleItem=new MenuItem();notificationStatus=new MenuItem{Header="Sin conexión"};
            alertOption=new MenuItem();profiles=Defaults();
            CreatePanel();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--atlas")>=0){CompactAtlas(dir);return 0;}
            string[] names={"general","appearance","focus","alerts","history","productivity","profiles","agents"};
            for(section=0;section<pages.Length;section++){
                RenderSection();UI<Border>("navMarker").RenderTransform=new TranslateTransform(0,section*44);
                Capture(dashboard,Path.Combine(dir,names[section]));
            }
            Track(true);length=252;position=84;
            Get<TextBlock>("song").Text="Somebody Else";Get<TextBlock>("artist").Text="The 1975";
            Get<TextBlock>("elapsed").Text="01:24";Get<TextBlock>("total").Text="04:12";
            seek.Maximum=252;seek.Value=84;
            for(int i=0;i<50;i++)progressWave.Sample(0.2+0.7*Math.Abs(Math.Sin(i*0.46)));
            placement=0;Shape(1);FixtureSize(false);Capture(window,Path.Combine(dir,"compact"));
            FixtureSize(true);
            var row=(UniformGrid)Get<StackPanel>("statsView").Children[0];
            int sampleIndex=0;foreach(StatRing ring in row.Children)ring.SetUsage(new[]{28,64,79}[sampleIndex++]);
            foreach(int i in new[]{0,1,2,3,4,5,6,7}){
                Widget(i);Get<Border>("widgetMarker").RenderTransform=new TranslateTransform(i*31,0);Capture(window,Path.Combine(dir,"widget"+i));
            }
            var bgra=new byte[74*74*4];
            for(int j=0;j<74*74;j++){
                int y=j/74,x=j%74,k=j*4;
                int color=y<40?0x765491:0x392649;
                if((x-46)*(x-46)+(y-28)*(y-28)<144)color=0xffdd99;
                if(y>32+Math.Abs(x-25)*0.5)color=0xbc6376;
                if(y>40+Math.Abs(x-54)*0.45)color=0x543061;
                if(y>52+Math.Sin(x*0.12)*6)color=0x24203e;
                bgra[k]=(byte)color;bgra[k+1]=(byte)(color>>8);bgra[k+2]=(byte)(color>>16);bgra[k+3]=255;
            }
            var art=BitmapSource.Create(74,74,96,96,PixelFormats.Bgra32,null,bgra,296);
            using(var pngStream=new MemoryStream()){
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(art));encoder.Save(pngStream);
                var decoded=DecodeIcon(pngStream.ToArray());
                if(decoded.PixelWidth!=64)throw new Exception("Icon size");
                ((ImageBrush)window.FindName("cover")).ImageSource=decoded;SetMini(decoded);Palette(decoded);
                Widget(5);Capture(window,Path.Combine(dir,"decoded"));
            }
            ((ImageBrush)window.FindName("cover")).ImageSource=art;SetMini(art);Palette(art);
            Widget(5);Get<Border>("widgetMarker").RenderTransform=new TranslateTransform(155,0);
            Capture(window,Path.Combine(dir,"album"));
            FixtureSize(false);Capture(window,Path.Combine(dir,"mini"));
            Shape(0);Widget(5);FixtureSize(true);Capture(window,Path.Combine(dir,"notch"));
            for(int side=1;side<=2;side++){
                placement=side;FixtureSize(false);Capture(window,Path.Combine(dir,"side"+side));
            }
            placement=0;reading=true;FixtureSize(false);Capture(window,Path.Combine(dir,"reading"));
            reading=false;Shape(1);FixtureSize(true);
            foreach(var mode in new[]{2,1,3,0}){
                ApplySurface(mode);Capture(window,Path.Combine(dir,"skin"+mode));
            }
            baseOpacity=80;ApplySurface(0);Capture(window,Path.Combine(dir,"alpha"));
            baseOpacity=100;ApplySurface(0);glowItem.IsChecked=true;UpdateGlow();
            Capture(window,Path.Combine(dir,"glow"));
#if RUST_CORE
            double[] values=new double[3];NativeCore.isla_stats(values);NativeCore.isla_release_stats();
            if(values[1]<=0 || values[1]>100) throw new Exception("RAM");
            if(NativeCore.isla_palette(new byte[]{0,0,255,255},4)!=0xff6e6e) throw new Exception("Palette");
            NativeCore.isla_audio(0,0);NativeCore.isla_audio(4,0);NativeCore.isla_audio(5,0);
#endif
            return 0;
        }catch(Exception ex){File.WriteAllText(Path.Combine(dir.StartsWith("--")?".":dir,"error.txt"),ex.ToString());return 1;}
    }
}