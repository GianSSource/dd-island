using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Isla {
    public class Memo {
        public string Text {get;set;}
        public bool Star {get;set;}
        public bool Matches(string query,bool stars) {
            return (!stars || Star) && Text.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
        }
    }
    readonly List<Memo> notes=new List<Memo>(),clips=new List<Memo>();
    Memo currentNote;
    StackPanel resultsBox;
    string queryText="";
    bool starsOnly,loadingNote;
    readonly DispatcherTimer noteSave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
    readonly DispatcherTimer clipWatch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    uint sequence;
    void SaveNotes() {
        noteSave.Stop();
        try {
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            Registry.SetValue(settings,"Notes19",json.Serialize(notes));
            Registry.SetValue(settings,"NoteIndex",notes.IndexOf(currentNote));
            Get<TextBlock>("noteState").Text="Guardada en este PC";
        } catch(Exception) {Get<TextBlock>("noteState").Text="Error al guardar";}
    }
    void SelectNote(Memo item) {
        currentNote=item;
        loadingNote=true;
        var field=Get<TextBox>("quickNote");
        field.IsUndoEnabled=false;
        field.Text=item.Text;
        field.IsUndoEnabled=true;
        loadingNote=false;
        Get<TextBlock>("noteState").Text="Nota "+(notes.IndexOf(item)+1)+" de "+notes.Count;
    }
    void NewNote() {
        var item=notes.Find(n=>n.Text.Length==0);
        if(item==null) {
            if(notes.Count>=30) {MessageBox.Show("Límite de 30 notas. Elimina una para continuar.","Isla");return;}
            item=new Memo{Text=""};notes.Insert(0,item);
        }
        SelectNote(item);
        SaveNotes();
        Get<TextBox>("quickNote").Focus();
    }
    void SetupNotes() {
        string saved=Registry.GetValue(settings,"Notes19",null) as string;
        if(!String.IsNullOrEmpty(saved)) {
            var json=new System.Web.Script.Serialization.JavaScriptSerializer();
            notes.AddRange(json.Deserialize<List<Memo>>(saved));
        }
        if(notes.Count==0) notes.Add(new Memo{Text=Registry.GetValue(settings,"QuickNote","") as string??""});
        int index=(int)(Registry.GetValue(settings,"NoteIndex",0)??0);
        SelectNote(notes[index>=0 && index<notes.Count?index:0]);
        var editor=Get<TextBox>("quickNote");
        editor.UndoLimit=50;
        editor.TextChanged+=delegate {
            if(loadingNote) return;
            currentNote.Text=editor.Text;
            Get<TextBlock>("noteState").Text="Guardando…";
            noteSave.Stop();noteSave.Start();
        };
        noteSave.Tick+=delegate {SaveNotes();RefreshResults();};
        Get<Button>("addNote").Click+=delegate {NewNote();};
        Get<Button>("noteList").Click+=delegate {OpenPanel(5);};
        clipWatch.Tick+=delegate {ReadClip();};
        window.Closing+=delegate {clipWatch.Stop();if(noteSave.IsEnabled) SaveNotes();};
    }
    static void StoreClip(List<Memo> list,string value) {
        if(String.IsNullOrWhiteSpace(value) || value.Length>8000) return;
        var item=list.Find(x=>x.Text==value);
        if(item!=null) list.Remove(item);
        else if(list.Count>=30) {
            int last=list.FindLastIndex(x=>!x.Star);
            if(last<0) return;
            list.RemoveAt(last);
        }
        list.Insert(0,item??new Memo{Text=value});
    }
    void ReadClip() {
        uint id=GetClipboardSequenceNumber();
        if(id==0 || id==sequence) return;
        try {
            var data=Clipboard.GetDataObject();
            if(data==null) return;
            sequence=id;
            foreach(string format in new[]{"ExcludeClipboardContentFromMonitorProcessing","CanIncludeInClipboardHistory","Clipboard Viewer Ignore","CanUploadToCloudClipboard"})
                if(data.GetDataPresent(format,false)) return;
            if(!data.GetDataPresent(DataFormats.UnicodeText,false)) return;
            string value=data.GetData(DataFormats.UnicodeText,false) as string;
            if(GetClipboardSequenceNumber()!=id) return;
            StoreClip(clips,value);RefreshResults();
        } catch(Exception ex) {System.Diagnostics.Debug.WriteLine(ex.GetType().Name);}
    }
    Button ToolAction(string label,Action action) {
        var button=new Button{Content=label,Padding=new Thickness(9,6,9,6),Margin=new Thickness(3,0,0,0)};
        button.Click+=delegate {action();};
        return button;
    }
    void ShowEditor(Memo item) {
        if(dashboard!=null) dashboard.Close();
        Show();Expand(true);Widget(4);window.Activate();
        if(item==null) NewNote();else SelectNote(item);
        SaveNotes();
        Get<TextBox>("quickNote").Focus();
    }
    void RenderProductivity() {
        var toggle=ToolAction(clipWatch.IsEnabled?"Desactivar y borrar":"Activar esta sesión",delegate {
            if(clipWatch.IsEnabled) {clipWatch.Stop();clips.Clear();queryText="";}
            else {sequence=GetClipboardSequenceNumber();clipWatch.Start();}
            RenderSection();
        });
        AddCard("Portapapeles",toggle,"Hasta 30 textos en memoria. Puede incluir datos sensibles. Se borran al desactivar o salir, incluidos los favoritos.");
        var row=new DockPanel{Margin=new Thickness(0,3,0,10)};
        var filter=ToolAction(starsOnly?"★ Favoritos":"☆ Favoritos",delegate {starsOnly=!starsOnly;RenderSection();});
        var create=ToolAction("+ Nota",delegate {ShowEditor(null);});
        foreach(var button in new[]{create,filter}) {DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);}
        var search=new TextBox{Text=queryText,Background=Ink("#292931"),Foreground=System.Windows.Media.Brushes.White,
            CaretBrush=System.Windows.Media.Brushes.White,Padding=new Thickness(8),BorderThickness=new Thickness(0),ToolTip="Buscar en notas y copias"};
        search.TextChanged+=delegate {queryText=search.Text;RefreshResults();};
        body.Children.Add(new TextBlock{Text="Buscar en notas y copias",Foreground=Ink("#BEBBC9")});
        row.Children.Add(search);body.Children.Add(row);
        resultsBox=new StackPanel();body.Children.Add(resultsBox);RefreshResults();
    }
    void RefreshResults() {
        if(resultsBox==null) return;
        resultsBox.Children.Clear();
        AddResults(notes,true);
        if(clipWatch.IsEnabled) AddResults(clips,false);
    }
    void AddResults(List<Memo> list,bool local) {
        var found=list.FindAll(x=>x.Matches(queryText.Trim(),starsOnly));
        var heading=new DockPanel{Margin=new Thickness(0,6,0,7)};
        if(!local && clips.Count>0) {
            var clear=ToolAction("Vaciar",delegate {clips.Clear();RefreshResults();});
            DockPanel.SetDock(clear,Dock.Right);heading.Children.Add(clear);
        }
        heading.Children.Add(new TextBlock{Text=(local?"Notas locales":"Copias de esta sesión")+" · "+found.Count,VerticalAlignment=VerticalAlignment.Center});
        resultsBox.Children.Add(heading);
        foreach(var entry in found) {
            var item=entry;
            var row=new DockPanel{Margin=new Thickness(0,0,0,6)};
            var remove=ToolAction("×",delegate {
                if(local && MessageBox.Show(dashboard,"¿Eliminar esta nota del equipo?","Isla",MessageBoxButton.YesNo)!=MessageBoxResult.Yes) return;
                list.Remove(item);
                if(local) {
                    if(notes.Count==0) notes.Add(new Memo{Text=""});
                    if(item==currentNote) SelectNote(notes[0]);
                    SaveNotes();
                }
                RefreshResults();
            });
            remove.ToolTip="Eliminar";
            var star=ToolAction(item.Star?"★":"☆",delegate {item.Star=!item.Star;if(local) SaveNotes();RefreshResults();});
            star.ToolTip="Cambiar favorito";
            star.Foreground=item.Star?Ink("#FFD37D"):Ink("#BEBBC9");
            var copy=ToolAction("Copiar",delegate {
                try {if(item.Text.Length>0) Clipboard.SetText(item.Text);}
                catch(COMException) {MessageBox.Show("Portapapeles ocupado. Vuelve a intentarlo.");}
            });
            foreach(var button in new[]{remove,copy,star}) {DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);}
            var preview=new TextBlock{Text=item.Text==""?"Nota vacía":item.Text.Replace('\n',' ').Replace('\r',' '),TextTrimming=TextTrimming.CharacterEllipsis};
            if(local) {
                var edit=ToolAction("",delegate {ShowEditor(item);});
                edit.Content=preview;edit.HorizontalContentAlignment=HorizontalAlignment.Stretch;row.Children.Add(edit);
            } else {preview.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(preview);}
            resultsBox.Children.Add(row);
        }
    }
    void TestProductivity() {
        var sample=new List<Memo>();
        var original=currentNote;
        var temp=new Memo{Text="Segunda nota",Star=true};
        notes.Add(temp);
        SelectNote(temp);
        var field=Get<TextBox>("quickNote");
        if(field.Text!=temp.Text || field.CanUndo || noteSave.IsEnabled) throw new Exception("Cambio de nota");
        notes.Remove(temp);SelectNote(original);
        var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
        var restored=serializer.Deserialize<Memo>(serializer.Serialize(temp));
        if(!restored.Matches("segunda",true)) throw new Exception("Restauración de notas");
        StoreClip(sample,"Prueba");sample[0].Star=true;
        for(int i=0;i<40;i++) StoreClip(sample,i.ToString());
        StoreClip(sample,"Prueba");StoreClip(sample," ");
        if(sample.Count!=30 || !sample[0].Matches("PRUE",true) || sample[1].Matches("",true) || clipWatch.IsEnabled)
            throw new Exception("Favoritos y portapapeles");
    }
}
