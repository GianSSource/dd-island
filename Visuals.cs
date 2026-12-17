using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Xml;

partial class Isla {
    static readonly Dictionary<string,Geometry> vectors=ReadLucide();
    static Dictionary<string,Geometry> ReadLucide() {
        var result=new Dictionary<string,Geometry>();
        var xml=new XmlDocument();
        using(var stream=typeof(Isla).Assembly.GetManifestResourceStream("Lucide.xml")) xml.Load(stream);
        foreach(XmlElement icon in xml.DocumentElement.ChildNodes) {
            var group=new GeometryGroup();
            foreach(XmlElement node in icon.ChildNodes) {
                Func<string,double> n=key=>node.HasAttribute(key)?Double.Parse(node.GetAttribute(key),System.Globalization.CultureInfo.InvariantCulture):0;
                Geometry part;
                switch(node.Name) {
                    case "circle": part=new EllipseGeometry(new Point(n("cx"),n("cy")),n("r"),n("r"));break;
                    case "rect": part=new RectangleGeometry(new Rect(n("x"),n("y"),n("width"),n("height")),n("rx"),n("rx"));break;
                    case "line": part=new LineGeometry(new Point(n("x1"),n("y1")),new Point(n("x2"),n("y2")));break;
                    case "polygon": part=Geometry.Parse("M"+node.GetAttribute("points")+" Z");break;
                    default: part=Geometry.Parse(node.GetAttribute("d"));break;
                }
                group.Children.Add(part);
            }
            group.Freeze();result.Add(icon.GetAttribute("id"),group);
        }
        return result;
    }
    static Viewbox Symbol(string key,double size=18) {
        var path=new System.Windows.Shapes.Path{Data=vectors[key],StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=24,Height=24};
        path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding{Path=new PropertyPath(TextBlock.ForegroundProperty),RelativeSource=System.Windows.Data.RelativeSource.Self});
        return new Viewbox{Child=path,Width=size,Height=size,IsHitTestVisible=false};
    }
    static StackPanel Caption(string icon,string text) {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        row.Children.Add(Symbol(icon));
        row.Children.Add(new TextBlock{Text=text,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)});
        return row;
    }
    void SlideMarker(Border marker,double x,double y) {
        var shift=marker.RenderTransform as TranslateTransform;
        if(shift==null || shift.IsFrozen) {marker.RenderTransform=new TranslateTransform(x,y);return;}
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        if(shift.X!=x) shift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(x,MotionTime(235)){EasingFunction=ease});
        if(shift.Y!=y) shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(y,MotionTime(235)){EasingFunction=ease});
    }
    Brush PanelTint() {
        var c=((SolidColorBrush)theme).Color;
        return new SolidColorBrush(Color.FromArgb(48,c.R,c.G,c.B));
    }
    Button activeTab;
    void MarkWidget() {
        if(activeTab!=null && tabs!=null) SlideMarker(Get<Border>("widgetMarker"),tabs.Children.IndexOf(activeTab)*248.0/tabs.Children.Count,0);
    }
    void IconButton(string id,string icon) {
        var b=Get<Button>(id);
        b.Content=Symbol(icon,id=="play"?28:18);
        if(b.ToolTip!=null) System.Windows.Automation.AutomationProperties.SetName(b,b.ToolTip.ToString());
    }
    void SetupVisuals() {
        IconButton("pin","pin");IconButton("gear","settings");IconButton("moon","moon");IconButton("book","book-open");
        IconButton("sideBook","book-open");IconButton("sideMoon","moon");IconButton("sideOpen","music");
        IconButton("prev","skip-back");IconButton("next","skip-forward");IconButton("outputs","headphones");
        IconButton("sidePrev","skip-back");IconButton("sideNext","skip-forward");
        IconButton("play","play");IconButton("sidePlay","play");
        vectors["volume-muted"]=Geometry.Parse("M 3,9 L 7,9 12,4 12,20 7,15 3,15 Z M 16,10 L 21,15 M 16,15 L 21,10");
        IconButton("mute","volume-2");
    }
    void Options(string title,string key) {
        string icon=key=="Screen"?"monitor":key=="Motion"?"sparkles":key=="Shape"?"shapes":key=="Scale"?"scaling":key=="Color"?"pipette":"move";
        var row=new DockPanel();
        var arrow=Symbol("chevron-down",16);
        DockPanel.SetDock(arrow,Dock.Right);row.Children.Add(arrow);
        var trigger=new Button{Content=row,Width=218,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var list=new StackPanel();
        var box=new Border{Child=list,Background=Ink("#24252D"),BorderBrush=Ink("#474853"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(5)};
        var dropdown=new Popup{Child=box,PlacementTarget=trigger,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,VerticalOffset=4};
        foreach(MenuItem entry in choicesMenu[key].Items) {
            var item=entry;
            if(item.IsChecked) row.Children.Add(Caption(icon,item.Header.ToString()));
            var choice=new Button{Content=Caption(item.IsChecked?"check":icon,item.Header.ToString()),Width=208,HorizontalContentAlignment=HorizontalAlignment.Left,
                Foreground=item.IsChecked?theme:Brushes.White,Background=item.IsChecked?PanelTint():Brushes.Transparent,
                Style=(Style)dashboard.FindResource(typeof(Button)),ToolTip=item.ToolTip};
            choice.Click+=delegate {
                dropdown.IsOpen=false;
                double offset=UI<ScrollViewer>("scroll").VerticalOffset;
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));RenderSection();
                UI<ScrollViewer>("scroll").ScrollToVerticalOffset(offset);
            };
            list.Children.Add(choice);
        }
        trigger.Click+=delegate {dropdown.IsOpen=true;((Button)list.Children[0]).Focus();};
        list.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
            if(e.Key==System.Windows.Input.Key.Escape){dropdown.IsOpen=false;trigger.Focus();e.Handled=true;}
        };
        trigger.Unloaded+=delegate {dropdown.IsOpen=false;};
        AddCard(title,trigger);
    }
}
