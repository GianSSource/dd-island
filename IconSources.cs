using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;

partial class Isla {
    string lastSource;
    static string IconKey(string name) {
        using(var hash=System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(name.ToUpperInvariant()))).Replace("-","");
    }
    static BitmapSource DecodeIcon(byte[] bytes) {
        if(bytes.Length>4194304) return null;
#if RUST_CORE
        using(var stream=new ImageInput(bytes)) {
#else
        using(var stream=new MemoryStream(bytes)) {
#endif
            var image=new BitmapImage();
            image.BeginInit(); image.CacheOption=BitmapCacheOption.OnLoad;
            image.DecodePixelWidth=64; image.StreamSource=stream; image.EndInit();
            image.Freeze(); return image;
        }
    }
    static ImageSource FileIcon(string path) {
        if(String.IsNullOrEmpty(path) || !Regex.IsMatch(path,@"^[A-Za-z]:\\") || !File.Exists(path)) return null;
        using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(path)) {
            if(ico==null) return null;
            var image=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            image.Freeze(); return image;
        }
    }
    static string SimpleName(string value) {
        return Regex.Replace(value.ToLowerInvariant(),@"[^\p{L}\p{N}]","");
    }
    static ImageSource FindLocal(string source,string id) {
        string name=SimpleName(source);
        if(name.Length==0) return null;
        if(id!=null && id.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) {
            try {var direct=FileIcon(id); if(direct!=null) return direct;} catch(Exception) {}
        }
        foreach(var process in Process.GetProcesses()) {
            using(process) try {
                if(SimpleName(process.ProcessName)!=name) continue;
                var icon=FileIcon(process.MainModule.FileName);
                if(icon!=null) return icon;
            } catch(Exception) {}
        }
        foreach(var folder in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}) {
            string root=Environment.GetFolderPath(folder);
            if(String.IsNullOrEmpty(root)) continue;
            try {
                var depth=folder==Environment.SpecialFolder.Programs || folder==Environment.SpecialFolder.CommonPrograms?SearchOption.AllDirectories:SearchOption.TopDirectoryOnly;
                foreach(string file in Directory.EnumerateFiles(root,"*.lnk",depth)) {
                    if(SimpleName(Path.GetFileNameWithoutExtension(file))!=name) continue;
                    using(var shell=new Shortcut(file)) {
                        var icon=FileIcon(shell.Target);
                        if(icon!=null) return icon;
                    }
                }
            } catch(Exception) {}
        }
        return null;
    }
    sealed class Shortcut:IDisposable {
        object shell,link;
        public string Target;
        public Shortcut(string path) {
            var type=Type.GetTypeFromProgID("WScript.Shell");
            shell=Activator.CreateInstance(type);
            link=type.InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{path});
            Target=(string)link.GetType().InvokeMember("TargetPath",System.Reflection.BindingFlags.GetProperty,null,link,null);
        }
        public void Dispose() {
            System.Runtime.InteropServices.Marshal.ReleaseComObject(link);
            System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
        }
    }
    readonly Dictionary<string,ImageSource> localIcons=new Dictionary<string,ImageSource>();
    async System.Threading.Tasks.Task<ImageSource> ResolveIcon(string source,Windows.ApplicationModel.AppInfo app) {
        var image=await AppIcon(app);
        if(image!=null || String.IsNullOrWhiteSpace(source)) return image;
        string id=app==null?null:app.AppUserModelId;
        string key=id??source;
        if(localIcons.TryGetValue(key,out image)) return image;
        try {image=await System.Threading.Tasks.Task.Run(()=>FindLocal(source,id));}
        catch(Exception ex) {Debug.WriteLine(ex);}
        if(localIcons.Count>=64) localIcons.Clear();
        localIcons[key]=image;
        return image;
    }
    ImageSource PersonalIcon(string source,ImageSource fallback) {
        try {
            var data=Registry.GetValue(settings+@"\Icons",IconKey(source),null) as byte[];
            if(data!=null) return DecodeIcon(data)??fallback;
        } catch(Exception ex) {Debug.WriteLine(ex);}
        return fallback;
    }
    void SelectIcon(string source) {
        var chooser=new OpenFileDialog{Title="Icono para "+source,Filter="Imagen|*.png;*.jpg;*.jpeg;*.ico"};
        if(chooser.ShowDialog()!=true) return;
        try {
            if(new FileInfo(chooser.FileName).Length>4194304) throw new Exception("Elige una imagen de hasta 4 MB.");
            var image=DecodeIcon(File.ReadAllBytes(chooser.FileName));
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using(var stream=new MemoryStream()) {
                encoder.Save(stream);
                Registry.SetValue(settings+@"\Icons",IconKey(source),stream.ToArray(),RegistryValueKind.Binary);
            }
            AppBanner(source,"Icono guardado",1,true,image);
        } catch(Exception ex) {MessageBox.Show(ex.Message,"Isla");}
    }
    static int Unread(string title) {
        var m=Regex.Match(title??"",@"^\s*[\[(](\d{1,6})\+?[\])]\s*");
        return m.Success?int.Parse(m.Groups[1].Value):0;
    }
    readonly Dictionary<int,int> counts=new Dictionary<int,int>();
    readonly DispatcherTimer counterTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
    readonly string[] messengers={"WhatsApp","Telegram","Discord","Slack","Teams","ms-teams","Signal"};
    DateTime lastNativeTime;
    string lastNativeName;
    bool scanning;
    async void ScanCounters() {
        if(Quiet || scanning || !window.IsVisible) return;
        int revision=modeRevision;
        scanning=true;
        try {
            var changes=await System.Threading.Tasks.Task.Run(delegate {
                var changed=new List<Tuple<string,int>>();
                var live=new HashSet<int>();
                foreach(var p in Process.GetProcesses()) {
                    using(p) try {
                        string processName=p.ProcessName;
                        int index=Array.FindIndex(messengers,n=>String.Equals(n,processName,StringComparison.OrdinalIgnoreCase));
                        if(index<0) continue;
                        string name=messengers[index];
                        if(p.MainWindowHandle==IntPtr.Zero) continue;
                        live.Add(p.Id);
                        int old,now=Unread(p.MainWindowTitle);
                        if(counts.TryGetValue(p.Id,out old) && now>old) changed.Add(Tuple.Create(name,now));
                        counts[p.Id]=now;
                    } catch(Exception) {}
                }
                foreach(int id in new List<int>(counts.Keys)) if(!live.Contains(id)) counts.Remove(id);
                return changed;
            });
            foreach(var change in changes) {
                var icon=await ResolveIcon(change.Item1,null);
                if(!counterTimer.IsEnabled || Quiet || revision!=modeRevision) break;
                if(lastNativeName==change.Item1 && (DateTime.UtcNow-lastNativeTime).TotalSeconds<6) continue;
                AppBanner(change.Item1,"Sin leer: "+change.Item2,1,true,icon);
            }
        } catch(Exception ex) {Debug.WriteLine(ex);}
        finally {scanning=false;if(revision!=modeRevision || !counterTimer.IsEnabled) counts.Clear();}
    }
    void ExtraMenu(MenuItem group) {
        var pick=new MenuItem();
        var reset=new MenuItem{Header="Restaurar icono automático"};
        string source=null;
        group.SubmenuOpened+=delegate {
            source=lastSource;
            pick.Header=source==null?"Esperando un aviso":"Elegir icono para "+source;
            pick.IsEnabled=source!=null;
            reset.IsEnabled=source!=null && Registry.GetValue(settings+@"\Icons",IconKey(source),null)!=null;
        };
        pick.Click+=delegate {if(source!=null) SelectIcon(source);};
        reset.Click+=delegate {
            if(source==null) return;
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\DDIsland\Icons",true))
                if(key!=null) key.DeleteValue(IconKey(source),false);
            localIcons.Clear();
            HideNotice();
        };
        var counters=new MenuItem{Header="Detectar contadores de mensajería",IsCheckable=true,IsChecked=Preference("Counters")};
        counterOption=counters;
        counterTimer.Tick+=delegate {ScanCounters();};
        if(counters.IsChecked) counterTimer.Start();
        counters.Click+=delegate {
            Registry.SetValue(settings,"Counters",counters.IsChecked?1:0);
            if(counters.IsChecked) counterTimer.Start();
            else {counterTimer.Stop();if(!scanning) counts.Clear();}
        };
        group.Items.Add(new Separator());group.Items.Add(pick);group.Items.Add(reset);group.Items.Add(counters);
        WebMenu(group);
    }
}
