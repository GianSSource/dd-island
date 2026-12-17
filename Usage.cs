using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

partial class Isla {
    public class LimitWindow {
        public double? used_percent {get;set;}
        public int window_minutes {get;set;}
        public long resets_at {get;set;}
        public DateTime Reset {get {return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(resets_at);}}
        public int? Available(DateTime now) {
            if(!used_percent.HasValue || used_percent<0 || used_percent>100 || resets_at<=0 ||
                resets_at>32503680000L || Reset<=now) return null;
            return (int)Math.Floor(100-used_percent.Value);
        }
    }
    public class Limits {
        public string limit_id {get;set;}
        public LimitWindow primary {get;set;}
        public LimitWindow secondary {get;set;}
    }
    public class TokenSum {public long? total_tokens {get;set;}}
    public class UsageInfo {public TokenSum total_token_usage {get;set;}}
    public class Counts {
        public string type {get;set;}
        public Limits rate_limits {get;set;}
        public UsageInfo info {get;set;}
    }
    public class UsageRecord {
        public string timestamp {get;set;}
        public string type {get;set;}
        public Counts payload {get;set;}
        public DateTime Captured;
    }
    static UsageRecord ParseUsage(string line) {
        if(line.Length>32768 || !line.Contains("\"type\":\"token_count\"") || !line.StartsWith("{\"timestamp\":",StringComparison.Ordinal)) return null;
        var record=new JavaScriptSerializer().Deserialize<UsageRecord>(line);
        if(record.type!="event_msg" || record.payload==null || record.payload.type!="token_count" ||
            !DateTime.TryParse(record.timestamp,CultureInfo.InvariantCulture,DateTimeStyles.AdjustToUniversal|DateTimeStyles.AssumeUniversal,out record.Captured)) return null;
        var limits=record.payload.rate_limits;
        if(limits!=null && limits.limit_id!=null && limits.limit_id!="codex") return null;
        return record;
    }
    static UsageRecord LocalUsage() {
        string root=Environment.GetEnvironmentVariable("CODEX_HOME");
        if(String.IsNullOrEmpty(root)) root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
        var dir=new DirectoryInfo(Path.Combine(root,"sessions"));
        if(!dir.Exists) return null;
        UsageRecord latest=null;
        foreach(var file in dir.EnumerateFiles("rollout-*.jsonl",SearchOption.AllDirectories).OrderByDescending(x=>x.LastWriteTimeUtc).Take(4)) {
            if(latest!=null && file.LastWriteTimeUtc<latest.Captured) break;
            try {
                using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                    stream.Position=Math.Max(0,stream.Length-2097152);
                    using(var reader=new StreamReader(stream)) {
                        var rows=reader.ReadToEnd().Split('\n');
                        for(int i=rows.Length-1;i>=0;i--) {
                            UsageRecord candidate;
                            try {candidate=ParseUsage(rows[i]);} catch(ArgumentException){continue;} catch(InvalidOperationException){continue;}
                            if(candidate==null) continue;
                            if(latest==null || candidate.Captured>latest.Captured) latest=candidate;
                            break;
                        }
                    }
                }
            } catch(IOException) {}
        }
        return latest;
    }
    readonly MenuItem usageOption=new MenuItem{IsCheckable=true};
    readonly DispatcherTimer usageClock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(60)};
    bool readingUsage;
    UsageRecord lastUsage;
    string usageHint;
    static Geometry RingArc(double size,double stroke,int percent) {
        if(percent<=0) return Geometry.Empty;
        double c=size/2,r=c-stroke/2;
        if(percent>=100) return new EllipseGeometry(new Point(c,c),r,r);
        double a=percent*Math.PI/50;
        var end=new Point(c+r*Math.Sin(a),c-r*Math.Cos(a));
        var geometry=new StreamGeometry();
        using(var ctx=geometry.Open()) {
            ctx.BeginFigure(new Point(c,c-r),false,false);
            ctx.ArcTo(end,new Size(r,r),0,percent>50,SweepDirection.Clockwise,true,false);
        }
        geometry.Freeze();
        return geometry;
    }
    static void PaintRing(System.Windows.Shapes.Path arc,double size,int? left,bool weekly=false) {
        int value=left??-1;
        if(Equals(arc.Tag,value)) return;
        arc.Tag=value;
        arc.Data=RingArc(size,arc.StrokeThickness,value);
        arc.Stroke=Ink(value<=10?"#FF7984":value<=25?"#FFCA76":weekly?"#B5A4FF":"#7DEAC6");
    }
    bool CompactUsage(bool battery) {
        var power=Get<TextBlock>("power");
        var limits=lastUsage==null?null:lastUsage.payload.rate_limits;
        int? left=limits==null || limits.primary==null?null:limits.primary.Available(DateTime.UtcNow);
        if(agentIndex!=0) left=BudgetLeft(agentIndex,false);
        bool show=!battery && !expanded && usageOption.IsChecked && left.HasValue && power.Visibility==Visibility.Visible;
        Get<Grid>("miniUsage").Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Get<StackPanel>("powerGroup").ToolTip=show?usageHint:null;
        if(!show) return false;
        PaintRing(Get<System.Windows.Shapes.Path>("miniUsageRing"),18,left);
        power.Text=left+"%";
        return true;
    }
    void SetupUsage() {
        SetupAgents();
        usageOption.IsChecked=(int)(Registry.GetValue(settings,"CompactUsage",1)??1)==1;
        usageOption.Click+=delegate {Registry.SetValue(settings,"CompactUsage",usageOption.IsChecked?1:0);Update();};
        Get<Button>("refreshUsage").Click+=delegate {RefreshUsage();};
        usageClock.Tick+=delegate {RefreshUsage();};
        window.Loaded+=delegate {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--test")>=0) return;
            agentClock.Start();usageClock.Start();RefreshUsage();
        };
        window.Closed+=delegate {usageClock.Stop();};
    }
    string DrawLimit(string id,string fallback,LimitWindow limit) {
        int? left=limit==null?null:limit.Available(DateTime.UtcNow);
        PaintRing(Get<System.Windows.Shapes.Path>(id+"Ring"),52,left,id=="long");
        Get<TextBlock>(id+"Value").Text=left.HasValue?left+"%":"—";
        Get<TextBlock>(id+"Reset").Text=left.HasValue?"↻ "+limit.Reset.ToLocalTime().ToString("dd/MM HH:mm"):"Sin dato vigente";
        string name=limit==null || limit.window_minutes<=0?fallback:limit.window_minutes==10080?"Semana":
            limit.window_minutes%60==0?(limit.window_minutes/60)+" h":limit.window_minutes+" min";
        string label=name+" · "+(left.HasValue?left+" % libre · ↻ "+limit.Reset.ToLocalTime().ToString("dd/MM HH:mm"):"Sin dato vigente");
        if(left.HasValue) {
            var wait=limit.Reset-DateTime.UtcNow;
            label+=" · "+(wait.Days>0?wait.Days+" d ":"")+wait.Hours+" h "+wait.Minutes+" min";
        }
        Get<TextBlock>(id+"Label").Text=name;
        return label;
    }
    async void RefreshUsage() {
        if(readingUsage) return;
        readingUsage=true;
        try {await ScanAgents();}
        catch(Exception ex) {System.Diagnostics.Debug.WriteLine(ex.GetType().Name);}
        finally {readingUsage=false;}
        DisplayAgent();
    }
    void DisplayCodex() {
        var payload=lastUsage==null?null:lastUsage.payload;
        var limits=payload==null?null:payload.rate_limits;
        string first=DrawLimit("short","Corto",limits==null?null:limits.primary);
        string second=DrawLimit("long","Semanal",limits==null?null:limits.secondary);
        var sum=payload==null || payload.info==null?null:payload.info.total_token_usage;
        Get<TextBlock>("usageTokens").Text=sum==null || !sum.total_tokens.HasValue?"Tokens de sesión no disponibles":"Sesión · "+sum.total_tokens.Value.ToString("N0")+" tokens";
        string stamp=lastUsage==null?"Sin registros locales de Codex":"Registro local · "+lastUsage.Captured.ToLocalTime().ToString("dd/MM HH:mm");
        Get<TextBlock>("usageStamp").Text=stamp;
        usageHint="Codex · Restante y reinicio\n"+first+"\n"+second+"\n"+stamp;
        Get<StackPanel>("usageView").ToolTip=usageHint;
    }
    void TestUsage() {
        var sample=new LimitWindow{resets_at=2000000000,used_percent=56};
        if(sample.Available(sample.Reset.AddMinutes(-1))!=44 || sample.Available(sample.Reset)!=null) throw new Exception("Cuota de Codex");
        sample.used_percent=null;
        if(sample.Available(sample.Reset.AddMinutes(-1))!=null) throw new Exception("Cuota ausente");
        if(!RingArc(52,4,0).IsEmpty() || RingArc(52,4,50).Bounds.Height<47 || !(RingArc(18,2.5,100) is EllipseGeometry)) throw new Exception("Anillo de uso");
        TestAgents();
        Widget(7);
        if(!Get<StackPanel>("usageView").IsVisible) throw new Exception("Widget de uso");
        Widget(0);
    }
}
