using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Isla {
    bool docked=true, shelfMenu;
    readonly List<string> shelfFiles=new List<string>();
    readonly CultureInfo spanish=CultureInfo.GetCultureInfo("es-PE");
    DateTime calendarDay=DateTime.Today, lastDate=DateTime.Today;
    bool VerticalSide {get {return Side && !expanded && !dismiss.IsEnabled;}}
    double TopInset {get {return placement==0 && !docked?10:0;}}
    void Shape(int index) {
        pill.BeginAnimation(Border.CornerRadiusProperty,null);
        Get<Border>("rim").BeginAnimation(Border.CornerRadiusProperty,null);
        pill.BeginAnimation(FrameworkElement.MarginProperty,null);
        shapeChoice=index;
        docked=index==0 && placement==0;
        pill.Margin=new Thickness(0,TopInset,0,0);
        Get<System.Windows.Shapes.Path>("earLeft").Visibility=Get<System.Windows.Shapes.Path>("earRight").Visibility=docked?Visibility.Visible:Visibility.Collapsed;
        Corners();ArrangeMinis();
    }
    void Corners() {
        double radius=expanded?29:reading?17:21;
        pill.CornerRadius=shapeChoice==0 && !Side?new CornerRadius(0,0,radius,radius):new CornerRadius(radius);
        if(Side && shapeChoice==0) pill.CornerRadius=placement==1?new CornerRadius(0,radius,radius,0):new CornerRadius(radius,0,0,radius);
        if(!VerticalSide || Quiet) RestoreSideTools();
        bool vertical=VerticalSide;
        Get<StackPanel>("sideTools").Visibility=vertical && !InlineVolume?Visibility.Visible:Visibility.Collapsed;
        Get<Grid>("horizontalContent").Visibility=vertical?Visibility.Collapsed:Visibility.Visible;
        pill.Clip=null;
        if(vertical) {
            pill.CornerRadius=new CornerRadius(0);
            var outline=Geometry.Parse(shapeChoice==0
                ?"M0,0 C0,42 48,15 48,66 L48,176 C48,227 0,200 0,242 Z"
                :"M0,0 C0,47 48,22 48,76 L48,166 C48,220 0,195 0,242 Z");
            if(placement==2) {
                outline=outline.Clone();
                outline.Transform=new ScaleTransform(-1,1,24,121);
            }
            pill.Clip=outline;
            Get<Button>("sideMoon").Background=dnd?Ink("#342D5F"):Brushes.Transparent;
            Get<Button>("sideBook").Background=reading?Ink("#164655"):Brushes.Transparent;
        }
        UpdateGlow();
    }
    void Widget(int index) {
        string[] names={"calendar","files","timer","lyrics","notes","stats","weather","usage"};
        for(int i=0;i<names.Length;i++) {
            var tab=Get<Button>(names[i]+"Tab");
            tab.Background=Brushes.Transparent;
            if(index==i) {activeTab=tab;MarkWidget();}
            tab.Foreground=index==i?Brushes.White:Ink("#A4A4AF");
            tab.FontWeight=index==i?FontWeights.SemiBold:FontWeights.Normal;
            var view=Get<FrameworkElement>(names[i]+"View");
            view.Visibility=index==i?Visibility.Visible:Visibility.Collapsed;
            if(index==i && Animate)
                view.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0,1,MotionTime(155)));
        }
    }
    void DrawWeek(DateTime date) {
        calendarDay=date;
        var entry=Get<TextBox>("dayEntry");
        entry.Text=DayEvent(date);
        if(entry.Text=="" && !entry.IsKeyboardFocused) entry.Text=eventPrompt;
        var days=Get<System.Windows.Controls.Primitives.UniformGrid>("week");
        days.Children.Clear();
        var first=date.AddDays(-(((int)date.DayOfWeek+6)%7));
        Get<TextBlock>("month").Text=spanish.TextInfo.ToTitleCase(date.ToString("MMMM yyyy",spanish));
        Get<TextBlock>("selectedDay").Text=date.ToString("dddd, d 'de' MMMM",spanish);
        for(int i=0;i<7;i++) {
            var day=first.AddDays(i);
            bool on=day==date;
            var stack=new StackPanel();
            stack.Children.Add(new TextBlock{Text=day.ToString("ddd",spanish).Substring(0,1).ToUpperInvariant(),FontSize=10,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,4)});
            stack.Children.Add(new TextBlock{Text=day.Day.ToString()+(DayEvent(day)==""?"":"·"),FontSize=14,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center});
            var b=new Button{Width=30,Height=51,Content=stack,Background=on?Ink("#C7BCFF"):Brushes.Transparent,Foreground=on?Ink("#1A1630"):day==DateTime.Today?Ink("#83EFC9"):Brushes.White};
            b.Click+=delegate {DrawWeek(day);};
            days.Children.Add(b);
        }
    }
    void TestWidgets() {
        Shape(1);
        if(Get<System.Windows.Shapes.Path>("earLeft").Visibility!=Visibility.Collapsed) throw new Exception("Cápsula");
        Shape(0);
        DrawWeek(new DateTime(2027,1,1));
        if(Get<System.Windows.Controls.Primitives.UniformGrid>("week").Children.Count!=7) throw new Exception("Calendario");
        DrawWeek(DateTime.Today);
        Widget(1);
        shelfFiles.Add("Ejemplo.txt");DrawShelf();
        if(Get<StackPanel>("shelf").Children.Count!=1) throw new Exception("Bandeja");
        shelfFiles.Clear(); DrawShelf();
        Widget(2);
        if(Get<StackPanel>("timerView").Visibility!=Visibility.Visible) throw new Exception("Enfoque");
        Widget(0);
        if(MonitorLight.Target(29,3,null)!=32 || MonitorLight.Target(99,3,null)!=100 ||
            MonitorLight.Target(1,-3,null)!=0 || MonitorLight.Target(29,0,66)!=66)
            throw new Exception("Límites del brillo");
        int originalPlacement=placement;
        bool wasOpen=expanded;
        Expand(false);
        for(int side=1;side<=2;side++) {
            SetPlacement(side);
            ShowInlineVolume();
            DrawLevel(29,true);
            if(!LightVisible || Get<TextBlock>("sideSound").Text!="\uE706") throw new Exception("Indicador de brillo");
            DrawLevel(65);
            if(!InlineVolume || Get<StackPanel>("sideTools").IsVisible || Get<Border>("sideFill").Height!=97.5 ||
                LevelAt(-1,150)!=100 || LevelAt(75,150)!=50 || LevelAt(151,150)!=0) throw new Exception("Volumen integrado");
            RestoreSideTools();
            if(!Get<StackPanel>("sideTools").IsVisible) throw new Exception("Restauración lateral");
        }
        SetPlacement(originalPlacement);Expand(wasOpen);
        DrawLevel(65);
        if(Math.Abs(volumeFill.Height-107.9)>0.01 || volumeNumber.Text!="65") throw new Exception("Volumen lateral");
    }
    void InitWidgets() {
        Get<Button>("calendarTab").Click+=delegate {Widget(0);};
        Get<Button>("filesTab").Click+=delegate {Widget(1);};
        Get<Button>("timerTab").Click+=delegate {Widget(2);};
        Get<Button>("earlier").Click+=delegate {DrawWeek(calendarDay.AddDays(-7));};
        Get<Button>("later").Click+=delegate {DrawWeek(calendarDay.AddDays(7));};
        Get<Button>("today").Click+=delegate {DrawWeek(DateTime.Today);};
        DrawWeek(DateTime.Today);Widget(0);
        pill.AllowDrop=true;
        pill.PreviewDragOver+=delegate(object sender,DragEventArgs e) {
            if(!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Handled=true;e.Effects=e.AllowedEffects&DragDropEffects.Copy;
            if(!expanded) Expand(true);
            hoverTimer.Stop();
            if(Get<Grid>("filesView").Visibility!=Visibility.Visible) Widget(1);
        };
        pill.Drop+=delegate(object sender,DragEventArgs e) {
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths==null) return;
            e.Handled=true;e.Effects=DragDropEffects.Copy;
            foreach(string path in paths) if(!shelfFiles.Contains(path)) shelfFiles.Add(path);
            DrawShelf();
        };
        window.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
            if(!reading && !concealed && pill.IsMouseOver && (!expanded || Get<Grid>("header").IsMouseOver))
                LevelWheel(sender,e);
        };
        SetupVolumeHud();
        SetupPremium();SetupHub();
    }
    void DrawShelf() {
        Get<TextBlock>("miniCount").Text=shelfFiles.Count>99?"99+":shelfFiles.Count.ToString();
        ArrangeMinis();
        var shelf=Get<StackPanel>("shelf");
        shelf.Children.Clear();
        Get<StackPanel>("emptyShelf").Visibility=shelfFiles.Count==0?Visibility.Visible:Visibility.Collapsed;
        Get<Button>("filesTab").ToolTip=shelfFiles.Count==0?"Bandeja":"Arch. "+shelfFiles.Count;
        foreach(string path in shelfFiles) {
            var row=new DockPanel{Margin=new Thickness(0,1,0,2)};
            var remove=new Button{Content="×",Width=25,Height=25,FontSize=16,ToolTip="Quitar de la bandeja"};
            remove.Click+=delegate {shelfFiles.Remove(path);DrawShelf();};
            DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
            var label=new TextBlock{Text=Path.GetFileName(path),TextTrimming=TextTrimming.CharacterEllipsis,Width=154,FontSize=12};
            var item=new Button{Content=label,Width=178,Height=32,ToolTip=path,Background=Ink("#25252C")};
            var options=new ContextMenu();
            var copy=new MenuItem{Header="Copiar archivo"};
            var locate=new MenuItem{Header="Mostrar en el Explorador"};
            var paste=new MenuItem{Header="Copiar ruta"};
            Action<bool> put=delegate(bool asText) {
                try {
                    if(asText) Clipboard.SetText(path);
                    else {
                        var files=new System.Collections.Specialized.StringCollection();
                        files.Add(path);Clipboard.SetFileDropList(files);
                        CopyActivity("Portapapeles");
                    }
                } catch(Exception ex) {MessageBox.Show(ex.Message,"Isla");}
            };
            copy.Click+=delegate {put(false);};paste.Click+=delegate {put(true);};
            locate.Click+=delegate {
                if(File.Exists(path)||Directory.Exists(path)) System.Diagnostics.Process.Start("explorer.exe","/select,\""+path+"\"");
                else MessageBox.Show("El archivo ya no está en esta ubicación.","Isla");
            };
            options.Items.Add(copy);options.Items.Add(paste);options.Items.Add(locate);
            options.Opened+=delegate {shelfMenu=true;};
            options.Closed+=delegate {shelfMenu=false;};
            item.ContextMenu=options;
            item.Click+=delegate {options.PlacementTarget=item;options.IsOpen=true;};
            Point start=new Point();
            item.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){start=e.GetPosition(item);};
            item.PreviewMouseMove+=delegate(object sender,MouseEventArgs e) {
                if(e.LeftButton!=MouseButtonState.Pressed || !item.IsMouseCaptured || (e.GetPosition(item)-start).Length<6) return;
                item.ReleaseMouseCapture();
                if(DragDrop.DoDragDrop(item,new DataObject(DataFormats.FileDrop,new string[]{path}),DragDropEffects.Copy)==DragDropEffects.Copy)
                    CopyActivity("Enviado al destino");
            };
            row.Children.Add(item);shelf.Children.Add(row);
        }
    }
}
