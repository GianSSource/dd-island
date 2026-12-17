using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Isla {
    // A layered, mouse-transparent tool window. No monitor or gamma settings are written.
    sealed class Tint : Forms.Form {
        const int Layered=0x80000, Transparent=0x20, NoActivate=0x8000000, ToolWindow=0x80;
        protected override bool ShowWithoutActivation {get {return true;}}
        protected override Forms.CreateParams CreateParams {
            get {
                var p=base.CreateParams;
                p.ExStyle|=Layered|Transparent|NoActivate|ToolWindow;
                return p;
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="GetWindowLongW")]
        static extern int Style(IntPtr handle,int index);
        public bool PassThrough {get {
            const int mask=Layered|Transparent|NoActivate;
            return (Style(Handle,-20)&mask)==mask;
        }}
        public Tint(System.Drawing.Rectangle screen) {
            FormBorderStyle=Forms.FormBorderStyle.None;
            StartPosition=Forms.FormStartPosition.Manual;
            AutoScaleMode=Forms.AutoScaleMode.None;
            ShowInTaskbar=false;
            TopMost=true;
            BackColor=System.Drawing.Color.FromArgb(255,139,32);
            Opacity=0;
            Bounds=screen;
        }
    }
    readonly List<Tint> tints=new List<Tint>();
    readonly DispatcherTimer fadeTint=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
    double targetTint, currentTint, startTint;
    int warmth;
    bool tintReady;
    readonly System.Diagnostics.Stopwatch transition=new System.Diagnostics.Stopwatch();
    void ClearTint() {
        fadeTint.Stop();
        foreach(var tint in tints) tint.Dispose();
        tints.Clear();
        currentTint=targetTint=0;
    }
    void DrawTint(double opacity) {
        currentTint=opacity;
        foreach(var tint in tints) tint.Opacity=opacity;
        if(opacity==0) ClearTint();
    }
    void ApplyTint() {
        if(!tintReady) return;
        double target=reading && window.IsVisible?warmth*0.003:0;
        if(target==targetTint) return;
        if(target>0 && tints.Count==0) {
            try {
                foreach(var screen in Forms.Screen.AllScreens) {
                    var layer=new Tint(screen.Bounds);
                    tints.Add(layer);
                    layer.Show();
                    layer.Bounds=screen.Bounds;
                }
            } catch(Exception e) {
                ClearTint();
                System.Diagnostics.Debug.WriteLine(e);
                return;
            }
        }
        targetTint=target;
        startTint=currentTint;
        if(!SystemParameters.ClientAreaAnimation) {DrawTint(target);return;}
        transition.Restart();
        fadeTint.Start();
    }
    void DisplayChanged(object sender,EventArgs args) {
        window.Dispatcher.BeginInvoke(new Action(delegate {RefreshDisplays();ClearTint();ApplyTint();}));
    }
    async System.Threading.Tasks.Task TestTint() {
        var menu=new ContextMenu();
        SetupTint(menu,true);
        var group=(MenuItem)menu.Items[0];
        try {
            SetModes(false,true,0,false);
            if(tints.Count!=0) throw new Exception("Filtro activo al 0 %");
            ((MenuItem)group.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await System.Threading.Tasks.Task.Delay(550);
            if(tints.Count!=Forms.Screen.AllScreens.Length || Math.Abs(currentTint-0.075)>0.001)
                throw new Exception("Intensidad o pantallas incorrectas");
            foreach(var layer in tints) {
                if(!layer.Visible || !layer.TopMost || layer.ShowInTaskbar || !layer.PassThrough)
                    throw new Exception("Capa de lectura incorrecta");
            }
            SetModes(false,false,0,false);
            await System.Threading.Tasks.Task.Delay(550);
            if(tints.Count!=0 || currentTint!=0 || fadeTint.IsEnabled) throw new Exception("Filtro residual");
        } finally {
            ClearTint();
            warmth=0;
            SetModes(false,false,0,false);
            Expand(true);
        }
    }
    void SetupTint(ContextMenu menu,bool test=false) {
        warmth=test?0:Math.Max(0,Math.Min(100,(int)(Registry.GetValue(settings,"ReadingWarmth",45)??45)));
        var group=new MenuItem();
        var slider=new Slider{Minimum=0,Maximum=100,Value=warmth,Width=175,SmallChange=1,LargeChange=10,IsMoveToPointEnabled=true};
        if(!test) warmthControl=slider;
        var label=new TextBlock{Margin=new Thickness(0,2,0,5)};
        var box=new StackPanel{Margin=new Thickness(2,4,2,4)};
        box.Children.Add(label);box.Children.Add(slider);
        string[] names={"Sin filtro","Suave","Intermedia","Intensa"};
        int[] values={0,25,45,75};
        foreach(int level in values) {
            var option=new MenuItem{Header=names[group.Items.Count],StaysOpenOnClick=true};
            option.Click+=delegate {slider.Value=level;};
            group.Items.Add(option);
        }
        group.Items.Add(new Separator());
        group.Items.Add(new MenuItem{Header=box,StaysOpenOnClick=true});
        Action refresh=delegate {
            group.Header="Pantalla cálida · "+warmth+" %";
            label.Text="Intensidad en lectura · "+warmth+" %";
            for(int i=0;i<values.Length;i++) ((MenuItem)group.Items[i]).IsChecked=values[i]==warmth;
        };
        slider.ValueChanged+=delegate {
            warmth=(int)Math.Round(slider.Value);
            refresh();ApplyTint();
        };
        group.SubmenuClosed+=delegate {
            if(!test) Registry.SetValue(settings,"ReadingWarmth",warmth);
        };
        refresh();menu.Items.Add(group);
        fadeTint.Tick+=delegate {
            double t=Math.Min(1,transition.Elapsed.TotalMilliseconds/450);
            if(t>=1) {fadeTint.Stop();DrawTint(targetTint);return;}
            DrawTint(startTint+(targetTint-startTint)*t*t*(3-2*t));
        };
        window.IsVisibleChanged+=delegate {if(window.IsVisible) ApplyTint();else ClearTint();};
        SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        window.Closed+=delegate {
            tintReady=false;
            SystemEvents.DisplaySettingsChanged-=DisplayChanged;
            ClearTint();
        };
        tintReady=true;
    }
}
