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
    int VisualCheck(string dir) {
        try {
            var app=new Application();
            Init();
            var menu=new ContextMenu();
            SetupModes(menu);Configure(menu);SetupFullscreen(menu);
            motion=0; tick.Stop(); pulse.Stop();
            Get<Grid>("stage").LayoutTransform=Transform.Identity;
            window.Width=660;window.Height=293;
            if(dir=="--measure") {
                Widget(5);FixtureSize(true);
                var host=new Window{Width=660,Height=293,WindowStyle=WindowStyle.None,
                    AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,
                    ShowInTaskbar=false,IsHitTestVisible=false,WindowStartupLocation=WindowStartupLocation.CenterScreen};
                var content=window.Content;window.Content=null;host.Content=content;
                var stop=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(9)};
                stop.Tick+=delegate{stop.Stop();app.Shutdown();};stop.Start();
                return app.Run(host);
            }
            counterOption=new MenuItem();webToggle=new MenuItem();enabledItem=new MenuItem();
            titleItem=new MenuItem();notificationStatus=new MenuItem{Header="Sin conexión"};
            alertOption=new MenuItem();profiles=Defaults();
            CreatePanel();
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
            ((ImageBrush)window.FindName("cover")).ImageSource=art;SetMini(art);Palette(art);
            Widget(5);Get<Border>("widgetMarker").RenderTransform=new TranslateTransform(155,0);
            Capture(window,Path.Combine(dir,"album"));
            FixtureSize(false);Capture(window,Path.Combine(dir,"mini"));
            Shape(0);Widget(5);FixtureSize(true);Capture(window,Path.Combine(dir,"notch"));
            for(int side=1;side<=2;side++){
                placement=side;FixtureSize(false);Capture(window,Path.Combine(dir,"side"+side));
            }
            placement=0;reading=true;FixtureSize(false);Capture(window,Path.Combine(dir,"reading"));
#if RUST_CORE
            double[] values=new double[3];NativeCore.isla_stats(values);NativeCore.isla_release_stats();
            if(values[1]<=0 || values[1]>100) throw new Exception("RAM");
            if(NativeCore.isla_palette(new byte[]{0,0,255,255},4)!=0xff6e6e) throw new Exception("Palette");
            NativeCore.isla_audio(0,0);NativeCore.isla_audio(4,0);NativeCore.isla_audio(5,0);
#endif
            return 0;
        }catch(Exception ex){File.WriteAllText(Path.Combine(dir,"error.txt"),ex.ToString());return 1;}
    }
}