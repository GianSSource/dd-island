using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Json=System.Web.Script.Serialization.JavaScriptSerializer;

partial class Isla {
    readonly string[] profileNames={"Personal","Trabajo","Estudio","Juegos","Multimedia"};
    readonly string[] choiceKeys={"Skin","Color","Motion","Shape"};
    int profile,baseOpacity=100,hazeRadius;
    int[][] profiles;
    MenuItem shortcutOption=new MenuItem{IsCheckable=true};
    MenuItem[] Flags() {return new[]{glowItem,albumItem,hoverOption,miniOption,hudOption,smartOption,fullOption};}
    public class Presets {
        public int Version {get;set;}
        public int[][] Profiles {get;set;}
    }
    int[] Snapshot() {
        int flags=0;
        var items=Flags();
        for(int i=0;i<items.Length;i++) if(items[i].IsChecked) flags|=1<<i;
        int color=0;
        foreach(MenuItem item in choicesMenu["Color"].Items) {if(item.IsChecked) break;color++;}
        return new[]{skin,color,motion,shapeChoice,glassOpacity,(customBase.R<<16)|(customBase.G<<8)|customBase.B,baseOpacity,hazeRadius,flags};
    }
    int[][] Defaults() {
        return new[]{Snapshot(),
            new[]{0,1,3,0,87,0x274C43,100,0,124},
            new[]{3,2,1,1,87,0x563A32,97,0,88},
            new[]{1,0,3,1,87,0x392558,100,0,96},
            new[]{2,0,2,1,89,0x412E61,100,24,95}};
    }
    static string Encode(int[][] data) {
        return new Json().Serialize(new Presets{Version=2,Profiles=data});
    }
    static int[][] Decode(string text) {
        var data=new Json{MaxJsonLength=16384,RecursionLimit=8}.Deserialize<Presets>(text);
        if(data==null || data.Version!=2 || data.Profiles==null || data.Profiles.Length!=5) throw new InvalidDataException();
        int[] min={0,0,0,0,72,0,70,0,0},max={3,2,3,1,98,0xffffff,100,40,127};
        foreach(var p in data.Profiles) {
            if(p==null || p.Length!=min.Length) throw new InvalidDataException();
            for(int i=0;i<p.Length;i++) if(p[i]<min[i] || p[i]>max[i]) throw new InvalidDataException();
        }
        return data.Profiles;
    }
    void StoreProfiles() {
        profiles[profile]=Snapshot();
        Registry.SetValue(settings,"Profiles2",Encode(profiles));
        Registry.SetValue(settings,"CurrentProfile",profile);
    }
    void ChooseProfile(int index,bool remember=true) {
        if(remember) profiles[profile]=Snapshot();
        profile=index;
        var p=profiles[index];
        glassOpacity=p[4];customBase=Color.FromRgb((byte)(p[5]>>16),(byte)(p[5]>>8),(byte)p[5]);
        baseOpacity=p[6];hazeRadius=p[7];
        Registry.SetValue(settings,"CustomBase",p[5]);Registry.SetValue(settings,"GlassOpacity",glassOpacity);
        Registry.SetValue(settings,"BaseOpacity",baseOpacity);Registry.SetValue(settings,"Haze",hazeRadius);
        for(int i=0;i<choiceKeys.Length;i++)
            ((MenuItem)choicesMenu[choiceKeys[i]].Items[p[i]]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var items=Flags();
        for(int i=0;i<items.Length;i++) {
            bool on=(p[8]&(1<<i))!=0;
            if(on==items[i].IsChecked) continue;
            items[i].IsChecked=on;
            items[i].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        Accent(theme);StoreProfiles();
        if(dashboard!=null) RenderSection();
    }
    void RefreshHaze() {
        var image=Get<Image>("haze");
        image.Source=hazeRadius>0 && albumAccent!=null?((ImageBrush)window.FindName("cover")).ImageSource:null;
        image.Visibility=image.Source==null?Visibility.Collapsed:Visibility.Visible;
        image.Effect=image.Source==null?null:new BlurEffect{Radius=hazeRadius};
    }
    void ProfileAppearance() {
        ProfileRange("Opacidad de la isla",70,100,baseOpacity,delegate(int n) {
            baseOpacity=n;ApplySurface(skin);Registry.SetValue(settings,"BaseOpacity",n);
        });
        ProfileRange("Desenfoque de portada",0,40,hazeRadius,delegate(int n) {
            hazeRadius=n;RefreshHaze();Registry.SetValue(settings,"Haze",n);
        });
    }
    void ProfileRange(string title,int min,int max,int value,Action<int> apply) {
        var slider=new Slider{Width=130,Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
        var label=new TextBlock{Width=38,Text=value.ToString(),TextAlignment=TextAlignment.Right};
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        row.Children.Add(slider);row.Children.Add(label);
        slider.ValueChanged+=delegate {int n=(int)slider.Value;label.Text=n.ToString();apply(n);};
        AddCard(title,row);
    }
    void TransferProfiles(bool export) {
        try {
            FileDialog dialog=export?(FileDialog)new SaveFileDialog{FileName="Isla-perfiles.json"}:new OpenFileDialog();
            dialog.Filter="Perfiles de Isla|*.json";
            if(dialog.ShowDialog(dashboard)!=true) return;
            if(export) {
                StoreProfiles();File.WriteAllText(dialog.FileName,Encode(profiles));
            } else {
                if(new FileInfo(dialog.FileName).Length>16384) throw new InvalidDataException();
                var imported=Decode(File.ReadAllText(dialog.FileName));
                if(MessageBox.Show(dashboard,"¿Reemplazar los cinco perfiles con los del archivo?","Isla",MessageBoxButton.YesNo)!=MessageBoxResult.Yes) return;
                profiles=imported;ChooseProfile(profile,false);
            }
        } catch(Exception) {MessageBox.Show(dashboard,"No se pudo procesar el archivo de perfiles.","Isla");}
    }
    void RenderProfiles() {
        var row=new WrapPanel();
        for(int i=0;i<profileNames.Length;i++) {
            int target=i;
            var b=ToolAction(profileNames[i],delegate {ChooseProfile(target);});
            b.Margin=new Thickness(2,3,2,3);
            if(i==profile) {b.Background=Ink("#C5B8FF");b.Foreground=Ink("#17151E");}
            row.Children.Add(b);
        }
        body.Children.Add(row);
        AddCard("Perfil activo · "+profileNames[profile],ToolAction("Personalizar",delegate {section=1;RenderSection();}),
            "Cada perfil guarda tema, color, forma, movimiento, brillo del borde, miniislas, controles laterales y ocultación. La posición depende del monitor.");
        Switch("Atajos globales",shortcutOption,"Ctrl + Alt + Mayús con 1 a 5 elige un perfil en orden. I muestra u oculta Isla. P abre Perfiles.");
        var files=new StackPanel{Orientation=Orientation.Horizontal};
        files.Children.Add(ToolAction("Exportar",delegate {TransferProfiles(true);}));
        files.Children.Add(ToolAction("Importar",delegate {TransferProfiles(false);}));
        AddCard("Archivo JSON",files,"Solo incluye los cinco perfiles. Excluye notas, portapapeles, historial y datos de pantalla.");
    }
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    readonly uint[] keys={49,50,51,52,53,73,80};
    IntPtr shortcutHandle;
    int registered;
    void ReleaseKeys() {
        while(registered>0) UnregisterHotKey(shortcutHandle,4200+--registered);
    }
    void SetKeys() {
        ReleaseKeys();
        if(shortcutOption.IsChecked) {
            for(int i=0;i<keys.Length;i++) {
                if(!RegisterHotKey(shortcutHandle,4200+i,0x4007,keys[i])) {
                    ReleaseKeys();shortcutOption.IsChecked=false;
                    MessageBox.Show("Otro programa usa uno de los atajos. Se desactivaron los atajos de Isla.","Isla");
                    break;
                }
                registered++;
            }
        }
        Registry.SetValue(settings,"ProfileKeys",shortcutOption.IsChecked?1:0);
    }
    IntPtr ProfileShortcut(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if(msg!=0x312) return IntPtr.Zero;
        int i=w.ToInt32()-4200;
        if(i<0 || i>=registered || prepared) return IntPtr.Zero;
        handled=true;
        if(i<5) ChooseProfile(i);
        else if(i==5) {if(window.IsVisible && !concealed) window.Hide();else Show();}
        else OpenPanel(6);
        return IntPtr.Zero;
    }
    void SetupProfiles(ContextMenu menu) {
        profile=(int)Clamp((int)(Registry.GetValue(settings,"CurrentProfile",0)??0),0,4);
        baseOpacity=(int)Clamp((int)(Registry.GetValue(settings,"BaseOpacity",100)??100),70,100);
        hazeRadius=(int)Clamp((int)(Registry.GetValue(settings,"Haze",0)??0),0,40);
        ApplySurface(skin);
        try {profiles=Decode((string)Registry.GetValue(settings,"Profiles2",""));}
        catch(Exception) {profiles=Defaults();}
        profiles[profile]=Snapshot();
        var link=new MenuItem{Header="Perfiles"};
        link.Click+=delegate {OpenPanel(6);};menu.Items.Add(link);
        shortcutOption.IsChecked=Preference("ProfileKeys");
        shortcutOption.Click+=delegate {SetKeys();};
        window.SourceInitialized+=delegate {
            shortcutHandle=new WindowInteropHelper(window).Handle;
            HwndSource.FromHwnd(shortcutHandle).AddHook(ProfileShortcut);
            if(shortcutOption.IsChecked) SetKeys();
        };
        window.Closing+=delegate {ReleaseKeys();StoreProfiles();};
    }
    void TestProfiles() {
        var copy=Decode(Encode(Defaults()));
        if(copy[0][0]!=skin || copy[4][7]!=24) throw new Exception("Perfiles");
        copy[2][1]=50;
        try {Decode(Encode(copy));} catch(InvalidDataException) {return;}
        throw new Exception("Validación de perfiles");
    }
}
