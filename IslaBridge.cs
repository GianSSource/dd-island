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
            // Only accept a JSON string containing ASCII host|count|base64.
            if(message.Length!=length || message[0]!=34 || message[length-1]!=34) return;
            using(var pipe=new NamedPipeClientStream(".","dd-island-"+WindowsIdentity.GetCurrent().User.Value,PipeDirection.Out,PipeOptions.None,TokenImpersonationLevel.Identification)) {
                pipe.Connect(1500);
                pipe.Write(message,1,length-2);ok=true;
            }
        } catch(Exception) {}
        using(var output=new BinaryWriter(Console.OpenStandardOutput())) {
            byte[] reply=Encoding.UTF8.GetBytes(ok?"true":"false");
            output.Write(reply.Length);output.Write(reply);
        }
    }
}
