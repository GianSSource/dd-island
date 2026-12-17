using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Screen=System.Windows.Forms.Screen;
using PixelPoint=System.Drawing.Point;

partial class Isla {
    Screen display=Screen.PrimaryScreen;
    MenuItem screens;
    int scaleIndex=1;
    string preferredDisplay;
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(PixelPoint point,uint flags);
    [DllImport("shcore.dll")] static extern int GetScaleFactorForMonitor(IntPtr monitor,out int factor);
    static double Dip {get {return SystemParameters.PrimaryScreenWidth/Screen.PrimaryScreen.Bounds.Width;}}
    static Rect ToDips(System.Drawing.Rectangle r,double ratio) {
        return new Rect(r.Left*ratio,r.Top*ratio,r.Width*ratio,r.Height*ratio);
    }
    Rect DesktopArea {get {return ToDips(display.WorkingArea,Dip);}}
    IntPtr DisplayHandle {
        get {
            var b=display.Bounds;
            return MonitorFromPoint(new PixelPoint(b.Left+b.Width/2,b.Top+b.Height/2),0);
        }
    }
    static double FitSize(Rect area,double requested) {
        return Math.Min(requested,Math.Min(area.Width/660,area.Height/293));
    }
    void FitDisplay() {
        double ratio=1;
        int factor;
        if(!display.Primary && GetScaleFactorForMonitor(DisplayHandle,out factor)==0 && factor>0)
            ratio=factor*Dip/100;
        double size=FitSize(DesktopArea,(.85+.15*scaleIndex)*ratio);
        Get<Grid>("stage").LayoutTransform=new ScaleTransform(size,size);
        window.Width=660*size;window.Height=293*size;
    }
    string Profile {get {return settings+@"\Displays\"+display.DeviceName.Substring(display.DeviceName.LastIndexOf('\\')+1);}}
    int DisplayValue(string key,int fallback) {
        object value=Registry.GetValue(Profile,key,null);
        return value is int?(int)value:fallback;
    }
    void SaveDisplay() {
        preferredDisplay=display.DeviceName;
        Registry.SetValue(settings,"Monitor",preferredDisplay);
        Registry.SetValue(Profile,"Dock",placement);
        Registry.SetValue(Profile,"Position",alignment);
        Registry.SetValue(Profile,"Scale",scaleIndex);
        Registry.SetValue(Profile,"FreeX",(int)Math.Round(freeX*10000));
        Registry.SetValue(Profile,"FreeY",(int)Math.Round(freeY*10000));
    }
    void MarkChoice(string key,int selectedIndex) {
        int i=0;
        foreach(MenuItem entry in choicesMenu[key].Items) entry.IsChecked=i++==selectedIndex;
    }
    void LoadDisplay(Screen next,bool first) {
        display=next;
        int dock=(int)Clamp(DisplayValue("Dock",first?placement:0),0,3);
        alignment=(int)Clamp(DisplayValue("Position",first?alignment:1),0,2);
        scaleIndex=(int)Clamp(DisplayValue("Scale",first?scaleIndex:1),0,2);
        freeX=Clamp(DisplayValue("FreeX",first?(int)Math.Round(freeX*10000):5000)/10000.0,0,1);
        freeY=Clamp(DisplayValue("FreeY",first?(int)Math.Round(freeY*10000):3000)/10000.0,0,1);
        MarkChoice("Dock",dock);MarkChoice("Scale",scaleIndex);MarkChoice("Position",alignment);
        FitDisplay();SetPlacement(dock);
        if(volumeHud!=null) volumeHud.Hide();
    }
    bool displayRefreshPending;
    static int PreferredIndex(string[] names,string preferred,int primary) {
        int index=Array.IndexOf(names,preferred);
        return index<0?primary:index;
    }
    void RefreshDisplays() {
        if(screens==null) return;
        if(prepared) {displayRefreshPending=true;return;}
        displayRefreshPending=false;
        var list=Screen.AllScreens;
        if(list.Length==0) return;
        int primary=Math.Max(0,Array.FindIndex(list,s=>s.Primary));
        var next=list[PreferredIndex(Array.ConvertAll(list,s=>s.DeviceName),preferredDisplay,primary)];
        LoadDisplay(next,screens.Items.Count==0 && String.IsNullOrEmpty(preferredDisplay));
        screens.Items.Clear();
        for(int i=0;i<list.Length;i++) {
            Screen target=list[i];
            var item=new MenuItem{Header="Pantalla "+(i+1)+(target.Primary?" · Principal":""),Tag=target.DeviceName,
                ToolTip=target.Bounds.Width+" × "+target.Bounds.Height};
            item.Click+=delegate {
                LoadDisplay(target,false);SaveDisplay();MarkDisplay();
                revealUntil=DateTime.UtcNow.AddSeconds(3);CheckFullscreen();
            };
            screens.Items.Add(item);
        }
        MarkDisplay();
        if(dashboard!=null && section==1) RenderSection();
    }
    void MarkDisplay() {
        foreach(MenuItem item in screens.Items) item.IsChecked=(string)item.Tag==display.DeviceName;
    }
    void SetupDisplays(ContextMenu menu) {
        preferredDisplay=Registry.GetValue(settings,"Monitor",null) as string;
        screens=new MenuItem{Header="Monitor"};
        choicesMenu["Screen"]=screens;menu.Items.Add(screens);
        RefreshDisplays();
    }
    void FollowPointer(Point p) {
        var target=Screen.FromPoint(new PixelPoint((int)Math.Round(p.X),(int)Math.Round(p.Y)));
        if(target.DeviceName==display.DeviceName) return;
        display=target;
        previousX=Clamp(DisplayValue("FreeX",5000)/10000.0,0,1);
        previousY=Clamp(DisplayValue("FreeY",3000)/10000.0,0,1);
        alignment=(int)Clamp(DisplayValue("Position",1),0,2);
        scaleIndex=(int)Clamp(DisplayValue("Scale",1),0,2);
        MarkChoice("Scale",scaleIndex);MarkChoice("Position",alignment);
        FitDisplay();MarkDisplay();volumeHud.Hide();
    }
    void TestDisplays() {
        if(PreferredIndex(new[]{"A"},"B",0)!=0 || PreferredIndex(new[]{"A","B"},"B",0)!=1 ||
           PreferredIndex(new[]{"B","A"},"B",1)!=0) throw new Exception("Reconexión de monitor");
        var left=ToDips(new System.Drawing.Rectangle(-1920,-180,1920,1080),.8);
        var above=ToDips(new System.Drawing.Rectangle(0,-1440,2560,1440),.5);
        if(left.Right!=0 || left.Top!=-144 || above.Bottom!=0 || FitSize(left,1.25)!=1.25 ||
           FitSize(new Rect(0,0,330,400),1)!=.5 || screens.Items.Count!=Screen.AllScreens.Length)
            throw new Exception("Geometría multimonitor");
    }
}
