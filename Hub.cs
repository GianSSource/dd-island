using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using JsonMap=System.Collections.Generic.Dictionary<string,object>;

partial class Isla {
    UniformGrid tabs;
    const string eventPrompt="+ Evento del día · Intro para guardar";
    string EventKey(DateTime date) {return "Event"+date.ToString("yyyyMMdd",CultureInfo.InvariantCulture);}
    string DayEvent(DateTime date) {return Registry.GetValue(settings,EventKey(date),"") as string??"";}
    void SetMinutes(int minutes) {
        if(running) return;
        duration=60*(minutes>=1 && minutes<=90?minutes:25);
        remaining=duration;
        Get<Button>("minutes").Content=(duration/60)+" min";
        Update();
    }
    void SetupHub() {
        tabs=Get<UniformGrid>("hubTabs");
        string[] labels={"Fecha","Bandeja","Enfoque","Letra","Notas","Rendimiento","Clima"};
        string[] glyphs={"\uE787","\uE8B7","\uE916","\uE8BD","\uE70B","\uE9D9","\uE753"};
        var original=new List<Button>();
        foreach(Button tab in tabs.Children) {
            int index=original.Count;
            original.Add(tab);
            tab.Width=32;tab.Height=30;tab.FontSize=15;
            tab.FontFamily=new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
            tab.Content=glyphs[index];tab.ToolTip=labels[index]+" · Arrastra para ordenar";
            System.Windows.Automation.AutomationProperties.SetName(tab,labels[index]);
            tab.Tag=index;
            if(index>=4) tab.Click+=delegate {Widget(index);};
            Point start=new Point();
            tab.PreviewMouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){start=e.GetPosition(tabs);};
            tab.PreviewMouseLeftButtonUp+=delegate(object s,MouseButtonEventArgs e){
                Point end=e.GetPosition(tabs);
                if(Math.Abs(end.X-start.X)<12 || end.Y<0 || end.Y>tabs.ActualHeight) return;
                int slot=(int)Clamp(end.X*7/tabs.ActualWidth,0,6);
                if(slot==tabs.Children.IndexOf(tab)) return;
                e.Handled=true;tab.ReleaseMouseCapture();
                tabs.Children.Remove(tab);tabs.Children.Insert(slot,tab);
                string order="";
                foreach(Button b in tabs.Children) order+=b.Tag.ToString();
                Registry.SetValue(settings,"TabOrder",order);
            };
        }
        string saved=Registry.GetValue(settings,"TabOrder","") as string;
        if(saved!=null && saved.Length==7 && new HashSet<char>(saved).SetEquals("0123456")) {
            tabs.Children.Clear();
            foreach(char c in saved) tabs.Children.Add(original[c-'0']);
        }
        SetMinutes((int)(Registry.GetValue(settings,"Minutes",25)??25));
        Get<Button>("minutes").Click+=delegate {
            popup.Items.Clear();
            foreach(int value in new[]{5,10,15,20,25,30,45,50,60,90}) {
                int m=value;
                var entry=new MenuItem{Header=m+" min",IsChecked=duration==60*m};
                entry.Click+=delegate {SetMinutes(m);Registry.SetValue(settings,"Minutes",m);};
                popup.Items.Add(entry);
            }
            popup.PlacementTarget=Get<Button>("minutes");popup.IsOpen=true;
        };
        var note=Get<TextBox>("quickNote");
        note.Text=Registry.GetValue(settings,"QuickNote","") as string;
        var save=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
        Action flush=delegate {
            if(!save.IsEnabled) return;
            save.Stop();
            try {Registry.SetValue(settings,"QuickNote",note.Text);Get<TextBlock>("noteState").Text="Guardada en este PC";}
            catch(Exception) {Get<TextBlock>("noteState").Text="No se pudo guardar";}
        };
        note.TextChanged+=delegate {save.Stop();save.Start();Get<TextBlock>("noteState").Text="Guardando…";};
        save.Tick+=delegate {flush();};
        window.Closing+=delegate {flush();};
        Get<TextBox>("city").Text=Registry.GetValue(settings,"City","") as string;
        Get<Button>("lookup").Click+=delegate {Weather();};
        Get<TextBox>("city").KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter) Weather();};
        var eventBox=Get<TextBox>("dayEntry");
        eventBox.GotKeyboardFocus+=delegate {if(eventBox.Text==eventPrompt) eventBox.Clear();};
        eventBox.LostKeyboardFocus+=delegate {if(eventBox.Text=="") eventBox.Text=eventPrompt;};
        eventBox.KeyDown+=delegate(object sender,KeyEventArgs e) {
            if(e.Key!=Key.Enter) return;
            Registry.SetValue(settings,EventKey(calendarDay),eventBox.Text.Trim());
            DrawWeek(calendarDay);eventBox.SelectAll();e.Handled=true;
        };
        SetupStats();
    }
    static JsonMap Fetch(string url) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var req=WebRequest.Create(url);req.Timeout=9000;
        using(var response=req.GetResponse())
        using(var reader=new System.IO.StreamReader(response.GetResponseStream()))
            return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<JsonMap>(reader.ReadToEnd());
    }
    static string Forecast(string city) {
        var places=Fetch("https://geocoding-api.open-meteo.com/v1/search?count=1&language=es&name="+Uri.EscapeDataString(city));
        if(!places.ContainsKey("results")) return "Ciudad no encontrada";
        var place=(JsonMap)((System.Collections.IList)places["results"])[0];
        var url=String.Format(CultureInfo.InvariantCulture,"https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,relative_humidity_2m",place["latitude"],place["longitude"]);
        var data=(JsonMap)Fetch(url)["current"];
        return place["name"]+", "+place["country_code"]+"\n"+data["temperature_2m"]+" °C   ·   Humedad "+data["relative_humidity_2m"]+" %";
    }
    async void Weather() {
        var button=Get<Button>("lookup");
        var text=Get<TextBlock>("forecast");
        string city=Get<TextBox>("city").Text.Trim();
        if(city.Length<2 || !button.IsEnabled) return;
        button.IsEnabled=false;text.Text="Consultando…";
        try {
            text.Text=await System.Threading.Tasks.Task.Run(()=>Forecast(city));
            Registry.SetValue(settings,"City",city);
        } catch(Exception) {text.Text="No se pudo consultar el clima.";}
        finally {button.IsEnabled=true;}
    }
    static double[] Stats() {
        double[] result={-1,-1,-1};
        string[] queries={"SELECT PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor WHERE Name='_Total'",
            "SELECT TotalVisibleMemorySize,FreePhysicalMemory FROM Win32_OperatingSystem",
            "SELECT Name,UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine"};
        for(int i=0;i<3;i++) try {
            var engines=new Dictionary<string,double>();
            using(var search=new ManagementObjectSearcher(queries[i]))
            using(var rows=search.Get())
            foreach(ManagementObject row in rows) using(row) {
                if(i==0) result[i]=Convert.ToDouble(row["PercentProcessorTime"]);
                else if(i==1) result[i]=100*(1-Convert.ToDouble(row["FreePhysicalMemory"])/Convert.ToDouble(row["TotalVisibleMemorySize"]));
                else {
                    string name=(string)row["Name"];
                    int start=name.IndexOf("luid_");
                    string key=start<0?name:name.Substring(start);
                    double sum;engines.TryGetValue(key,out sum);
                    engines[key]=sum+Convert.ToDouble(row["UtilizationPercentage"]);
                    result[i]=Math.Max(result[i],engines[key]);
                }
            }
        } catch(ManagementException) {} catch(UnauthorizedAccessException) {}
        return result;
    }
    void SetupStats() {
        var view=Get<StackPanel>("statsView");
        string[] labels={"CPU","RAM","GPU"};
        var bars=new ProgressBar[3];var names=new TextBlock[3];
        for(int i=0;i<3;i++) {
            names[i]=new TextBlock{Text=labels[i]+"   ·   —"};
            bars[i]=new ProgressBar{Height=6,Margin=new Thickness(0,6,0,10),Background=Ink("#34343D"),Foreground=Ink(new[]{"#83EFC6","#BAAEFF","#71CBFF"}[i]),BorderThickness=new Thickness(0)};
            view.Children.Add(names[i]);view.Children.Add(bars[i]);
        }
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        bool busyStats=false;
        Action refresh=async delegate {
            if(busyStats || !expanded || concealed || !view.IsVisible) return;
            busyStats=true;
            try {
                var values=await System.Threading.Tasks.Task.Run(()=>Stats());
                for(int i=0;i<3;i++) {
                    bars[i].Value=Clamp(values[i],0,100);
                    names[i].Text=labels[i]+"   ·   "+(values[i]<0?"Sin datos":Math.Round(bars[i].Value)+" %");
                }
            } catch(Exception ex) {System.Diagnostics.Debug.WriteLine(ex);}
            finally {busyStats=false;}
        };
        timer.Tick+=delegate {refresh();};
        view.IsVisibleChanged+=delegate {if(view.IsVisible){refresh();timer.Start();}else timer.Stop();};
        window.Closed+=delegate {timer.Stop();};
    }
    void TestHub() {
        int old=duration;double left=remaining;
        if(tabs.Children.Count!=7) throw new Exception("Pestañas");
        for(int i=4;i<=6;i++) {Widget(i);if(!Get<FrameworkElement>(new[]{"notesView","statsView","weatherView"}[i-4]).IsVisible) throw new Exception("Widget");}
        SetMinutes(45);
        if(duration!=2700 || remaining!=2700) throw new Exception("Pomodoro");
        SetMinutes(old/60);remaining=left;Widget(0);
    }
}
