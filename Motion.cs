using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

[assembly:System.Reflection.AssemblyVersion("2.2.1.0")]
[assembly:System.Reflection.AssemblyFileVersion("2.2.1.0")]

partial class Isla {
    int motion=2;
    bool Animate {get {return motion!=0 && SystemParameters.ClientAreaAnimation;}}
    TimeSpan MotionTime(double ms) {
        return TimeSpan.FromMilliseconds(!Animate?0:ms*(motion==1?1.4:motion==3 ? .68 : 1));
    }
    void MoveScale(FrameworkElement element,Point anchor,double x,double y,double ms) {
        if(!Animate) return;
        var scale=new ScaleTransform();
        element.RenderTransformOrigin=anchor;
        element.RenderTransform=scale;
        var ease=new BackEase{Amplitude=.55,EasingMode=EasingMode.EaseOut};
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(x,1,MotionTime(ms)){EasingFunction=ease});
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(y,1,MotionTime(ms)){EasingFunction=ease});
    }
    void Reveal(FrameworkElement element,int delay,double rise) {
        if(!Animate) return;
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        var slide=new TranslateTransform();
        element.RenderTransform=slide;
        slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(rise,0,MotionTime(230+delay)){EasingFunction=ease});
        var fade=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if(delay>0) fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(MotionTime(delay))));
        fade.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(MotionTime(delay+175)),ease));
        element.BeginAnimation(UIElement.OpacityProperty,fade);
    }
    void RevealArt() {
        if(!VerticalSide) MoveScale(Get<Border>(expanded?"albumArt":"mini"),new Point(.5,.5),.81,.81,345);
    }
    void RevealControls() {
        Reveal(Get<Grid>("mediaRow"),35,7);
        Reveal(Get<FrameworkElement>("transport"),78,10);
        Reveal(Get<DockPanel>("soundRow"),106,12);
        Reveal(Get<Grid>("widgets"),70,8);
    }
    void PressFeedback(object sender,MouseButtonEventArgs e) {
        if(!Animate || e.ChangedButton!=MouseButton.Left) return;
        var node=e.OriginalSource as DependencyObject;
        while(node is Visual && node!=pill) {
            var button=node as Button;
            if(button!=null) {
                MoveScale(button,new Point(.5,.5),.86,.86,185);
                return;
            }
            if(node is Slider || node==seekArea || node==sideLevel) return;
            node=VisualTreeHelper.GetParent(node);
        }
        if(node==pill && !VerticalSide && !expanded)
            MoveScale(pill,new Point(.5,.5),.97,.94,160);
    }

    // WPF does not provide a built-in animation for CornerRadius.
    sealed class RoundCorners : AnimationTimeline {
        public CornerRadius Start,End;
        public override Type TargetPropertyType {get {return typeof(CornerRadius);}}
        protected override Freezable CreateInstanceCore() {return new RoundCorners{Start=Start,End=End};}
        public override object GetCurrentValue(object origin,object destination,AnimationClock clock) {
            double t=1-Math.Pow(1-(clock.CurrentProgress??1),3);
            return new CornerRadius(Start.TopLeft+(End.TopLeft-Start.TopLeft)*t,
                Start.TopRight+(End.TopRight-Start.TopRight)*t,
                Start.BottomRight+(End.BottomRight-Start.BottomRight)*t,
                Start.BottomLeft+(End.BottomLeft-Start.BottomLeft)*t);
        }
    }
    void SelectShape(int index) {
        var start=pill.CornerRadius;
        var margin=pill.Margin;
        bool changed=index!=shapeChoice;
        Shape(index);
        if(!changed || !Animate || !window.IsVisible) return;
        if(VerticalSide) {
            MoveScale(pill,new Point(placement==1?0:1,.5),.84,1,240);
            return;
        }
        var time=MotionTime(265);
        var curve=new RoundCorners{Start=start,End=pill.CornerRadius,Duration=time,FillBehavior=FillBehavior.Stop};
        pill.BeginAnimation(Border.CornerRadiusProperty,curve);
        Get<Border>("rim").BeginAnimation(Border.CornerRadiusProperty,curve);
        pill.BeginAnimation(FrameworkElement.MarginProperty,new ThicknessAnimation(margin,pill.Margin,time){
            FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
    }
    async System.Threading.Tasks.Task TestMotion() {
        int saved=motion,location=placement,shape=shapeChoice;
        bool open=expanded;
        motion=0;
        if(MotionTime(300)!=TimeSpan.Zero) throw new Exception("Movimiento desactivado");
        motion=1;
        var slow=MotionTime(300);
        motion=3;
        if(Animate && MotionTime(300)>=slow) throw new Exception("Velocidad de animación");
        if(MagneticCenter(112,100,1200,-10)!=100 || MagneticCenter(1088,100,1200,10)!=1100 ||
           MagneticCenter(600,100,1200,30)!=600 || MagneticCenter(124,100,1200,-25)>=124)
            throw new Exception("Atracción lateral");
        SetPlacement(0);Expand(false);Shape(0);SelectShape(1);
        RevealArt();
        if(Animate && !(Get<Border>("mini").RenderTransform is ScaleTransform)) throw new Exception("Portada compacta");
        await System.Threading.Tasks.Task.Delay(70);
        SelectShape(0);SelectShape(1);
        await System.Threading.Tasks.Task.Delay(350);
        if(pill.CornerRadius.TopLeft<=0 || pill.Margin.Top!=10) throw new Exception("Cápsula interrumpida");
        Expand(true);RevealArt();
        if(Animate && !(Get<Border>("albumArt").RenderTransform is ScaleTransform)) throw new Exception("Portada ampliada");
        Expand(false);SetPlacement(2);
        await System.Threading.Tasks.Task.Delay(400);
        if(!VerticalSide || Math.Abs(pill.Width-48)>.1 || Math.Abs(pill.RenderTransform.Value.M22-1)>.01)
            throw new Exception("Transición vertical");
        motion=0;SetPlacement(3);Expand(true);
        await System.Threading.Tasks.Task.Delay(90);
        if(pill.Width!=606 || panel.Opacity<.99) throw new Exception("Apertura inmediata");
        motion=saved;SetPlacement(location);Shape(shape);Expand(open);
    }
    bool wasVertical;
    void OrientIsland() {
        bool entering=VerticalSide && !wasVertical;
        bool leaving=!VerticalSide && wasVertical;
        wasVertical=VerticalSide;
        if(leaving || entering) pill.RenderTransform=Transform.Identity;
        if(!entering || !Animate || !window.IsVisible || concealed) return;
        MoveScale(pill,new Point(placement==1?0:1,.5),2.4,.24,345);
        Reveal(Get<StackPanel>("sideTools"),115,6);
    }
}
