using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

partial class Isla {
    bool reading, dnd;
    bool Quiet {get {return reading || dnd;}}
    long quietUntil;
    int modeRevision;
    MenuItem quietOption, readingOption;
    void SetupModes(ContextMenu menu) {
        quietOption=new MenuItem{Header="No molestar",IsCheckable=true};
        readingOption=new MenuItem{Header="Modo lectura",IsCheckable=true};
        quietOption.Click+=delegate {SetModes(!dnd,reading,0);};
        readingOption.Click+=delegate {SetModes(dnd,!reading,quietUntil);};
        Get<Button>("moon").Click+=delegate {SetModes(!dnd,reading,0);};
        Get<Button>("book").Click+=delegate {SetModes(dnd,!reading,quietUntil);};
        menu.Items.Add(quietOption);
        var periods=new MenuItem{Header="Silenciar durante…"};
        foreach(int minutes in new[]{15,30,60,120}) {
            var choice=new MenuItem{Header=minutes+" minutos"};
            choice.Click+=delegate {SetModes(true,reading,DateTime.UtcNow.AddMinutes(minutes).Ticks);};
            periods.Items.Add(choice);
        }
        menu.Items.Add(periods);
        menu.Items.Add(readingOption);
        SetupTint(menu);
        menu.Items.Add(new Separator());
        long until=(long)(Registry.GetValue(settings,"QuietUntil",0L)??0L);
        if(until<0 || until>DateTime.MaxValue.Ticks) until=0;
        bool enabled=Preference("DoNotDisturb") && (until==0 || until>DateTime.UtcNow.Ticks);
        SetModes(enabled,Preference("Reading"),enabled?until:0,false);
    }
    void SetModes(bool silence,bool read,long until,bool save=true) {
        bool wasQuiet=Quiet, entering=read && !reading;
        reading=read; dnd=silence; quietUntil=silence?until:0;
        if(save) {
            Registry.SetValue(settings,"DoNotDisturb",dnd?1:0);
            Registry.SetValue(settings,"Reading",reading?1:0);
            Registry.SetValue(settings,"QuietUntil",quietUntil,RegistryValueKind.QWord);
        }
        if(Quiet!=wasQuiet) {
            modeRevision++;
            if(!scanning) counts.Clear();
            if(!Quiet) {since=DateTimeOffset.Now;previous=null;}
        }
        if(Quiet && dismiss.IsEnabled) HideNotice();
        hoverTimer.Stop();
        if(quietOption!=null) {
            quietOption.IsChecked=dnd;
            quietOption.Header=quietUntil==0?"No molestar":"No molestar hasta las "+new DateTime(quietUntil,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm");
            readingOption.IsChecked=reading;
        }
        PaintMode("moon",dnd,"No molestar",Color.FromRgb(196,181,253));
        PaintMode("book",reading,"Modo lectura",Color.FromRgb(255,211,151));
        Expand(entering?false:FixedOpen || expanded);
        ApplyTint();
    }
    void PaintMode(string name,bool enabled,string label,Color color) {
        var button=Get<Button>(name);
        button.Background=new SolidColorBrush(enabled?color:Color.FromRgb(39,39,44));
        button.Foreground=enabled?Brushes.Black:Brushes.White;
        button.ToolTip=(enabled?"Desactivar ":"Activar ")+label;
        System.Windows.Automation.AutomationProperties.SetName(button,(string)button.ToolTip);
    }
    void ModeLayout() {
        bool small=reading && !expanded;
        RefreshMini();

        if(Quiet && volumeHud!=null) volumeHud.Hide();
        Get<StackPanel>("modeButtons").Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
        Get<StackPanel>("wave").Visibility=expanded || reading?Visibility.Collapsed:Visibility.Visible;
        Get<TextBlock>("power").Visibility=small?Visibility.Collapsed:Visibility.Visible;
        Get<System.Windows.Shapes.Ellipse>("dot").Visibility=Quiet?Visibility.Collapsed:Visibility.Visible;
        var mark=Get<TextBlock>("modeMark");
        mark.Text=(reading?"\uE736":"")+(dnd?"\uE708":"");
        mark.Visibility=Quiet?Visibility.Visible:Visibility.Collapsed;
        mark.Foreground=reading?Brushes.Wheat:Brushes.Plum;
        Get<StackPanel>("clockGroup").HorizontalAlignment=small?HorizontalAlignment.Center:HorizontalAlignment.Left;
        Get<Grid>("header").Height=small?32:40;
        Get<TextBlock>("clock").Foreground=small?Brushes.Wheat:Brushes.White;
        LayoutActivity();
        pill.Opacity=small?0.86:1;
#if RUST_CORE
        UpdateShadowLayer();
#endif
        if(small || concealed) pulse.Stop(); else pulse.Start();
    }
    void CheckQuietTime(bool save=true) {
        if(dnd && quietUntil>0 && DateTime.UtcNow.Ticks>=quietUntil) SetModes(false,reading,0,save);
    }
    void TestModes() {
        AppBanner("Prueba","Aviso",1,false);
        SetModes(true,false,0,false);
        if(dismiss.IsEnabled) throw new Exception("Aviso anterior visible");
        AppBanner("Prueba","Aviso",1,false);
        Notice("","Bluetooth","Prueba",Brushes.White);
        if(dismiss.IsEnabled) throw new Exception("No molestar");
        SetModes(true,true,DateTime.UtcNow.AddSeconds(-1).Ticks,false);
        CheckQuietTime(false);
        if(dnd || !reading || !Quiet || expanded || pulse.IsEnabled) throw new Exception("Lectura y vencimiento");
        double saved=remaining;
        running=true;end=DateTime.UtcNow.AddSeconds(-1);Update();
        ReceiveWeb("example.org|3|");
        if(expanded || running || remaining!=0 || dismiss.IsEnabled) throw new Exception("Aviso durante lectura");
        remaining=saved;
        Expand(true);
        if(!expanded || !pulse.IsEnabled) throw new Exception("Apertura manual");
        SetModes(true,false,0,false);
        if(!Quiet || reading) throw new Exception("Independencia de modos");
        var boundary=DateTimeOffset.Now;
        counts[1]=1;
        SetModes(false,false,0,false);
        if(since<boundary || previous!=null || counts.Count!=0) throw new Exception("Avisos pendientes");
        if(Quiet || !expanded) throw new Exception("Salida de modos");
    }
}
