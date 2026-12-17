using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Isla {
    Window volumeHud;
    MenuItem hudOption;
    Border volumeFill;
    Grid sideLevel;
    bool InlineVolume {get {return sideLevel!=null && sideLevel.Visibility==Visibility.Visible;}}
    static double LevelAt(double y,double height) {
        return Math.Round(Clamp((height-y)*100/height,0,100));
    }
    void BindVolumeBar(Grid bar) {
        bool dragLight=false;
        Action<Point> change=delegate(Point pos) {
            double v=LevelAt(pos.Y,bar.Height);
            if(dragLight) {ChangeLight(0,(int)v);return;}
            if(audio.Level<0) return;
            audio.Level=v;DrawLevel(v);
        };
        bar.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
            e.Handled=true;dragLight=LightVisible;
            if(bar.CaptureMouse()) change(e.GetPosition(bar));
        };
        bar.MouseMove+=delegate(object sender,MouseEventArgs e) {if(bar.IsMouseCaptured) change(e.GetPosition(bar));};
        bar.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
            e.Handled=true;bar.ReleaseMouseCapture();hideVolume.Stop();hideVolume.Start();
        };
    }
    void RestoreSideTools() {
        if(!InlineVolume) return;
        sideLevel.Visibility=Visibility.Collapsed;
        Get<StackPanel>("sideTools").Visibility=VerticalSide?Visibility.Visible:Visibility.Collapsed;
    }
    void ShowInlineVolume() {
        hoverTimer.Stop();
        volumeHud.Hide();
        Get<StackPanel>("sideTools").Visibility=Visibility.Collapsed;
        sideLevel.Visibility=Visibility.Visible;
    }
    TextBlock volumeNumber;
    double lastLevel=-1;
    readonly DispatcherTimer hideVolume=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1650)};
    void SetMini(ImageSource source) {
        ((ImageBrush)window.FindName("miniCover")).ImageSource=source;
        RefreshMini();
    }
    void RefreshMini() {
        bool visible=!expanded && !reading && hasTrack && ((ImageBrush)window.FindName("miniCover")).ImageSource!=null;
        Get<Border>("mini").Visibility=visible?Visibility.Visible:Visibility.Collapsed;
    }
    void ConfigureHud(ContextMenu menu) {
        hudOption=new MenuItem{Header="Volumen y brillo laterales",IsChecked=(int)(Registry.GetValue(settings,"VolumeHud",1)??1)==1,IsCheckable=true};
        hudOption.Click+=delegate {
            Registry.SetValue(settings,"VolumeHud",hudOption.IsChecked?1:0);
            if(!hudOption.IsChecked) {volumeHud.Hide();RestoreSideTools();}
        };
        menu.Items.Add(hudOption);
    }
    void SetupVolumeHud() {
        volumeHud=new Window{Title="Isla · Volumen",WindowStyle=WindowStyle.None,AllowsTransparency=true,
            ShowActivated=false,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,
            Width=55,Height=230,Background=Brushes.Transparent};
        var host=new Grid();
        host.Children.Add(new System.Windows.Shapes.Path{Fill=Ink("#050506"),Data=Geometry.Parse("M0,0 C0,23 55,6 55,46 L55,184 C55,224 0,207 0,230 Z")});
        var bar=new Grid{Width=37,Height=166,Background=Ink("#39393E"),Cursor=Cursors.Hand,Clip=new RectangleGeometry(new Rect(0,0,37,166),17,17)};
        volumeFill=new Border{Background=Ink("#FAFAFE"),VerticalAlignment=VerticalAlignment.Bottom};
        bar.Children.Add(volumeFill);
        volumeNumber=new TextBlock{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,14),FontWeight=FontWeights.SemiBold,FontSize=12};
        bar.Children.Add(volumeNumber);
        host.Children.Add(bar);
        volumeHud.Content=host;
        sideLevel=Get<Grid>("sideLevel");
        BindVolumeBar(bar);
        BindVolumeBar(sideLevel);
        host.MouseWheel+=LevelWheel;
        host.MouseEnter+=delegate {hideVolume.Stop();};
        host.MouseLeave+=delegate {hideVolume.Start();};
        hideVolume.Tick+=delegate {
            if(bar.IsMouseCaptured || sideLevel.IsMouseCaptured || volumeHud.IsMouseOver) return;
            RestoreSideTools();
            hideVolume.Stop();volumeHud.Hide();
        };
        window.Closed+=delegate {hideVolume.Stop();volumeHud.Close();};
        window.IsVisibleChanged+=delegate {if(!window.IsVisible) volumeHud.Hide();};
    }
    void DrawLevel(double level,bool light=false) {
        showingLight=light;
        Get<Border>("sideFill").Height=sideLevel.Height*level/100;
        var sound=Get<TextBlock>("sideSound");
        sound.Text=light?"\uE706":level==0?"\uE74F":level<34?"\uE993":level<67?"\uE994":"\uE995";
        sound.Foreground=level>14?Brushes.Black:Brushes.White;
        volumeFill.Height=166*level/100;
        volumeNumber.Text=(light?"☀\n":"")+Math.Round(level).ToString();
        volumeNumber.TextAlignment=TextAlignment.Center;
        volumeNumber.Foreground=level>14?Brushes.Black:Brushes.White;
    }
    void CheckVolumeHud() {
        double v=audio.Level,old=lastLevel;
        lastLevel=v;
        if(hudOption==null || !hudOption.IsChecked || Quiet || concealed || v<0 || old<0 || Math.Abs(v-old)<0.45) return;
        if(lightBusy || (LightVisible && (sideLevel.IsMouseCaptured || volumeHud.IsMouseCaptureWithin))) return;
        DrawLevel(v);
        DisplayLevel();
    }
    void DisplayLevel() {
        if(VerticalSide) ShowInlineVolume();
        else if(!volumeHud.IsVisible) {
            volumeHud.Left=placement==1?SystemParameters.WorkArea.Right-volumeHud.Width:SystemParameters.WorkArea.Left;
            volumeHud.Top=SystemParameters.WorkArea.Top+(SystemParameters.WorkArea.Height-volumeHud.Height)/2;
            var outline=(System.Windows.Shapes.Path)((Grid)volumeHud.Content).Children[0];
            outline.RenderTransform=placement==1?new ScaleTransform(-1,1,27.5,0):Transform.Identity;
            volumeHud.Show();
            if(SystemParameters.ClientAreaAnimation) {
                var slide=new TranslateTransform();
                ((Grid)volumeHud.Content).RenderTransform=slide;
                slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(placement==1?55:-55,0,TimeSpan.FromMilliseconds(210)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
            }
        }
        hideVolume.Stop();hideVolume.Start();
    }
}
