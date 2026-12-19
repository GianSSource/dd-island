using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Collections.Generic;
using Microsoft.Win32;

partial class Isla {
    Window dashboard;
    StackPanel body;
    int section;
    MenuItem hoverOption,startupOption,alertOption,counterOption;
    Slider warmthControl;
    readonly Dictionary<string,MenuItem> choicesMenu=new Dictionary<string,MenuItem>();
    readonly string[] pages={"General","Apariencia","Enfoque","Avisos","Historial","Productividad","Perfiles","AI Monitor"};
    readonly string[] hints={"Elige cuándo aparece la isla en el escritorio.","Los cambios se aplican al instante.","Controla las interrupciones y la luz de la pantalla.","Elige las fuentes que pueden mostrar avisos.","Actividad reciente de esta sesión.","Notas locales y textos copiados durante esta sesión.","Cambia de ambiente sin perder tus preferencias.","Cuotas de Codex, tokens locales y presupuestos personales."};
    T UI<T>(string name) where T:FrameworkElement {return (T)dashboard.FindName(name);}
    static SolidColorBrush Ink(string hex) {return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    void CreatePanel() {
        if(dashboard==null) {
#if RUST_CORE
            dashboard=(Window)Application.LoadComponent(new Uri("/Panel.xaml",UriKind.Relative));
#else
            using(var stream=typeof(Isla).Assembly.GetManifestResourceStream("Panel.xaml"))
                dashboard=(Window)XamlReader.Load(stream);
#endif
            body=UI<StackPanel>("body");
            UI<Button>("closePanel").Content=Symbol("x",17);
            string[] icons={"sliders-horizontal","palette","focus","bell","history","notebook-pen","layers","sparkles"};
            UI<Button>("closePanel").Click+=delegate {dashboard.Close();};
            UI<Border>("dragArea").MouseLeftButtonDown+=delegate {dashboard.DragMove();};
            dashboard.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e) {
                if(e.Key==System.Windows.Input.Key.Escape) dashboard.Close();
            };
            dashboard.Closed+=delegate {resultsBox=null;dashboard=null; body=null;};
            dashboard.Activated+=delegate {if(section!=5 && section!=7) RenderSection();};
            for(int i=0;i<pages.Length;i++) {
                int index=i;
                var nav=new Button{Content=Caption(icons[i],pages[i]),HorizontalContentAlignment=HorizontalAlignment.Left,Height=40,Margin=new Thickness(0,2,0,2)};
                System.Windows.Automation.AutomationProperties.SetName(nav,pages[i]);
                nav.Click+=delegate {section=index;RenderSection();};
                UI<StackPanel>("sections").Children.Add(nav);
            }
        }
    }
    void OpenPanel(int page) {
        CreatePanel();
        section=page;
        RenderSection();
        dashboard.Show();
        dashboard.Activate();
    }
    void AddCard(string title,FrameworkElement control,string note=null) {
        var card=new Border{Background=Ink("#C21E2028"),BorderBrush=Ink("#20FFFFFF"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(16),Padding=new Thickness(16,14,16,14),Margin=new Thickness(0,0,0,9)};
        var content=new StackPanel();
        var row=new DockPanel();
        var label=new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
        if(control!=null) {DockPanel.SetDock(control,Dock.Right);row.Children.Add(control);}
        row.Children.Add(label);
        content.Children.Add(row);
        if(note!=null) content.Children.Add(new TextBlock{Text=note,TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=Ink("#BABBC6"),Margin=new Thickness(0,6,0,0)});
        card.Child=content;
        body.Children.Add(card);
    }
    MenuItem switching;
    void Switch(string label,MenuItem option,string note=null) {
        var button=new System.Windows.Controls.Primitives.ToggleButton {
            Style=(Style)dashboard.FindResource("PanelSwitch"),
            IsChecked=option.IsChecked,IsEnabled=option.IsEnabled
        };
        System.Windows.Automation.AutomationProperties.SetName(button,label);
        button.Click+=delegate {
            bool before=option.IsChecked;
            option.IsChecked=button.IsChecked==true;
            option.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var scroll=UI<ScrollViewer>("scroll");
            double offset=scroll.VerticalOffset;
            switching=before!=option.IsChecked?option:null;
            try {RenderSection();} finally {switching=null;}
            scroll.ScrollToVerticalOffset(offset);
        };
        AddCard(label,button,note);
        if(switching!=option) return;
        button.ApplyTemplate();
        button.Focus();
        if(!Animate) return;
        bool on=option.IsChecked;
        var thumb=(Border)button.Template.FindName("thumb",button);
        var rail=(Border)button.Template.FindName("rail",button);
        var shift=new TranslateTransform(on?14:0,0);
        thumb.RenderTransform=shift;
        var ease=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut};
        shift.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(on?0:14,on?14:0,MotionTime(250)){EasingFunction=ease});
        var color=((SolidColorBrush)rail.Background).Clone();
        rail.Background=color;
        color.BeginAnimation(SolidColorBrush.ColorProperty,new System.Windows.Media.Animation.ColorAnimation(
            Ink(on?"#45454E":"#0078F0").Color,color.Color,MotionTime(250)){EasingFunction=ease});
    }
    void RenderSection() {
        if(dashboard==null) return;
        resultsBox=null;wifiState=null;
        body.Children.Clear();
        UI<ScrollViewer>("scroll").ScrollToTop();
        UI<TextBlock>("pageTitle").Text=pages[section];
        UI<TextBlock>("subtitle").Text=hints[section];
        UI<TextBlock>("modeStatus").Text=reading?"Lectura activa":dnd?"No molestar":"Modo normal";
        int i=0;
        dashboard.Resources["PanelAccent"]=theme;
        UI<Border>("navMarker").Background=PanelTint();
        SlideMarker(UI<Border>("navMarker"),0,section*44);
        foreach(Button nav in UI<StackPanel>("sections").Children) {
            bool active=i++==section;
            nav.Background=Brushes.Transparent;
            nav.Foreground=active?theme:Ink("#B7B9C6");
        }
        switch(section) {
            case 0:
                Switch("Fijar isla abierta",pinOption,"La chincheta mantiene la isla visible y pausa la ocultación inteligente.");
                Switch("Ocultación inteligente",smartOption,pinned && smartHide?"En pausa hasta que desfijes la isla.":"Si tapa la ventana activa, se oculta. Acerca el cursor al borde de anclaje o a su ubicación libre para verla.");
                Switch("Ocultar en pantalla completa",fullOption,"Al salir del juego o video, la isla vuelve a aparecer.");
                Switch("Expandir al pasar el cursor",hoverOption,"Durante la lectura solo se abre con un clic.");
                Switch("Ocultar durante juegos",gameOption,"Detecta Direct3D exclusivo en esta pantalla. La chincheta mantiene la isla visible salvo que actives Ocultar en pantalla completa.");
                Switch("Uso de IA en la cápsula",usageOption,"Muestra un anillo con el porcentaje restante de la ventana corta del agente elegido en lugar de la fecha. La batería tiene prioridad.");
                Switch("Ahorro de energía",saverOption,"Reduce la frecuencia de las ondas, los contadores de mensajes y el monitor de IA. Puedes actualizar el uso de IA manualmente.");
                Switch("Iniciar con Windows",startupOption);
                break;
            case 1:
                Options("Monitor","Screen");
                Options("Animaciones","Motion");
                ThemeCards();
                ProfileAppearance();
                Switch("Borde luminoso",glowItem);
                Switch("Color de la portada",albumItem);
                Options("Ubicación","Dock");Options("Diseño","Shape");if(placement==0) Options("Posición","Position");Switch("Miniislas de actividad",miniOption,"Accesos al temporizador y a los archivos de la bandeja.");Options("Tamaño","Scale");Options("Color","Color");Switch("Volumen y brillo",hudOption,"Rueda para volumen · Mayús + rueda para brillo (DDC/CI).");break;
            case 2:
                Switch((string)quietOption.Header,quietOption);
                Switch("Modo lectura",readingOption);
                var slider=new Slider{Minimum=0,Maximum=100,Width=168,Value=warmth,IsMoveToPointEnabled=true};
                var percent=new TextBlock{Text=warmth+" %",Width=52,TextAlignment=TextAlignment.Right};
                var controls=new StackPanel{Orientation=Orientation.Horizontal};
                controls.Children.Add(slider);controls.Children.Add(percent);
                slider.ValueChanged+=delegate {
                    warmthControl.Value=slider.Value;percent.Text=warmth+" %";
                    Registry.SetValue(settings,"ReadingWarmth",warmth);
                };
                AddCard("Luz cálida",controls,"Se aplica al activar el modo lectura.");
                break;
            case 3:
                Switch("Notificaciones de Windows",enabledItem,notificationStatus.Header.ToString());
                Switch("Mostrar títulos",titleItem);
                Switch("Bluetooth y batería",alertOption);
                Switch("Micrófono y cámara",privacyOption,"Usa los estados de Windows. El silencio de cada aplicación puede ser distinto.");
                Switch("Conexiones USB",usbOption);
                Switch("Conexión Wi-Fi",wifiOption);
                wifiState=new TextBlock{Foreground=Ink("#BABBC6"),FontSize=12,Margin=new Thickness(0,4,0,0)};
                ((StackPanel)((Border)body.Children[body.Children.Count-1]).Child).Children.Add(wifiState);
                UpdateWifiState();
                Switch("Copias de la bandeja",copyOption);
                Switch("Contadores de mensajería",counterOption);
                Switch("Extensión web",webToggle);break;
            case 4: RenderHistory();break;
            case 5: RenderProductivity();break;
            case 6: RenderProfiles();break;
            case 7: AgentPanel();break;
        }
    }
    void TestPanel() {
        var menu=new ContextMenu();
        SetupFullscreen(menu);
        TestProfiles();
        TestPlacement();
        TestVisibility();
        TestSkins();
        quietOption=new MenuItem{Header="No molestar"};
        readingOption=new MenuItem();
        counterOption=new MenuItem();
        webToggle=new MenuItem();
        enabledItem=new MenuItem();
        titleItem=new MenuItem();
        notificationStatus=new MenuItem{Header="Prueba"};
        var screen=new System.Drawing.Rectangle(0,0,1920,1080);
        if(!Covers(new Bounds{right=1920,bottom=1080},screen) || Covers(new Bounds{right=1920,bottom=1040},screen))
            throw new Exception("Geometría de pantalla completa");
        Conceal(true);
        if(pill.Visibility!=Visibility.Hidden || pulse.IsEnabled) throw new Exception("No se ocultó");
        Conceal(false);
        if(!pill.IsVisible) throw new Exception("No se restauró");
        ImportPages("1000000000000|https://example.org/a?q=private#top\n1000000000001|file:///C:/x");
        if(browsing.Count!=1 || browsing[0].name!="https://example.org/a") throw new Exception("Historial web");
        for(int i=0;i<53;i++) RecordAlert("Prueba "+i,null);
        if(alertsHistory.Count!=50 || alertsHistory[0].name!="Prueba 52") throw new Exception("Historial de avisos");
        CreatePanel();
        var savedHover=hoverOption;
        try {
            int changes=0;
            hoverOption=new MenuItem();
            hoverOption.Click+=delegate {changes++;};
            section=0;RenderSection();
            for(int n=0;n<3;n++) {
                var card=(Border)body.Children[3];
                var row=(DockPanel)((StackPanel)card.Child).Children[0];
                var toggle=(System.Windows.Controls.Primitives.ToggleButton)row.Children[0];
                toggle.ApplyTemplate();
                var thumb=(Border)toggle.Template.FindName("thumb",toggle);
                if(toggle.IsChecked!=(n==1) || hoverOption.IsChecked!=(n==1) || changes!=n ||
                    (double)thumb.RenderTransform.GetAnimationBaseValue(TranslateTransform.XProperty)!=(n==1?14:0))
                    throw new Exception("Interruptor del panel");
                if(n<2) {
                    toggle.IsChecked=!toggle.IsChecked;
                    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            }
        } finally {hoverOption=savedHover;}
        for(int i=0;i<pages.Length;i++) {
            section=i;RenderSection();
            if(body.Children.Count==0) throw new Exception("Panel vacío");
        }
        showPages=false; RenderSection();
        dashboard.Measure(new Size(710,520));dashboard.Arrange(new Rect(0,0,710,520));
        dashboard.Close();dashboard=null;body=null;
        alertsHistory.Clear();browsing.Clear();
        HideNotice();Expand(true);
    }
    void SetupPanel(ContextMenu menu) {
        var open=new MenuItem{Header="Panel de Isla"};
        open.Click+=delegate {OpenPanel(0);};
        var tools=new MenuItem{Header="Productividad"};
        tools.Click+=delegate {OpenPanel(5);};
        menu.Items.Insert(0,tools);
        var recent=new MenuItem{Header="Historial"};
        recent.Click+=delegate {OpenPanel(4);};
        menu.Items.Insert(0,new Separator());menu.Items.Insert(0,recent);menu.Items.Insert(0,open);
        Get<Button>("gear").Click+=delegate {OpenPanel(0);};
        window.Closed+=delegate {if(dashboard!=null) dashboard.Close();};
    }
}
