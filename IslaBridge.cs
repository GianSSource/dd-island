using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
class IslaBridge {
    static void Main(string[] args) {
        if(args.Length==0 || args[0]!="chrome-extension://hbbchnjkobpjkgcaihbblbighbbkbgcb/") return;
        bool ok=false;
        try {
            var input=new BinaryReader(Console.OpenStandardInput());
            int length=input.ReadInt32();
            if(length<5 || length>65535) return;
            var message=input.ReadBytes(length);
            if(message.Length!=length) return;
            var json=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=65535,RecursionLimit=3};
            var data=json.DeserializeObject(Encoding.UTF8.GetString(message));
            var fields=data as System.Collections.Generic.Dictionary<string,object>;
            string payload=fields==null?data as string:fields["payload"] as string;
            if(String.IsNullOrEmpty(payload)) return;
            var bytes=Encoding.UTF8.GetBytes(payload);
            using(var pipe=new NamedPipeClientStream(".","dd-island-"+WindowsIdentity.GetCurrent().User.Value,PipeDirection.Out,PipeOptions.None,TokenImpersonationLevel.Identification)) {
                pipe.Connect(1500);
                pipe.Write(bytes,0,bytes.Length);ok=true;
            }
        } catch(Exception) {}
        using(var output=new BinaryWriter(Console.OpenStandardOutput())) {
            byte[] reply=Encoding.UTF8.GetBytes(ok?"true":"false");
            output.Write(reply.Length);output.Write(reply);
        }
    }
}
