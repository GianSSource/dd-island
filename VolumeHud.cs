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
        hudOption=new MenuItem{Header="Volumen lateral",IsChecked=(int)(Registry.GetValue(settings,"VolumeHud",1)??1)==1,IsCheckable=true};
        hudOption.Click+=delegate {
            Registry.SetValue(settings,"VolumeHud",hudOption.IsChecked?1:0);
            if(!hudOption.IsChecked) volumeHud.Hide();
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
        Action<Point> change=delegate(Point pos) {
            double v=Math.Round(Math.Min(100,Math.Max(0,(166-pos.Y)*100/166)));
            audio.Level=v;DrawLevel(v);
        };
        bar.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {bar.CaptureMouse();change(e.GetPosition(bar));};
        bar.MouseMove+=delegate(object sender,MouseEventArgs e) {if(bar.IsMouseCaptured) change(e.GetPosition(bar));};
        bar.MouseLeftButtonUp+=delegate {bar.ReleaseMouseCapture();};
        host.MouseWheel+=delegate(object sender,MouseWheelEventArgs e) {audio.Level=Math.Max(0,Math.Min(100,audio.Level+Math.Sign(e.Delta)*2));};
        host.MouseEnter+=delegate {hideVolume.Stop();};
        host.MouseLeave+=delegate {hideVolume.Start();};
        hideVolume.Tick+=delegate {
            if(bar.IsMouseCaptured || volumeHud.IsMouseOver) return;
            hideVolume.Stop();volumeHud.Hide();
        };
        window.Closed+=delegate {hideVolume.Stop();volumeHud.Close();};
        window.IsVisibleChanged+=delegate {if(!window.IsVisible) volumeHud.Hide();};
    }
    void DrawLevel(double level) {
        volumeFill.Height=166*level/100;
        volumeNumber.Text=Math.Round(level).ToString();
        volumeNumber.Foreground=level>14?Brushes.Black:Brushes.White;
    }
    void CheckVolumeHud() {
        double v=audio.Level,old=lastLevel;
        lastLevel=v;
        if(hudOption==null || !hudOption.IsChecked || Quiet || concealed || v<0 || old<0 || Math.Abs(v-old)<0.45) return;
        DrawLevel(v);
        if(!volumeHud.IsVisible) {
            volumeHud.Left=SystemParameters.WorkArea.Left;
            volumeHud.Top=SystemParameters.WorkArea.Top+(placement==1?8:(SystemParameters.WorkArea.Height-volumeHud.Height)/2);
            volumeHud.Show();
            if(SystemParameters.ClientAreaAnimation) {
                var slide=new TranslateTransform();
                ((Grid)volumeHud.Content).RenderTransform=slide;
                slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-55,0,TimeSpan.FromMilliseconds(210)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
            }
        }
        hideVolume.Stop();hideVolume.Start();
    }
}
