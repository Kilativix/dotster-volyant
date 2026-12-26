using System;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Dotster {
    public sealed class TaskRecord {
        public string id { get; set; }
        public string title { get; set; }
        public string status { get; set; }
        public int? progress { get; set; }
        public string detail { get; set; }
        public string tool { get; set; }
        public string project { get; set; }
        public string resume { get; set; }
        public int? etaSeconds { get; set; }
        public string created { get; set; }
        public string updated { get; set; }
    }
    public sealed class ProjectRecord {
        public string id { get; set; }
        public string title { get; set; }
        public string detail { get; set; }
        public string updated { get; set; }
    }
    public sealed class State {
        public int schema { get; set; }
        public Dictionary<string, TaskRecord> tasks { get; set; }
        public Dictionary<string, ProjectRecord> projects { get; set; }
        public State() { schema=1; tasks=new Dictionary<string,TaskRecord>(StringComparer.Ordinal); projects=new Dictionary<string,ProjectRecord>(StringComparer.Ordinal); }
    }

    public sealed class Store {
        public const int MaxBytes=20000000;
        private readonly string directory, stateFile, lockFile;
        public string DirectoryPath { get { return directory; } }
        public string StatePath { get { return stateFile; } }
        public static string DefaultDirectory {
            get {
                string p=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (String.IsNullOrEmpty(p)) throw new IOException("LocalAppData folder not found.");
                return Path.Combine(p,"Dotster");
            }
        }
        public Store(string location) {
            directory=Path.GetFullPath(location); stateFile=Path.Combine(directory,"state.json"); lockFile=Path.Combine(directory,"state.lock");
            Directory.CreateDirectory(directory);
            RejectLink(directory); RejectLink(stateFile); RejectLink(lockFile);
            using (Acquire()) {
                if(File.Exists(stateFile)) ReadUnlocked();
                else WriteUnlocked(new State());
            }
        }
        private static void RejectLink(string path) {
            if((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("The local data path must not be a link.");
        }
        // Exclusive sharing, automatically released even after a crash. Never spin in background.
        private FileStream Acquire(int maxWait=3000) {
            RejectLink(directory); RejectLink(lockFile);
            DateTime deadline=DateTime.UtcNow.AddMilliseconds(maxWait);
            do {
                try { return new FileStream(lockFile,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
                catch(IOException) { if(DateTime.UtcNow>=deadline) break; Thread.Sleep(35); }
            } while(true);
            throw new IOException("Local data is busy. Try once more later.");
        }
        public static JavaScriptSerializer Serializer() {
            JavaScriptSerializer j = new JavaScriptSerializer(); j.MaxJsonLength=MaxBytes; j.RecursionLimit=48; return j;
        }
        public State Read(int maxWait=3000) { using(Acquire(maxWait)) { return ReadUnlocked(); } }
        private State ReadUnlocked() {
            RejectLink(stateFile);
            FileInfo f=new FileInfo(stateFile);
            if(!f.Exists || f.Length>MaxBytes) throw new IOException("Invalid data file size.");
            State s;
            using(FileStream r=new FileStream(stateFile,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(StreamReader reader=new StreamReader(r,new UTF8Encoding(false,true),true))
                s=Serializer().Deserialize<State>(reader.ReadToEnd());
            if(s==null || s.schema!=1 || s.tasks==null || s.projects==null)
                throw new IOException("Unsupported or damaged data file. It was not reset.");
            foreach(KeyValuePair<string,TaskRecord> kv in s.tasks) {
                TaskRecord t=kv.Value;
                if(t==null || kv.Key!=t.id || !Commands.ValidID(t.id) || !Commands.Statuses.Contains(t.status) || String.IsNullOrEmpty(t.title) ||
                    (t.progress.HasValue && (t.progress.Value<0 || t.progress.Value>100)))
                    throw new IOException("Damaged task card. Data left unchanged.");
            }
            foreach(KeyValuePair<string,ProjectRecord> kv in s.projects)
                if(kv.Value==null || kv.Key!=kv.Value.id || !Commands.ValidID(kv.Value.id) || String.IsNullOrEmpty(kv.Value.title))
                    throw new IOException("Damaged project. Data left unchanged.");
            return s;
        }
        private void WriteUnlocked(State state) {
            RejectLink(stateFile);
            string tmp=Path.Combine(directory,"state-"+Guid.NewGuid().ToString("N")+".tmp");
            byte[] data=new UTF8Encoding(false).GetBytes(Serializer().Serialize(state));
            if(data.Length>MaxBytes) throw new IOException("Data file size limit exceeded.");
            try {
                using(FileStream f = new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    f.Write(data,0,data.Length); f.Flush(true);
                }
                // Same-volume atomic replace. No delete-and-rewrite fallback; preserve existing file on failure.
                if(File.Exists(stateFile)) File.Replace(tmp,stateFile,null);
                else File.Move(tmp,stateFile);
            } finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }
        public void Update(Action<State> fn) {
            using(Acquire()) { State s=ReadUnlocked(); fn(s); WriteUnlocked(s); }
        }
    }

    // Local image only; no network, credentials, or profile scraping in Dotster.
    public static class AvatarStore {
        public const int MaxBytes=8*1024*1024;
        private static readonly byte[] Signature=new byte[]{137,80,78,71,13,10,26,10};
        public static Bitmap Normalize(Image source) {
            if(source.Width<1||source.Height<1||source.Width>8192||source.Height>8192||((long)source.Width*source.Height)>24000000)
                throw new IOException("Avatar dimensions are too large.");
            Bitmap result=new Bitmap(512,512,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try {
                using(Graphics g=Graphics.FromImage(result)){
                    g.Clear(Color.Transparent); g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    float scale=Math.Min(512f/source.Width,512f/source.Height);
                    float w=source.Width*scale,h=source.Height*scale;
                    g.DrawImage(source,new RectangleF((512-w)/2,(512-h)/2,w,h));
                }
                return result;
            } catch {result.Dispose();throw;}
        }
        private static byte[] ReadBounded(string path) {
            using(FileStream input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(input.Length<1||input.Length>MaxBytes)throw new IOException("Choose a non-empty image under 8 MB.");
                byte[] bytes=new byte[(int)input.Length]; int offset=0;
                while(offset<bytes.Length){int n=input.Read(bytes,offset,bytes.Length-offset);if(n==0)throw new IOException("Incomplete image");offset+=n;}
                if(input.ReadByte()!=-1)throw new IOException("Image changed while reading");
                return bytes;
            }
        }
        public static Bitmap ReadImage(string path) {
            byte[] data=ReadBounded(path);
            using(MemoryStream input=new MemoryStream(data,false))
            using(Image source=Image.FromStream(input,true,true))return Normalize(source);
        }
        private static void ValidatePng(byte[] bytes) {
            if(bytes.Length<24||bytes.Length>MaxBytes||!Signature.SequenceEqual(bytes.Take(8))||
                bytes[12]!=73||bytes[13]!=72||bytes[14]!=68||bytes[15]!=82)
                throw new IOException("Avatar must be a PNG file under 8 MB.");
            uint width=((uint)bytes[16]<<24)|((uint)bytes[17]<<16)|((uint)bytes[18]<<8)|bytes[19];
            uint height=((uint)bytes[20]<<24)|((uint)bytes[21]<<16)|((uint)bytes[22]<<8)|bytes[23];
            if(width<1||height<1||width>8192||height>8192||((ulong)width*height)>24000000)
                throw new IOException("Avatar dimensions are too large.");
            using(MemoryStream input=new MemoryStream(bytes,false))
            using(Image source=Image.FromStream(input,true,true)){
                if(source.RawFormat.Guid!=System.Drawing.Imaging.ImageFormat.Png.Guid||source.Width!=width||source.Height!=height)
                    throw new IOException("Invalid PNG image.");
                using(Bitmap decoded=Normalize(source)) { }
            }
        }
        private static string SafeDestination(string location) {
            string dir=Path.GetFullPath(location),path=Path.Combine(dir,"avatar.png");
            Directory.CreateDirectory(dir);
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0||
                (File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0))
                throw new IOException("Avatar storage must not be a link.");
            return path;
        }
        private static void SavePngBytes(byte[] bytes,string location) {
            ValidatePng(bytes);
            string path=SafeDestination(location);
            if(File.Exists(path))try{if(ReadBounded(path).SequenceEqual(bytes))return;}catch(IOException){}
            string temp=Path.Combine(Path.GetDirectoryName(path),"avatar-"+Guid.NewGuid().ToString("N")+".tmp");
            try {
                using(FileStream output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    output.Write(bytes,0,bytes.Length);output.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            } finally {if(File.Exists(temp))File.Delete(temp);}
        }
        public static void InstallPng(string file,string location) {SavePngBytes(ReadBounded(file),location);}
        public static void SaveImage(Image image,string location) {
            using(Bitmap normalized=Normalize(image))
            using(MemoryStream png=new MemoryStream()){
                normalized.Save(png,System.Drawing.Imaging.ImageFormat.Png);SavePngBytes(png.ToArray(),location);
            }
        }
        public static void Reset(string location) {
            string path=SafeDestination(location);if(File.Exists(path))File.Delete(path);
        }
        public static void SelfTest(string root) {
            string path=Path.Combine(root,"fixture.png"), dest=Path.Combine(root,"avatars");
            using(Bitmap b=new Bitmap(16,16)){b.SetPixel(0,0,Color.Red);b.Save(path,System.Drawing.Imaging.ImageFormat.Png);}
            byte[] expected=File.ReadAllBytes(path);
            InstallPng(path,dest);InstallPng(path,dest);
            string avatar=Path.Combine(dest,"avatar.png");
            if(!expected.SequenceEqual(File.ReadAllBytes(avatar)))throw new Exception("FAIL: exact avatar bytes");
            using(Bitmap read=ReadImage(avatar))if(read.Width!=512||read.Height!=512)throw new Exception("FAIL: render avatar");
            string bad=Path.Combine(root,"invalid.png");File.WriteAllBytes(bad,new byte[]{1,2,3});
            bool rejected=false;try{InstallPng(bad,dest);}catch{rejected=true;}
            if(!rejected||!expected.SequenceEqual(File.ReadAllBytes(avatar)))throw new Exception("FAIL: invalid avatar preserves existing image");
            Reset(dest);if(File.Exists(avatar))throw new Exception("FAIL: reset avatar");
        }
    }

    public static class Commands { 
        public static readonly HashSet<string> Statuses=new HashSet<string>(
            new string[]{"running","queued","review","waiting","blocked","deferred","failed","complete","cancelled","unknown"},StringComparer.Ordinal);
        public const string Help="Dotster - local CLI\n"
            +"  --cli show\n  --cli bootstrap\n  --cli task ID \"Title\" STATUS [--progress 0..100|unknown] [--detail \"Note\"] [--tool \"App\"] [--eta-seconds N] [--resume-prompt \"Resume prompt\"] [--project ID]\n"
            +"  --cli project ID \"Title\" [--detail \"Description\"]\n  --cli avatar \"C:\\\\path\\\\avatar.png\"\n  --cli self-test\n"
            +"Statuses: running, queued, review, waiting, blocked, deferred, failed, complete, cancelled, unknown.\n"
            +"Without --progress the previous value is kept; --progress unknown clears it, complete sets 100.";
        public static bool ValidID(string s) { return s!=null && Regex.IsMatch(s,@"\A[A-Za-z0-9._-]{1,80}\z",RegexOptions.CultureInvariant); }
        public static string Now() { return DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture); }
        private static void ValidateTitle(string title) {
            if(String.IsNullOrWhiteSpace(title)||title.Length>200) throw new ArgumentException("Title must be 1-200 characters.");
        }
        private static Dictionary<string,string> Opt(string[] args,int start,string[] allowed) {
            HashSet<string> good=new HashSet<string>(allowed,StringComparer.Ordinal);
            Dictionary<string,string> d=new Dictionary<string,string>(StringComparer.Ordinal);
            for(int i=start;i<args.Length;i+=2) {
                if(i+1>=args.Length || !good.Contains(args[i]) || d.ContainsKey(args[i])) throw new ArgumentException("Unknown or incomplete option: "+args[i]);
                d.Add(args[i],args[i+1]);
            }
            return d;
        }
        private static string Limit(string v,int n) {
            if(v.Length>n) throw new ArgumentException("Option value is too long. Maximum: "+n);
            return v;
        }
        private static int ParseInt(string s,int min,int max) {
            int n; if(!Int32.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n)||n<min||n>max) throw new ArgumentException("Expected a number from "+min+" to "+max+".");
            return n;
        }
        public static string Run(string[] args, Store store) {
            if(args.Length==0 || args[0]=="help" || args[0]=="--help") return Help;
            if(args[0]=="bootstrap") {
                if(args.Length!=1) throw new ArgumentException(Help);
                return "Local data is ready.";
            }
            if(args[0]=="show") {
                if(args.Length!=1) throw new ArgumentException(Help);
                return Store.Serializer().Serialize(store.Read());
            }
            if(args[0]=="project") {
                if(args.Length<3 || !ValidID(args[1])) throw new ArgumentException(Help);
                ValidateTitle(args[2]);
                Dictionary<string,string> o=Opt(args,3,new string[]{"--detail"});
                store.Update(delegate(State s) {
                    ProjectRecord p;
                    if(!s.projects.TryGetValue(args[1],out p)) p=new ProjectRecord{id=args[1],detail=""};
                    p.title=args[2]; p.updated=Now();
                    if(o.ContainsKey("--detail")) p.detail=Limit(o["--detail"],4000);
                    s.projects[p.id]=p;
                });
                return "Project updated: "+args[1];
            }
            if(args[0]=="task") {
                if(args.Length<4 || !ValidID(args[1]) || !Statuses.Contains(args[3])) throw new ArgumentException(Help);
                ValidateTitle(args[2]); string id=args[1],status=args[3];
                Dictionary<string,string> o=Opt(args,4,new string[]{"--detail","--progress","--tool","--system","--eta-seconds","--resume-prompt","--project"});
                if(o.ContainsKey("--tool")&&o.ContainsKey("--system")) throw new ArgumentException("Use either --tool or --system.");
                int? progress=null, eta=null;
                bool hasProgress=o.ContainsKey("--progress");
                if(hasProgress && o["--progress"]!="unknown") {
                    progress=ParseInt(o["--progress"],0,100);
                    if(progress.Value==100 && status!="complete") throw new ArgumentException("100% is only allowed with complete.");
                }
                bool hasEta=o.ContainsKey("--eta-seconds");
                if(hasEta) { int n=ParseInt(o["--eta-seconds"],0,604800); if(n!=0) eta=n; }
                if(o.ContainsKey("--project")&&!ValidID(o["--project"])) throw new ArgumentException("Invalid project ID.");
                store.Update(delegate(State s) {
                    TaskRecord t;
                    if(!s.tasks.TryGetValue(id,out t)) t=new TaskRecord{id=id,detail="",tool="",created=Now()};
                    t.title=args[2]; t.status=status; t.updated=Now();
                    if(hasProgress) t.progress=progress;
                    else if(status!="complete" && t.progress==100) t.progress=null; // reopening a completed task must not show false 100%
                    if(status=="complete") { t.progress=100; t.etaSeconds=null; }
                    else if(hasEta) t.etaSeconds=eta;
                    if(o.ContainsKey("--detail")) t.detail=Limit(o["--detail"],4000);
                    if(o.ContainsKey("--tool")) t.tool=Limit(o["--tool"],80);
                    if(o.ContainsKey("--system")) t.tool=Limit(o["--system"],80);
                    if(o.ContainsKey("--project")) t.project=o["--project"];
                    if(o.ContainsKey("--resume-prompt")) t.resume=Limit(o["--resume-prompt"],4000);
                    s.tasks[id]=t;
                });
                return "Updated: "+id+" · "+status;
            }
            throw new ArgumentException(Help);
        }
        private static void Require(bool good,string description) { if(!good) throw new Exception("FAIL: "+description); }
        public static string SelfTest() {
            string root=Path.Combine(Path.GetTempPath(),"dotster-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try {
                Store a=new Store(Path.Combine(root,"A")), b=new Store(Path.Combine(root,"B"));
                Require(a.Read().tasks.Count==0 && b.Read().tasks.Count==0,"new stores are empty");
                Run(new string[]{"project","p","Project","--detail","Description"},a);
                Run(new string[]{"task","test","Test","running","--progress","25","--project","p","--tool","Blender","--eta-seconds","120"},a);
                Run(new string[]{"task","test","Test","running","--detail","Midway step"},a);
                State s=a.Read(); Require(s.tasks.Count==1 && s.tasks["test"].progress==25 && s.tasks["test"].etaSeconds==120 && s.tasks["test"].tool=="Blender","progress and fields kept");
                Run(new string[]{"task","test","Test","review"},a);
                Require(a.Read().tasks["test"].progress==25,"review keeps progress");
                Run(new string[]{"task","test","Test","complete"},a);
                Require(a.Read().tasks["test"].progress==100 && !a.Read().tasks["test"].etaSeconds.HasValue,"completion");
                Run(new string[]{"task","test","Test","running"},a);
                Require(!a.Read().tasks["test"].progress.HasValue,"completed task reopened with unknown progress");
                Require(QuietMinutes(new TaskRecord{status="running",updated=DateTime.UtcNow.AddMinutes(-11).ToString("o")})>=11,"quiet detection");
                Require(QuietMinutes(new TaskRecord{status="running",updated=DateTime.UtcNow.AddMinutes(-9).ToString("o")})==0,"fresh task not quiet");
                Require(QuietMinutes(new TaskRecord{status="complete",updated=DateTime.UtcNow.AddMinutes(-20).ToString("o")})==0,"completed task not quiet");
                Run(new string[]{"task","test","Test","running","--progress","unknown"},a);
                Require(!a.Read().tasks["test"].progress.HasValue,"explicit reset");
                Run(new string[]{"task","test","Test","deferred","--resume-prompt","Resume"},a);
                Require(a.Read().tasks["test"].resume=="Resume","resume prompt");
                bool rejected=false; try{Run(new string[]{"task","test","Test","running","--progress","125"},a);}catch(ArgumentException){rejected=true;}
                Require(rejected && a.Read().tasks["test"].status=="deferred","errors leave data unchanged");
                Require(b.Read().tasks.Count==0 && b.Read().projects.Count==0,"isolation");
                // Multiple real writers using separate Store instances, no lost card.
                Exception failure=null; object guard=new object(); List<Thread> workers=new List<Thread>();
                for(int i=0;i<8;i++){int n=i; Thread t=new Thread(delegate(){try{Store c=new Store(a.DirectoryPath);Run(new string[]{"task","worker"+n,"Parallel task","queued"},c);}catch(Exception e){lock(guard){failure=e;}}});workers.Add(t);t.Start();}
                foreach(Thread worker in workers) worker.Join();
                Require(failure==null && a.Read().tasks.Count==9,"parallel local writes");
                Store corrupted=new Store(Path.Combine(root,"corrupt"));
                string broken="{invalid}";
                File.WriteAllText(corrupted.StatePath,broken,new UTF8Encoding(false));
                bool stopped=false;try{new Store(corrupted.DirectoryPath);}catch(Exception){stopped=true;}
                Require(stopped && File.ReadAllText(corrupted.StatePath)==broken,"damaged data is not reset");
                // Ensure persisted JSON is readable through the actual show entry.
                Require(Run(new string[]{"show"},a).Contains("worker7"),"show");
                AvatarStore.SelfTest(root);
                return "PASS: isolated stores; project; create/update/complete; progress keep/reset/reopen; quiet threshold; deferred task; bad command rejected; 8 parallel writes; damaged data preserved; exact PNG avatar; invalid avatar preserves previous; reset avatar; show.";
            } finally { Directory.Delete(root,true); }
        }
        public const int QuietAfterMinutes=10;
        // Minutes since the last update of a running task, or 0 while it is still fresh.
        public static int QuietMinutes(TaskRecord t) {
            DateTime d;
            if(t.status!="running"||!DateTime.TryParse(t.updated,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out d))return 0;
            double m=(DateTime.UtcNow-d.ToUniversalTime()).TotalMinutes;
            return m<QuietAfterMinutes?0:(int)Math.Min(m,100000);
        }
        public static string Age(int minutes) { return minutes<60?minutes+" MIN":minutes<2880?(minutes/60)+" H":(minutes/1440)+" D"; }
        public static bool Done(TaskRecord t){return t.status=="complete"||t.status=="cancelled";}
        public static List<TaskRecord> Sorted(State s) { return s.tasks.Values.OrderByDescending(x=>x.updated,StringComparer.Ordinal).ToList(); }
        public static string Label(string status) {
            switch(status){
                case "running":return "Working"; case "queued":return "Queued"; case "review":return "In review";
                case "waiting":return "Waiting for you"; case "blocked":return "Blocked"; case "deferred":return "Deferred";
                case "failed":return "Failed"; case "complete":return "Done"; case "cancelled":return "Cancelled"; default:return "Unknown";
            }
        }
    }
}
