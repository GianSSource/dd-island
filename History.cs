using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Isla {
    class Entry {
        public string name;
        public DateTime at;
        public ImageSource image;
    }
    readonly List<Entry> alertsHistory=new List<Entry>();
    readonly List<Entry> browsing=new List<Entry>();
    bool showPages=true;
    void RecordAlert(string name,ImageSource image) {
        alertsHistory.Insert(0,new Entry{name=name,at=DateTime.Now,image=image});
        if(alertsHistory.Count>50) alertsHistory.RemoveAt(50);
        if(section==4 && !showPages && dashboard!=null) RenderSection();
    }
    void ImportPages(string payload) {
        var imported=new List<Entry>();
        foreach(string line in payload.Split('\n')) {
            var parts=line.Split('|');
            long ms;
            if(parts.Length!=2 || !long.TryParse(parts[0],out ms) || ms<0 || ms>32503680000000L) continue;
            Uri url;
            if(!Uri.TryCreate(parts[1],UriKind.Absolute,out url) || (url.Scheme!="http" && url.Scheme!="https") || url.UserInfo.Length>0) continue;
            imported.Add(new Entry{name=url.GetLeftPart(UriPartial.Path),at=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(ms).ToLocalTime()});
            if(imported.Count>=50) break;
        }
        browsing.Clear();browsing.AddRange(imported);
        showPages=true;
        if(section==4 && dashboard!=null) RenderSection();
        if(!Quiet) Notice("\uE81C","Navegación",browsing.Count+" páginas",Brushes.Aquamarine,true);
    }
    void RenderHistory() {
        var list=showPages?browsing:alertsHistory;
        var controls=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,14)};
        foreach(bool web in new[]{true,false}) {
            var tab=new Button{Content=web?"Navegación":"Notificaciones",Margin=new Thickness(0,0,6,0)};
            if(web==showPages) {tab.Background=Ink("#C5B8FF");tab.Foreground=Ink("#211B32");}
            tab.Click+=delegate {showPages=web;RenderSection();};controls.Children.Add(tab);
        }
        var clear=new Button{Content="Limpiar",IsEnabled=list.Count>0,ToolTip="Vaciar solo esta lista de Isla"};
        clear.Click+=delegate {list.Clear();RenderSection();};
        controls.Children.Add(clear);body.Children.Add(controls);
        if(list.Count==0) {
            if(showPages) AddCard("Sin páginas importadas",null,"En las opciones de la extensión Isla, selecciona «Importar últimas páginas». Activa antes la recepción web en Avisos. Solo se conservan en memoria durante esta sesión.");
            else AddCard("Sin avisos recientes",null,"Aquí aparecerán las últimas 50 fuentes y horas. No se guardan los mensajes.");
        }
        foreach(var entry in list) {
            var row=new DockPanel{Margin=new Thickness(0,7,0,7)};
            var time=new TextBlock{Text=entry.at.ToString(entry.at.Date==DateTime.Today?"HH:mm":"dd/MM HH:mm"),Foreground=Ink("#B6B6C3"),FontSize=12,VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(time,Dock.Right);row.Children.Add(time);
            if(entry.image!=null) row.Children.Add(new Image{Source=entry.image,Width=22,Height=22,Margin=new Thickness(0,0,10,0)});
            var label=new TextBlock{Text=entry.name,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=entry.name,Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
            if(showPages) {
                var link=new Button{Content=label,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,0,8,0)};
                link.Click+=delegate {
                    try {System.Diagnostics.Process.Start(entry.name);}
                    catch(Exception){MessageBox.Show("No se pudo abrir la página.","Isla");}
                };
                row.Children.Add(link);
            } else row.Children.Add(label);
            body.Children.Add(row);
        }
    }
}
