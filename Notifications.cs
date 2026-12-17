using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

partial class Isla {
    readonly DispatcherTimer inbox=new DispatcherTimer {Interval=TimeSpan.FromSeconds(2)};
    MenuItem enabledItem, titleItem, notificationStatus;
    bool showingApp, checking;
    int generation;
    DateTimeOffset since;
    HashSet<string> previous;
    const string notificationKey="WindowsNotifications";

    static bool Preference(string key) {
        return (int)(Registry.GetValue(settings,key,0)??0)==1;
    }
    static string Summary(string title,int count,bool details) {
        if(count>1) return count+" avisos nuevos";
        return details && !String.IsNullOrWhiteSpace(title)?title.Replace('\r',' ').Replace('\n',' ').Trim():"Nuevo aviso";
    }
    void AppBanner(string app,string title,int count,bool details) {
        string detail=Summary(title,count,details);
        // Keep the source readable even when a title is long.
        if(detail.Length>24) detail=new System.Globalization.StringInfo(detail).SubstringByTextElements(0,Math.Min(21,new System.Globalization.StringInfo(detail).LengthInTextElements))+"…";
        Get<TextBlock>("status").MaxWidth=147;
        Get<TextBlock>("status").TextTrimming=TextTrimming.CharacterEllipsis;
        Notice("\uE7E7",app,detail,Brushes.LightSkyBlue,true);
    }
    void StopInbox(string status) {
        generation++;
        inbox.Stop();
        previous=null;
        enabledItem.IsChecked=false;
        notificationStatus.Header=status;
        if(showingApp) HideNotice();
        Registry.SetValue(settings,notificationKey,0);
    }
    async void EnableInbox(bool ask) {
        int request=++generation;
        enabledItem.IsEnabled=false;
        try {
            var listener=UserNotificationListener.Current;
            var access=listener.GetAccessStatus();
            if(ask && access!=UserNotificationListenerAccessStatus.Allowed)
                access=await Read(listener.RequestAccessAsync());
            if(request!=generation) return;
            if(access!=UserNotificationListenerAccessStatus.Allowed) {
                StopInbox("Sin permiso de Windows");
                if(ask) MessageBox.Show("Windows no ha concedido acceso. Revisa Configuración > Privacidad > Notificaciones y vuelve a activar los avisos.","Isla");
                return;
            }
            since=DateTimeOffset.Now;
            previous=null;
            enabledItem.IsChecked=true;
            notificationStatus.Header="Conectando…";
            Registry.SetValue(settings,notificationKey,1);
            inbox.Start();
            CheckInbox();
        } catch(Exception ex) {Unavailable(ex);}
        finally {enabledItem.IsEnabled=true;}
    }
    void Unavailable(Exception ex) {
        StopInbox("Acceso no disponible ("+ex.HResult.ToString("X8")+")");
        AppBanner("Windows","Sin acceso",1,true);
    }
    async void CheckInbox() {
        if(checking || !inbox.IsEnabled) return;
        checking=true;
        int request=generation;
        try {
            var listener=UserNotificationListener.Current;
            if(listener.GetAccessStatus()!=UserNotificationListenerAccessStatus.Allowed) {
                StopInbox("Permiso revocado");return;
            }
            var items=await Read(listener.GetNotificationsAsync(NotificationKinds.Toast));
            if(request!=generation) return;
            var now=new HashSet<string>();
            UserNotification latest=null;
            int count=0;
            bool multiple=false;
            foreach(var item in items) {
                string key=item.Id+"/"+item.CreationTime.UtcTicks;
                now.Add(key);
                if(item.CreationTime<since || (previous!=null && previous.Contains(key))) continue;
                if(latest!=null && (latest.AppInfo==null || item.AppInfo==null || latest.AppInfo.AppUserModelId!=item.AppInfo.AppUserModelId)) multiple=true;
                if(latest==null || latest.CreationTime<item.CreationTime) latest=item;
                count++;
            }
            previous=now;
            notificationStatus.Header="Activo · Solo avisos nuevos";
            if(latest==null || !window.IsVisible) return;
            string source=multiple?"Aplicaciones":latest.AppInfo==null?"Windows":latest.AppInfo.DisplayInfo.DisplayName;
            string title=null;
            if(titleItem.IsChecked && count==1 && latest.Notification!=null && latest.Notification.Visual!=null) {
                var binding=latest.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
                if(binding!=null) foreach(var line in binding.GetTextElements()) {title=line.Text;break;}
            }
            AppBanner(String.IsNullOrWhiteSpace(source)?"Windows":source,title,count,titleItem.IsChecked);
        } catch(Exception ex) {if(request==generation) Unavailable(ex);}
        finally {checking=false;}
    }
    void NotificationMenu(ContextMenu menu) {
        var group=new MenuItem{Header="Notificaciones de aplicaciones"};
        notificationStatus=new MenuItem{Header="Desactivadas",IsEnabled=false};
        enabledItem=new MenuItem{Header="Activar avisos de Windows",IsCheckable=true};
        titleItem=new MenuItem{Header="Mostrar también el título",IsCheckable=true,IsChecked=Preference("NotificationTitle")};
        enabledItem.Click+=delegate {
            if(!enabledItem.IsChecked) {StopInbox("Desactivadas");return;}
            if(MessageBox.Show("Isla necesita acceso a las notificaciones de Windows de todas las aplicaciones. Las procesa en este PC sin guardar mensajes. También pueden aparecer avisos silenciados por Windows. ¿Activar?","Isla",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                EnableInbox(true);
            else enabledItem.IsChecked=false;
        };
        titleItem.Click+=delegate {
            if(showingApp) HideNotice();
            Registry.SetValue(settings,"NotificationTitle",titleItem.IsChecked?1:0);
        };
        var preview=new MenuItem{Header="Probar con un ejemplo"};
        preview.Click+=delegate {AppBanner("Mensajes","Reunión de equipo",1,titleItem.IsChecked);};
        group.Items.Add(notificationStatus);group.Items.Add(enabledItem);group.Items.Add(titleItem);group.Items.Add(preview);
        menu.Items.Add(group);
        inbox.Tick+=delegate {CheckInbox();};
        window.Closed+=delegate {generation++;inbox.Stop();};
        if(Preference(notificationKey)) window.Dispatcher.BeginInvoke(new Action(delegate {EnableInbox(false);}));
    }
    string PermissionStatus() {
        try {return UserNotificationListener.Current.GetAccessStatus().ToString();}
        catch(Exception ex) {return ex.HResult.ToString("X8");}
    }
    void TestNotifications() {
        if(Summary("Privado",1,false)!="Nuevo aviso" ||
           Summary("Ejemplo",1,true)!="Ejemplo" ||
           Summary("Privado",3,true)!="3 avisos nuevos") throw new Exception("Error al agrupar avisos");
    }
}
