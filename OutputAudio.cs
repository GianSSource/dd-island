using System;
using System.Runtime.InteropServices;
using System.Windows.Controls;

// Core Audio interfaces. Unused methods preserve the native vtable order.
class OutputAudio {
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices {
        void List(int flow,int state,out Collection items);
        void Default(int flow,int role,out Device device);
    }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Collection {void Count(out uint n); void Item(uint i,out Device device);}
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid iid,int context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object value);
        void Store(int access,out Properties props);
        void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Key {public Guid fmt; public int index;}
    [StructLayout(LayoutKind.Explicit,Size=24)]
    struct Value {[FieldOffset(0)]public ushort kind; [FieldOffset(8)]public IntPtr ptr;}
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value v);
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Properties {void Count();void At();void Get(ref Key key,out Value value);}
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Meter {void Peak(out float value);}
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Volume {
        void Register();void Unregister();void Count();void SetDb();
        void Set(float value,IntPtr context);void GetDb();void Get(out float value);
        void SetChannelDb();void SetChannelScalar();void GetChannelDb();void GetChannelScalar();
        void SetMute();void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
    }
    [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Policy {
        void Mix();void Format();void Reset();void SetFormat();void Period();void SetPeriod();
        void Mode();void SetMode();void Property();void SetProperty();
        void Select([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
    }
    static object Create(string id) {return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id)));}
    Devices devices;
#if !RUST_CORE
    Meter meter;
    Volume volume;
#endif
    string current;
    public void Connect() {
#if RUST_CORE
        NativeCore.isla_audio(0,0);
#else
        try {
            if(devices==null) devices=(Devices)Create("BCDE0395-E52F-467C-8E3D-C4579291692E");
            Device d; devices.Default(0,1,out d);
            string id; d.Id(out id);
            if(id==current && volume!=null && meter!=null) return;
            current=id;
            volume=null; meter=null;
            object v;
            Guid iid=typeof(Volume).GUID;
            d.Activate(ref iid,23,IntPtr.Zero,out v); volume=(Volume)v;
            iid=typeof(Meter).GUID;
            d.Activate(ref iid,23,IntPtr.Zero,out v); meter=(Meter)v;
        } catch(COMException) {current=null;volume=null;meter=null;}
#endif
    }
    public static bool? MicMuted() {
        Devices catalog=null;Device input=null;object endpoint=null;
        try {
            catalog=(Devices)Create("BCDE0395-E52F-467C-8E3D-C4579291692E");
            catalog.Default(1,1,out input);
            Guid iid=typeof(Volume).GUID;
            input.Activate(ref iid,23,IntPtr.Zero,out endpoint);
            bool muted;((Volume)endpoint).GetMute(out muted);
            return muted;
        } catch(COMException) {return null;}
        finally {
            if(endpoint!=null) Marshal.ReleaseComObject(endpoint);
            if(input!=null) Marshal.ReleaseComObject(input);
            if(catalog!=null) Marshal.ReleaseComObject(catalog);
        }
    }
#if RUST_CORE
    public float Peak() {return Math.Max(0,NativeCore.isla_audio(4,0));}
    public double Level {
        get{return NativeCore.isla_audio(1,0);}
        set{NativeCore.isla_audio(2,(float)value);}
    }
    public bool Muted {get{return NativeCore.isla_audio(3,0)>0;}}
#else
    public float Peak() {
        float level=0;
        try {if(meter!=null) meter.Peak(out level);} catch(COMException){meter=null;}
        return level;
    }
    public double Level {
        get {float v=0;try {if(volume!=null) volume.Get(out v);else return -1;} catch(COMException){volume=null;return -1;}return v*100;}
        set {try {if(volume!=null) volume.Set((float)(value/100),IntPtr.Zero);} catch(COMException){volume=null;}}
    }
    public bool Muted {
        get {
            bool muted=false;
            try {if(volume!=null) volume.GetMute(out muted);} catch(COMException){volume=null;}
            return muted;
        }
    }
#endif
    public void Populate(ItemsControl menu) {
        Connect();
#if RUST_CORE
        if(devices==null) devices=(Devices)Create("BCDE0395-E52F-467C-8E3D-C4579291692E");
        Device active; devices.Default(0,1,out active);
        active.Id(out current);
#endif
        Collection list; devices.List(0,1,out list);
        uint count; list.Count(out count);
        for(uint i=0;i<count;i++) {
            Device device; list.Item(i,out device);
            string id; device.Id(out id);
            Properties props; device.Store(0,out props);
            var key=new Key{fmt=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),index=14};
            Value name; props.Get(ref key,out name);
            string title;
            try {title=name.kind==31?Marshal.PtrToStringUni(name.ptr):id;}
            finally {PropVariantClear(ref name);}
            var item=new MenuItem{Header=id==current?"En uso · "+title:title,IsChecked=id==current,ToolTip=title};
            item.Click+=delegate {
                try {
                    var policy=(Policy)Create("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
                    policy.Select(id,1); policy.Select(id,0); Connect();
                } catch(Exception) {System.Diagnostics.Process.Start("ms-settings:sound");}
            };
            if(id==current) menu.Items.Insert(0,item); else menu.Items.Add(item);
        }
    }
}
