using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Isla {
    readonly string[] skins={"Clásico","AMOLED","Cristal","Personal"};
    int skin,glassOpacity;
    Color customBase;
    MenuItem glowItem,albumItem;
    Brush albumAccent;
    Brush Surface(int index) {
        if(index==0) return Ink("#050506");
        if(index==1) return Brushes.Black;
        if(index==2) {
            var gradient=new LinearGradientBrush();
            gradient.StartPoint=new Point(0,0);gradient.EndPoint=new Point(0.9,1);
            byte alpha=(byte)Math.Round(255*glassOpacity/100.0);
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(alpha,48,46,70),0));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(alpha,19,23,37),0.52));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(alpha,28,43,50),1));
            return gradient;
        }
        double scale=70.0/Math.Max(70,(int)Math.Max(customBase.R,Math.Max(customBase.G,customBase.B)));
        return new SolidColorBrush(Color.FromRgb((byte)(customBase.R*scale),(byte)(customBase.G*scale),(byte)(customBase.B*scale)));
    }
    void ApplySurface(int index) {
        skin=index;
        var surface=Surface(skin);
        if(baseOpacity<100) {surface=surface.Clone();surface.Opacity=baseOpacity/100.0;}
#if RUST_CORE
        if(shadowPlate!=null) shadowPlate.Background=surface;
        else
#endif
        pill.Background=surface;
        var gradient=surface as LinearGradientBrush;
        Brush edge=gradient==null?surface:new SolidColorBrush(gradient.GradientStops[0].Color);
        Get<System.Windows.Shapes.Path>("earLeft").Fill=Get<System.Windows.Shapes.Path>("earRight").Fill=edge;
        UpdateGlow();
    }
    void UpdateGlow() {
        var rim=Get<Border>("rim");
        UIElement target=pill;
#if RUST_CORE
        UpdateShadowLayer();
        if(shadowLayer!=null) target=shadowLayer;
#endif
        var shadow=(DropShadowEffect)target.Effect;
        if(shadow.IsFrozen) {shadow=shadow.Clone();target.Effect=shadow;}
        bool luminous=glowItem!=null && glowItem.IsChecked && !reading;
        Brush light=dismiss.IsEnabled?Get<TextBlock>("status").Foreground:accent;
        var tone=light as SolidColorBrush;
        var c=tone==null?Colors.Lavender:tone.Color;
        shadow.Color=luminous?c:Colors.Black;
        shadow.ShadowDepth=luminous?0:3;
        shadow.BlurRadius=luminous?20:13;
        shadow.Opacity=luminous?(dismiss.IsEnabled?0.78:0.46):skin==1?0:0.32;
        rim.CornerRadius=pill.CornerRadius;
        rim.BorderThickness=new Thickness(1,docked?0:1,1,1);
        rim.BorderBrush=luminous?new SolidColorBrush(Color.FromArgb(180,c.R,c.G,c.B)):skin==2?Ink("#51FFFFFF"):Brushes.Transparent;
    }
    void SkinMenu(ContextMenu menu) {
        glassOpacity=Math.Max(72,Math.Min(98,(int)(Registry.GetValue(settings,"GlassOpacity",87)??87)));
        var rgb=(int)(Registry.GetValue(settings,"CustomBase",0x482E5E)??0x482E5E);
        customBase=Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
        glowItem=new MenuItem{Header="Borde luminoso",IsCheckable=true,IsChecked=Preference("Glow")};
        glowItem.Click+=delegate {Registry.SetValue(settings,"Glow",glowItem.IsChecked?1:0);UpdateGlow();};
        albumItem=new MenuItem{Header="Color de la portada",IsCheckable=true,IsChecked=(int)(Registry.GetValue(settings,"AlbumAccent",1)??1)==1};
        albumItem.Click+=delegate {Registry.SetValue(settings,"AlbumAccent",albumItem.IsChecked?1:0);Accent(theme);};
        Choice(menu,"Skin","Tema",skins,ApplySurface,0);
        menu.Items.Add(glowItem);menu.Items.Add(albumItem);
    }
    void ChangeBase() {
        using(var dialog=new Forms.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb(customBase.R,customBase.G,customBase.B)}) {
            if(dialog.ShowDialog()!=Forms.DialogResult.OK) return;
            var c=dialog.Color;
            customBase=Color.FromRgb(c.R,c.G,c.B);
            Registry.SetValue(settings,"CustomBase",c.ToArgb()&0xFFFFFF);
            ApplySurface(3);RenderSection();
        }
    }
    void ThemeCards() {
        var row=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new Thickness(0,0,0,12)};
        for(int i=0;i<skins.Length;i++) {
            int index=i;
            var content=new StackPanel();
            var sample=new Border{Width=68,Height=26,CornerRadius=new CornerRadius(13),Background=Surface(i),BorderBrush=Ink("#44FFFFFF"),BorderThickness=new Thickness(1)};
            var strip=new Grid{Margin=new Thickness(9,0,9,0)};
            strip.Children.Add(new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=accent,HorizontalAlignment=HorizontalAlignment.Left});
            strip.Children.Add(new TextBlock{Text="12:30",Foreground=Brushes.White,FontSize=10,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center});
            sample.Child=strip;content.Children.Add(sample);
            content.Children.Add(new TextBlock{Text=skins[i],HorizontalAlignment=HorizontalAlignment.Center,FontSize=12,Margin=new Thickness(0,7,0,0)});
            var b=new Button{Content=content,Margin=new Thickness(2,0,2,0),Padding=new Thickness(2,11,2,9),Background=skin==i?PanelTint():Ink("#24252D")};
            System.Windows.Automation.AutomationProperties.SetName(b,"Tema "+skins[i]);
            b.Click+=delegate {
                ((MenuItem)choicesMenu["Skin"].Items[index]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                RenderSection();
            };
            row.Children.Add(b);
        }
        body.Children.Add(row);
        if(skin==2) {
            var range=new Slider{Width=155,Minimum=72,Maximum=98,Value=glassOpacity,IsMoveToPointEnabled=true};
            var value=new TextBlock{Text=glassOpacity+" %",Width=48,TextAlignment=TextAlignment.Right};
            var controls=new StackPanel{Orientation=Orientation.Horizontal};
            controls.Children.Add(range);controls.Children.Add(value);
            range.ValueChanged+=delegate {
                glassOpacity=(int)Math.Round(range.Value);value.Text=glassOpacity+" %";
                ApplySurface(2);Registry.SetValue(settings,"GlassOpacity",glassOpacity);
            };
            AddCard("Opacidad del fondo",controls);
        }
        if(skin==3) {
            var edit=new Button{Content="Elegir color",Background=Surface(3)};
            edit.Click+=delegate {ChangeBase();};
            AddCard("Fondo personalizado",edit,"Los tonos claros se oscurecen para mantener el texto legible.");
        }
    }
    void TestSkins() {
        int saved=skin;
        bool light=glowItem.IsChecked;
        bool open=expanded, pin=pinned;
        glowItem.IsChecked=true;
        for(int i=0;i<skins.Length;i++) {
            ApplySurface(i);
            var actual=pill.Background;
#if RUST_CORE
            if(shadowPlate!=null) actual=shadowPlate.Background;
#endif
            if(actual==null || expanded!=open || pinned!=pin) throw new Exception("Estado al cambiar el tema");
            if(i==2 && !(actual is LinearGradientBrush)) throw new Exception("Cristal");
            if(i==1 && baseOpacity==100 && actual!=Brushes.Black) throw new Exception("AMOLED");
        }
        glowItem.IsChecked=light; ApplySurface(saved);
    }
}
