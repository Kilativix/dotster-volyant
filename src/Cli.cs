using System;
using System.Linq;
using System.Text;
namespace Dotster {
    public static class CliProgram {
        public static int Main(string[] args) {
            Console.OutputEncoding=new UTF8Encoding(false);
            try {
                if(args.Length>0 && args[0]=="--cli") args=args.Skip(1).ToArray();
                if(args.Length==0 || args[0]=="help" || args[0]=="--help") { Console.WriteLine(Commands.Help); return 0; }
                if(args[0]=="self-test") {
                    if(args.Length!=1) throw new ArgumentException(Commands.Help);
                    Console.WriteLine(Commands.SelfTest());
                } else if(args[0]=="avatar") {
                    if(args.Length!=2)throw new ArgumentException(Commands.Help);
                    AvatarStore.InstallPng(args[1],Store.DefaultDirectory);
                    Console.WriteLine("Avatar synchronized. Dotster reloads it automatically.");
                } else Console.WriteLine(Commands.Run(args,new Store(Store.DefaultDirectory)));
                return 0;
            } catch(Exception e) { Console.Error.WriteLine("Error: "+e.Message); return 1; }
        }
    }
}
