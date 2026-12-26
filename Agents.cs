using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml;
using Microsoft.Win32;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Isla {
    readonly string[] agents={"Codex","Claude Code","Gemini CLI","Cursor","GitHub Copilot","OpenCode","Ollama","Antigravity"};
    readonly string[] roots={".codex",".claude",".gemini/tmp",".cursor",".copilot",".local/share/opencode",".ollama",".gemini/antigravity"};
    readonly string[] executables={"codex","claude","gemini","cursor","copilot","opencode","ollama","antigravity"};
    readonly List<Geometry> marks=new List<Geometry>();
    readonly Dictionary<string,long> usageBook=new Dictionary<string,long>();
    readonly MenuItem agentAlerts=new MenuItem{IsCheckable=true};
    int agentIndex,agentChoice=-1;
    readonly System.Windows.Threading.DispatcherTimer agentClock=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
    bool[] installed=new bool[8];
    readonly DateTime[] latestAgent=new DateTime[8];
    string[] scanNote=new string[8];
    string DateKey(int i,DateTime day) {return i+"."+day.ToString("yyyyMMdd",CultureInfo.InvariantCulture);}
    long Amount(string key) {long n;return usageBook.TryGetValue(key,out n)?n:0;}
    string savedUsage;
    void StoreUsage() {
        string text=new JavaScriptSerializer().Serialize(usageBook);
        if(text==savedUsage) return;
        Registry.SetValue(settings,"UsageBook",text);
        savedUsage=text;
    }
    void SetupAgents() {
        var xml=new XmlDocument();
        using(var stream=typeof(Isla).Assembly.GetManifestResourceStream("Agents.xml")) xml.Load(stream);
        foreach(XmlElement node in xml.DocumentElement.ChildNodes) {
            var g=Geometry.Parse(node.GetAttribute("d"));g.Freeze();marks.Add(g);
        }
        try {
            var text=Registry.GetValue(settings,"UsageBook","{}") as string;
            foreach(var pair in new JavaScriptSerializer().Deserialize<Dictionary<string,long>>(text))
                usageBook[pair.Key]=pair.Value;
            savedUsage=text;
        } catch(Exception) {usageBook.Clear();}
        agentChoice=(int)Clamp((int)(Registry.GetValue(settings,"UsageAgent",-1)??-1),-1,7);
        agentAlerts.IsChecked=(int)(Registry.GetValue(settings,"UsageAlerts",1)??1)==1;
        agentAlerts.Click+=delegate {Registry.SetValue(settings,"UsageAlerts",agentAlerts.IsChecked?1:0);};
        Get<Button>("agentPick").Click+=delegate {
            popup.Items.Clear();
            for(int i=-1;i<agents.Length;i++) {
                int index=i;
                var item=new MenuItem{Header=i<0?"Automático":agents[i]+(installed[i]?" · Detectado":""),
                    IsChecked=i==agentChoice,Icon=i<0?null:AgentIcon(i)};
                item.Click+=delegate {PickAgent(index);};
                popup.Items.Add(item);
            }
            var config=new MenuItem{Header="AI Monitor · Historial y límites"};
            config.Click+=delegate {OpenPanel(7);};
            popup.Items.Add(new Separator());popup.Items.Add(config);
            popup.PlacementTarget=Get<Button>("agentPick");popup.IsOpen=true;
        };
        agentClock.Tick+=delegate {
            if(agentChoice<0 && !popup.IsOpen && (dashboard==null || section!=7) && Automatic()!=agentIndex) DisplayAgent();
        };
        window.Closed+=delegate {agentClock.Stop();};
        DisplayAgent();
    }
    Viewbox AgentIcon(int index) {
        return new Viewbox{Width=17,Height=17,Child=new System.Windows.Shapes.Path{
            Data=marks[index],Width=24,Height=24,Fill=Ink(new[]{"#66C7FF","#ED9970","#93A9FF","#C4CBDC","#AD90F5","#A5ABBC","#98C9AB","#63BCFF"}[index])}};
    }
    void PickAgent(int n) {
        agentChoice=n;Registry.SetValue(settings,"UsageAgent",n);
        DisplayAgent();Update();
        if(dashboard!=null && section==7) RenderSection();
    }
    static Map Sub(Map row,string field) {
        object v;return row!=null && row.TryGetValue(field,out v)?v as Map:null;
    }
    static string Field(Map row,string key) {
        object v;return row!=null && row.TryGetValue(key,out v)?Convert.ToString(v,CultureInfo.InvariantCulture):"";
    }
    static long Number(Map row,string key) {
        long value;return long.TryParse(Field(row,key),out value) && value>0 && value<1000000000?value:0;
    }
    static long AgentTokens(int i,Map row) {
        if(i==1 && Field(row,"type")=="assistant") {
            var u=Sub(Sub(row,"message"),"usage");
            return Number(u,"input_tokens")+Number(u,"output_tokens")+Number(u,"cache_creation_input_tokens")+Number(u,"cache_read_input_tokens");
        }
        return i==2 && Field(row,"type")=="gemini"?Number(Sub(row,"tokens"),"total"):0;
    }
    class SampleSet {
        public DateTime last;
        public Dictionary<string,long> days=new Dictionary<string,long>();
        public bool partial;
    }
    // Only the scanner thread accesses these snapshots. Never retain conversation text.
    readonly string[] scanKeys=new string[3];
    readonly SampleSet[] cachedSamples=new SampleSet[3];
    static string ScanKey(IEnumerable<FileInfo> files) {
        return DateTime.Today.Ticks+"|"+String.Join("|",files.Select(f=>f.FullName+"|"+f.Length+"|"+f.LastWriteTimeUtc.Ticks));
    }
    SampleSet ReadLocal(int i,string root,bool force) {
        var data=new SampleSet();
        var dir=new DirectoryInfo(i==1?Path.Combine(root,"projects"):root);
        if(!dir.Exists) return data;
        var seen=new HashSet<string>();
#if RUST_CORE
        NativeCore.AcceptUsage add=delegate(IntPtr time,int timeLength,IntPtr id,int idLength,long count){
            try {
                string stamp=System.Runtime.InteropServices.Marshal.PtrToStringUni(time,timeLength);
                string keyId=idLength==0?"":System.Runtime.InteropServices.Marshal.PtrToStringUni(id,idLength);
                RecordSample(i,stamp,keyId,count,data,seen);
                return 1;
            }catch(Exception){return 0;}
        };
#else
        var json=new JavaScriptSerializer{MaxJsonLength=2097152};
#endif
        var files=dir.EnumerateFiles(i==1?"*.jsonl":"session-*.json*",SearchOption.AllDirectories)
            .Where(x=>x.LastWriteTime>=DateTime.Today.AddDays(-6)).OrderByDescending(x=>x.LastWriteTimeUtc).Take(41).ToList();
        string key=ScanKey(files);
        if(!force && scanKeys[i]==key) return cachedSamples[i];
        scanKeys[i]=null;
        data.partial=files.Count>40;
        long budget=32000000;
        foreach(var file in files.Take(40)) {
            try {
                using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
#if RUST_CORE
                {
                    long bytes=stream.Length;
                    if(bytes>budget){data.partial=true;continue;}
                    budget-=bytes;
                    if(NativeCore.isla_agent_usage(stream.SafeFileHandle,i,file.Extension==".json"?1:0,bytes,add)==0)data.partial=true;
                }
#else
                using(var reader=new StreamReader(stream)) {
                    if(stream.Length>budget){data.partial=true;continue;}
                    budget-=stream.Length;
                    if(file.Extension==".json") {
                        if(stream.Length>2000000) {data.partial=true;continue;}
                        var doc=json.Deserialize<Map>(reader.ReadToEnd());
                        if(doc.ContainsKey("messages")) foreach(var row in (System.Collections.IList)doc["messages"])
                            CountRow(i,row as Map,data,seen);
                    } else {
                        string line;
                        while((line=reader.ReadLine())!=null) {
                            if(!line.Contains(i==1?"\"usage\"":"\"tokens\"")) continue;
                            try {CountRow(i,json.Deserialize<Map>(line),data,seen);}
                            catch(ArgumentException) {data.partial=true;}
                        }
                    }
                }
#endif
            } catch(Exception) {data.partial=true;}
        }
        if(!data.partial) {cachedSamples[i]=data;scanKeys[i]=key;}
        return data;
    }
    void CountRow(int i,Map row,SampleSet data,HashSet<string> seen) {
        long count=AgentTokens(i,row);
        RecordSample(i,Field(row,"timestamp"),Field(i==1?Sub(row,"message"):row,"id"),count,data,seen);
    }
    void RecordSample(int i,string stamp,string id,long count,SampleSet data,HashSet<string> seen) {
        DateTime time;
        if(count==0 || !DateTime.TryParse(stamp,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out time)) return;
        if(id!="" && !seen.Add(id)) return;
        DateTime day=time.ToLocalTime().Date;
        if(day<DateTime.Today.AddDays(-6) || day>DateTime.Today) return;
        if(time>data.last) data.last=time;
        string key=DateKey(i,day);
        long old;data.days.TryGetValue(key,out old);data.days[key]=old+count;
    }
    static bool OnPath(string app) {
        foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)) {
            if(String.IsNullOrWhiteSpace(dir) || !Path.IsPathRooted(dir) || dir.StartsWith(@"\\")) continue;
            if(File.Exists(Path.Combine(dir,app+".exe")) || File.Exists(Path.Combine(dir,app+".cmd"))) return true;
        }
        return false;
    }
    async System.Threading.Tasks.Task ScanAgents(bool force) {
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var detected=new bool[agents.Length];
        var sets=new SampleSet[3];
        UsageRecord codex=null;
        await System.Threading.Tasks.Task.Run(delegate {
            try {codex=LocalUsage(force);} catch(IOException) {} catch(UnauthorizedAccessException) {}
            for(int i=0;i<agents.Length;i++) {
                string root=Path.Combine(home,roots[i]);
                detected[i]=Directory.Exists(root) || OnPath(executables[i]);
                if(i==1 || i==2) try {sets[i]=ReadLocal(i,root,force);} catch(Exception) {}
            }
        });
        installed=detected;lastUsage=codex;
        latestAgent[0]=codex==null?DateTime.MinValue:codex.Captured;
        if(codex!=null) {
            installed[0]=true;
            var limits=codex.payload.rate_limits;
            if(limits!=null) {
                RecordQuota(limits.primary,0);RecordQuota(limits.secondary,1);
            }
        }
        for(int i=1;i<=2;i++) {
            var data=sets[i];
            if(data==null) continue;
            latestAgent[i]=data.last;
            scanNote[i]=data.partial?"Recuento parcial":"Registro local";
            foreach(var pair in data.days) usageBook[pair.Key]=pair.Value;
            CheckBudget(i);
        }
        foreach(string k in usageBook.Keys.ToArray()) {
            DateTime date;
            if(k.Length>=10 && DateTime.TryParseExact(k.Substring(2,8),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date) && date<DateTime.Today.AddDays(-30)) usageBook.Remove(k);
        }
        StoreUsage();
    }
    static int Threshold(double used) {return used>=100?100:used>=90?90:used>=75?75:0;}
    void Warn(int i,string key,string label,double used) {
        int threshold=Threshold(used);
        if(threshold<=Amount(key)) return;
        usageBook[key]=threshold;
        if(agentAlerts.IsChecked) ActivityNotice("\uE9D9",agents[i],label+" · "+threshold+" %",Brushes.LightSalmon);
    }
    void RecordQuota(LimitWindow limit,int slot) {
        if(limit==null || !limit.Available(DateTime.UtcNow).HasValue) return;
        usageBook[DateKey(0,lastUsage.Captured.ToLocalTime())+"."+slot]=(long)Math.Round(limit.used_percent.Value);
        string key="quota"+slot;
        if(Amount(key)!=limit.resets_at) {usageBook[key]=limit.resets_at;usageBook[key+"alert"]=0;}
        Warn(0,key+"alert",slot==0?"Corto":"Semana",limit.used_percent.Value);
    }
    long Total(int i,bool week) {
        return Enumerable.Range(0,week?7:1).Sum(n=>Amount(DateKey(i,DateTime.Today.AddDays(-n))));
    }
    string BudgetKey(int i,bool week) {return (week?"week":"day")+i;}
    int? BudgetLeft(int i,bool week) {
        long budget=Amount(BudgetKey(i,week));
        if(budget<=0 || (i<=2 && latestAgent[i]==DateTime.MinValue)) return null;
        if(i>2 && !Enumerable.Range(0,week?7:1).Any(n=>usageBook.ContainsKey(DateKey(i,DateTime.Today.AddDays(-n))))) return null;
        return (int)Math.Floor(Clamp(100-100.0*Total(i,week)/budget,0,100));
    }
    void CheckBudget(int i) {
        foreach(bool week in new[]{false,true}) {
            long budget=Amount(BudgetKey(i,week));
            if(budget>0) Warn(i,DateKey(i,DateTime.Today)+(week?"w":"d"),week?"7 días":"Hoy",100.0*Total(i,week)/budget);
        }
    }
    int Automatic() {
        uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
        try {
            using(var proc=Process.GetProcessById((int)pid)) {
                int index=Array.FindIndex(executables,n=>String.Equals(n,proc.ProcessName,StringComparison.OrdinalIgnoreCase));
                if(index>=0) return index;
            }
        } catch(Exception) {}
        return Array.IndexOf(latestAgent,latestAgent.Max());
    }
    void DisplayAgent() {
        agentIndex=agentChoice<0?Automatic():agentChoice;
        int i=agentIndex;
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        row.Children.Add(AgentIcon(i));
        row.Children.Add(new TextBlock{Text="  "+agents[i]+(agentChoice<0?" · Auto":"")+"  ▾",FontWeight=FontWeights.SemiBold});
        Get<Button>("agentPick").Content=row;
        if(i==0) {DisplayCodex();return;}
        foreach(bool week in new[]{false,true}) {
            string id=week?"long":"short";
            int? left=BudgetLeft(i,week);
            PaintRing(Get<System.Windows.Shapes.Path>(id+"Ring"),52,left,week);
            Get<TextBlock>(id+"Value").Text=left.HasValue?left+"%":"—";
            Get<TextBlock>(id+"Label").Text=week?"7 días":"Hoy";
            Get<TextBlock>(id+"Reset").Text=left.HasValue?"Presupuesto libre":Amount(BudgetKey(i,week))>0?"Sin datos":"Sin presupuesto";
        }
        bool has=i<=2?latestAgent[i]!=DateTime.MinValue:usageBook.ContainsKey(DateKey(i,DateTime.Today));
        Get<TextBlock>("usageTokens").Text=has?"Hoy · "+Total(i,false).ToString("N0")+" tokens":"Sin datos de uso";
        Get<TextBlock>("usageStamp").Text=i>2?"Registro manual · AI Monitor":scanNote[i]??"Sin registro local";
        usageHint=agents[i]+" · Presupuesto personal restante";
        Get<StackPanel>("usageView").ToolTip=usageHint;
    }
}
partial class Isla {
    TextBox BudgetBox(long value) {
        return new TextBox{Text=value.ToString(),Width=115,Background=Ink("#292B36"),Foreground=Brushes.White,
            CaretBrush=Brushes.White,Padding=new Thickness(8,5,8,5),BorderThickness=new Thickness(0),MaxLength=12};
    }
    void AgentPanel() {
        var buttons=new WrapPanel{Margin=new Thickness(0,0,0,9)};
        for(int k=-1;k<agents.Length;k++) {
            int index=k;
            var pick=ToolAction("",delegate {PickAgent(index);});
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            if(k>=0) row.Children.Add(AgentIcon(k));
            row.Children.Add(new TextBlock{Text=k<0?"Auto":" "+agents[k],FontSize=12});
            pick.Content=row;pick.Margin=new Thickness(2);
            pick.ToolTip=k<0?"Ventana activa o registro más reciente":installed[k]?"Instalación o carpeta detectada":"Sin instalación detectada";
            if(k>=0 && installed[k]) row.Children.Add(new System.Windows.Shapes.Ellipse{Width=6,Height=6,Margin=new Thickness(5,0,0,0),Fill=Brushes.Aquamarine});
            if(agentChoice==k) pick.Background=PanelTint();
            buttons.Children.Add(pick);
        }
        body.Children.Add(buttons);
        int i=agentIndex;
        Switch("Alertas al 75, 90 y 100 %",agentAlerts,"Se aplican a las cuotas de Codex y a tus presupuestos personales.");
        if(i>0) {
            var day=BudgetBox(Amount(BudgetKey(i,false)));
            var week=BudgetBox(Amount(BudgetKey(i,true)));
            var used=BudgetBox(Total(i,false));
            AddCard("Presupuesto diario",day,"En tokens. Usa 0 para desactivar el anillo.");
            AddCard("Presupuesto de 7 días",week,"Ventana móvil de siete días, incluido hoy.");
            if(i>2) AddCard("Tokens usados hoy",used,"Introduce el total diario del agente. No hay lectura automática.");
            AddCard(agents[i],ToolAction("Guardar",delegate {
                long d,w,u;
                if(!long.TryParse(day.Text,out d) || !long.TryParse(week.Text,out w) || !long.TryParse(used.Text,out u) || d<0 || w<0 || u<0) {
                    MessageBox.Show("Introduce cantidades enteras positivas o cero.","AI Monitor");return;
                }
                usageBook[BudgetKey(i,false)]=d;usageBook[BudgetKey(i,true)]=w;
                if(i>2) usageBook[DateKey(i,DateTime.Today)]=u;
                CheckBudget(i);StoreUsage();DisplayAgent();RenderSection();
            }),i<=2?"Estimación a partir de registros locales. No representa la cuota oficial.":"Presupuesto personal, independiente de la cuota del proveedor.");
        }
        var history=new StackPanel();
        for(int n=0;n<7;n++) {
            var date=DateTime.Today.AddDays(-n);
            string key=DateKey(i,date);
            string value=usageBook.ContainsKey(key)?Amount(key).ToString("N0")+" tokens":"—";
            if(i==0) value=String.Join("   /   ",new[]{".0",".1"}.Select(s=>usageBook.ContainsKey(key+s)?Amount(key+s)+" %":"—"));
            var line=new DockPanel{Margin=new Thickness(0,4,0,4)};
            var count=new TextBlock{Text=value,Foreground=theme};
            DockPanel.SetDock(count,Dock.Right);line.Children.Add(count);
            line.Children.Add(new TextBlock{Text=date.ToString("ddd dd/MM",spanish)});
            history.Children.Add(line);
        }
        AddCard(agents[i]+" · Últimos 7 días",null,i==0?"Último porcentaje usado observado cada día · corto / semanal.":"Total registrado en 7 días · "+Total(i,true).ToString("N0")+" tokens");
        body.Children.Add(history);
    }
    void TestAgents() {
        var j=new JavaScriptSerializer();
        string dir=Path.Combine(Path.GetTempPath(),"isla-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"session-test.jsonl");
        try {
            string row=j.Serialize(new {type="gemini",timestamp=DateTime.UtcNow.ToString("o"),tokens=new {total=43}})+Environment.NewLine;
            File.WriteAllText(file,row);
            var first=ReadLocal(2,dir,false);
            if(first.days.Values.Sum()!=43 || first!=ReadLocal(2,dir,false) || first==ReadLocal(2,dir,true))
                throw new Exception("Caché y actualización manual");
            File.AppendAllText(file,row);
            if(ReadLocal(2,dir,false).days.Values.Sum()!=86) throw new Exception("Registro actualizado");
        } finally {
            File.Delete(file);Directory.Delete(dir);
            scanKeys[2]=null;cachedSamples[2]=null;
        }
        if(marks.Count!=8 || AgentTokens(1,j.Deserialize<Map>("{\"type\":\"assistant\",\"message\":{\"usage\":{\"input_tokens\":12,\"output_tokens\":8}}}"))!=20 ||
            AgentTokens(2,j.Deserialize<Map>("{\"type\":\"gemini\",\"tokens\":{\"total\":43}}"))!=43 ||
            Threshold(74)!=0 || Threshold(75)!=75 || Threshold(91)!=90 || Threshold(100)!=100)
            throw new Exception("Monitor de agentes");
    }
}
