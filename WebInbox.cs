using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

partial class Isla {
    NamedPipeServerStream webPipe;
    MenuItem webToggle;
    static string PipeName() {return "dd-island-"+WindowsIdentity.GetCurrent().User.Value;}
    void WebMenu(MenuItem group) {
        webToggle=new MenuItem{Header="Recibir avisos de la extensión",IsCheckable=true,IsChecked=Preference("WebInbox")};
        webToggle.Click+=delegate {
            Registry.SetValue(settings,"WebInbox",webToggle.IsChecked?1:0);
            if(webToggle.IsChecked) ListenWeb();
            else if(webPipe!=null) webPipe.Dispose();
        };
        group.Items.Add(webToggle);
        window.Closed+=delegate {webToggle.IsChecked=false;if(webPipe!=null) webPipe.Dispose();};
        if(webToggle.IsChecked) window.Dispatcher.BeginInvoke(new Action(ListenWeb));
    }
    async void ListenWeb() {
        if(webPipe!=null) return;
        while(webToggle.IsChecked) {
            bool retry=false;
            try {
                var acl=new PipeSecurity();
                acl.SetAccessRuleProtection(true,false);
                acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
                using(webPipe=new NamedPipeServerStream(PipeName(),PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,acl)) {
                    await System.Threading.Tasks.Task.Factory.FromAsync(webPipe.BeginWaitForConnection,webPipe.EndWaitForConnection,null);
                    var bytes=new byte[65536];
                    int total=0;
                    while(total<bytes.Length) {
                        int n=await webPipe.ReadAsync(bytes,total,bytes.Length-total);
                        if(n==0) break;
                        total+=n;
                    }
                    if(webToggle.IsChecked && total>0 && total<bytes.Length) ReceiveWeb(Encoding.UTF8.GetString(bytes,0,total));
                }
            } catch(ObjectDisposedException) { }
              catch(Exception ex) {System.Diagnostics.Debug.WriteLine(ex);retry=true;}
            finally {webPipe=null;}
            if(retry) await System.Threading.Tasks.Task.Delay(500);
        }
    }
    void ReceiveWeb(string message) {
        if(message.StartsWith("pages-v1:")) {ImportPages(message.Substring(9));return;}
        if(Quiet) return;
        var fields=message.Split('|');
        if(fields.Length!=3 || !Regex.IsMatch(fields[0],@"\A[a-z0-9.-]{1,253}\z") || !Regex.IsMatch(fields[1],@"\A[0-9]{1,6}\z")) return;
        ImageSource image=null;
        try {if(fields[2].Length>0) image=DecodeIcon(Convert.FromBase64String(fields[2]));}
        catch(Exception ex) {System.Diagnostics.Debug.WriteLine(ex);}
        AppBanner(fields[0],fields[1]=="0"?"Conectado":"Sin leer: "+fields[1],1,true,image);
    }
}
