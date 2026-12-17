using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

partial class Isla {
    // Dock values: top, left, right, free.
    int placement, shapeChoice;
    double freeX=0.5,freeY=0.3;
    bool moving,prepared;
    Point pointerOrigin;
    double initialCenter,initialTop,previousX,previousY;
    int dragStartDock,dropDock;
    MenuItem miniOption;
    bool Side {get {return placement==1 || placement==2;}}
    double ScaleFactor {get {return window.Width/660.0;}}
    double RestWidth {get {return reading?126:hasTrack?228:192;}}
    bool MinisEnabled {get {return miniOption!=null && miniOption.IsChecked && !reading;}}
    bool MiniTimer {get {return MinisEnabled && remaining<duration;}}
    bool MiniFiles {get {return MinisEnabled && shelfFiles.Count>0;}}
    static double Clamp(double n,double min,double max) {return Math.Max(min,Math.Min(max,n));}
    void Position() {
        Rect a=DesktopArea;
        double s=ScaleFactor;
        if(placement==0) {
            window.Top=a.Top;window.Left=a.Left+(a.Width-window.Width)*alignment/2;
        } else if(Side) {
            window.Left=placement==1?a.Left:a.Right-window.Width;
            window.Top=a.Top+Math.Max(0,(a.Height-242*s)/2);
        } else {
            double w=(expanded?606:dismiss.IsEnabled?312:RestWidth)*s;
            double l=w/2+(MiniTimer && !expanded?90:0)*s;
            double r=w/2+(MiniFiles && !expanded?68:0)*s;
            double h=(expanded?258:60)*s;
            window.Left=Clamp(a.Left+freeX*a.Width,a.Left+l,a.Right-r)-window.Width/2;
            window.Top=Clamp(a.Top+freeY*a.Height,a.Top,a.Bottom-h);
        }
    }
    void SetPlacement(int index) {
        if(placement!=index) {
            RestoreSideTools();
            if(volumeHud!=null) volumeHud.Hide();
        }
        placement=index;
        pill.HorizontalAlignment=index==1?HorizontalAlignment.Left:index==2?HorizontalAlignment.Right:HorizontalAlignment.Center;
        Shape(shapeChoice);
        ResizeIsland();
        Position();
        ArrangeMinis();
    }
    void PlacementMenu(ContextMenu menu) {
        freeX=Clamp((int)(Registry.GetValue(settings,"FreeX",5000)??5000)/10000.0,0,1);
        freeY=Clamp((int)(Registry.GetValue(settings,"FreeY",3000)??3000)/10000.0,0,1);
        miniOption=new MenuItem{Header="Miniislas de actividad",IsCheckable=true,IsChecked=(int)(Registry.GetValue(settings,"MiniActivities",1)??1)==1};
        miniOption.Click+=delegate {
            Registry.SetValue(settings,"MiniActivities",miniOption.IsChecked?1:0);
            Position();ArrangeMinis();
        };
        Choice(menu,"Dock","Ubicación",new[]{"Arriba","Izq.","Der.","Libre"},SetPlacement,0);
        menu.Items.Add(miniOption);
    }
    void TestPlacement() {
        TestDisplays();
        int saved=placement;
        foreach(double scale in new[]{.85,1.0,1.15}) {
            foreach(double width in new[]{192.0,228.0,606.0}) {
                double half=width*scale/2;
                if(DropLocation(half+5,half,1440,-100,3)!=1 ||
                   DropLocation(1440-half-5,half,1440,100,3)!=2 ||
                   DropLocation(half+25,half,1440,-100,3)!=3 ||
                   DropLocation(half,half,1440,0,3)!=3 ||
                   DropLocation(half+50,half,1440,50,1)!=3 ||
                   DropLocation(1440-half-50,half,1440,-50,2)!=3)
                    throw new Exception("Acoplamiento por arrastre");
            }
        }
        bool minis=miniOption.IsChecked;
        double x=freeX,y=freeY,timeBefore=remaining;
        var host=new Bounds{left=10,top=20,right=670,bottom=313};
        int originalShape=shapeChoice;
        Expand(true);
        for(int i=0;i<4;i++) {
            SetPlacement(i);
            Shape(0);
            var notch=pill.CornerRadius;
            Shape(1);
            var capsule=pill.CornerRadius;
            if(capsule==notch || capsule.TopLeft<=0 || capsule!=new CornerRadius(capsule.TopLeft))
                throw new Exception("Diseño de cápsula en ubicación "+i);
            if(i==3 && pill.Margin.Top!=0)
                throw new Exception("Margen superior libre");
        }
        Shape(0);
        Expand(false);
        SetPlacement(1);
        if(pill.Clip==null || !pill.Clip.FillContains(new Point(2,40)) || pill.Clip.FillContains(new Point(46,40)) || Footprint(host).left!=10 || pill.HorizontalAlignment!=HorizontalAlignment.Left) throw new Exception("Anclaje izquierdo");
        SetPlacement(2);
        if(pill.Clip==null || pill.Clip.FillContains(new Point(2,40)) || !pill.Clip.FillContains(new Point(46,40)) || Footprint(host).right!=670 || pill.HorizontalAlignment!=HorizontalAlignment.Right) throw new Exception("Anclaje derecho");
        freeX=1;freeY=1;SetPlacement(3);Expand(true);
        Rect area=DesktopArea;
        if(window.Left+633*ScaleFactor>area.Right+1 || window.Top+252*ScaleFactor>area.Bottom+1) throw new Exception("Límites de arrastre");
        miniOption.IsChecked=true;remaining=60;shelfFiles.Add("Ejemplo.txt");Expand(false);
        if(!Get<Button>("miniTimer").IsVisible || !Get<Button>("miniFiles").IsVisible) throw new Exception("Miniislas");
        Conceal(true);
        if(Get<Button>("miniTimer").IsVisible || Get<Button>("miniFiles").IsVisible) throw new Exception("Ocultación secundaria");
        Conceal(false);Expand(true);
        if(Get<Button>("miniTimer").IsVisible) throw new Exception("Miniisla duplicada");
        miniOption.IsChecked=minis;remaining=timeBefore;shelfFiles.Clear();freeX=x;freeY=y;SetPlacement(saved);Shape(originalShape);
    }
    void InitPlacement() {
        Get<Button>("sideMoon").Click+=delegate {SetModes(!dnd,reading,0);};
        Get<Button>("sideBook").Click+=delegate {SetModes(dnd,!reading,quietUntil);};
        Get<Button>("sideOpen").Click+=delegate {hoverTimer.Stop();Expand(true);};
        Get<Button>("miniTimer").Click+=delegate {hoverTimer.Stop();Widget(2);Expand(true);};
        Get<Button>("miniFiles").Click+=delegate {hoverTimer.Stop();Widget(1);Expand(true);};
        pill.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
            if(InControl(e.OriginalSource) || (!VerticalSide && e.GetPosition(pill).Y>42) || InlineVolume || dismiss.IsEnabled) return;
            hoverTimer.Stop();
            prepared=pill.CaptureMouse();
            pointerOrigin=window.PointToScreen(e.GetPosition(window));
            // A vertical strip becomes a wider horizontal island as soon as it detaches.
            double half=(expanded?606:RestWidth)*ScaleFactor/2;
            initialCenter=placement==1?window.Left+half:placement==2?window.Left+window.Width-half:window.Left+window.Width/2;
            initialTop=VerticalSide?window.Top+(e.GetPosition(pill).Y-21)*ScaleFactor:window.Top;
            previousX=freeX;previousY=freeY;
            dragStartDock=placement;
            dropDock=3;
        };
        pill.PreviewMouseMove+=delegate(object sender,MouseEventArgs e) {
            if(!prepared || e.LeftButton!=MouseButtonState.Pressed) return;
            MoveToPointer(e);
        };
        pill.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
            if(!prepared) return;
            MoveToPointer(e);
            EndMove();
        };
        pill.LostMouseCapture+=delegate {if(prepared && !pill.IsMouseCaptured) EndMove();};
    }
    // Compare the unclamped edges so moving back from a limit cancels the snap.
    static int DropLocation(double center,double halfWidth,double width,double dx,int start) {
        const double snap=12;
        if(center-halfWidth<=snap && (start==1 || dx<=-6)) return 1;
        if(center+halfWidth>=width-snap && (start==2 || dx>=6)) return 2;
        return 3;
    }
    static double MagneticCenter(double center,double half,double width,double dx) {
        double gap=dx<0?center-half:width-half-center;
        if(Math.Abs(dx)<6 || gap>=36 || gap<=0) return center;
        double weight=Clamp((36-gap)/24,0,1);
        return center+Math.Sign(dx)*gap*weight*weight;
    }
    void MoveToPointer(MouseEventArgs e) {
        var p=window.PointToScreen(e.GetPosition(window));
        var delta=PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice.Transform(p-pointerOrigin);
        if(!moving && delta.Length<6) return;
        moving=true;hoverTimer.Stop();
        FollowPointer(p);
        Rect area=DesktopArea;
        double center=initialCenter+delta.X-area.Left;
        double halfWidth=(expanded?606:RestWidth)*ScaleFactor/2;
        dropDock=DropLocation(center,halfWidth,area.Width,delta.X,dragStartDock);
        center=MagneticCenter(center,halfWidth,area.Width,delta.X);
        freeX=Clamp(center/area.Width,0,1);
        freeY=Clamp((initialTop+delta.Y-area.Top)/area.Height,0,1);
        if(placement!=3) SetPlacement(3); else Position();
        e.Handled=true;
    }
    void EndMove() {
        prepared=false;
        if(pill.IsMouseCaptured) pill.ReleaseMouseCapture();
        if(displayRefreshPending) {
            moving=false;
            RefreshDisplays();
            return;
        }
        if(!moving) return;
        moving=false;
        if(dropDock==3) {
            Registry.SetValue(settings,"FreeX",(int)Math.Round(freeX*10000));
            Registry.SetValue(settings,"FreeY",(int)Math.Round(freeY*10000));
        } else {
            freeX=previousX;freeY=previousY;
            if(!FixedOpen && expanded) Expand(false);
        }
        ((MenuItem)choicesMenu["Dock"].Items[dropDock]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        hoverTimer.Stop();
    }
    void PlaceMini(Button button,bool show,double x) {
        Canvas.SetLeft(button,x);
        Canvas.SetTop(button,Side?104:TopInset+4);
        if(!show) {button.Visibility=Visibility.Collapsed;return;}
        if(button.Visibility==Visibility.Visible) return;
        button.Visibility=Visibility.Visible;
        if(Animate) {
            var scale=new ScaleTransform(1,1);
            button.RenderTransformOrigin=new Point(.5,.5);
            button.RenderTransform=scale;
            var pop=new DoubleAnimation(.65,1,MotionTime(260)){EasingFunction=new BackEase{Amplitude=.55,EasingMode=EasingMode.EaseOut}};
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,pop);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,pop);
        }
    }
    void ArrangeMinis() {
        bool visible=!expanded && !concealed && !dismiss.IsEnabled;
        double gap=docked?18:8;
        double timerX=330-RestWidth/2-gap-72,filesX=330+RestWidth/2+gap;
        if(placement==1) {timerX=56;filesX=timerX+(MiniTimer?80:0);}
        if(placement==2) {filesX=554;timerX=532-(MiniFiles?58:0);}
        PlaceMini(Get<Button>("miniTimer"),visible && MiniTimer,timerX);
        PlaceMini(Get<Button>("miniFiles"),visible && MiniFiles,filesX);
    }
}
