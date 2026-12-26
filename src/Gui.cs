using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Dotster {
    public static class Palette {
        // Volyant R12B approved palette, adapted to the original native Dotster layout.
        public static readonly Color Bg=Color.FromArgb(9,14,29), Surface=Color.FromArgb(20,28,48),
            Border=Color.FromArgb(52,65,84), Ink=Color.FromArgb(245,246,255),
            Grey=Color.FromArgb(185,193,211), Accent=Color.FromArgb(162,244,201),
            Wire=Color.FromArgb(125,230,227), Wait=Color.FromArgb(179,167,255), Review=Color.FromArgb(162,244,201),
            Red=Color.FromArgb(255,132,146), Weak=Color.FromArgb(52,65,84);
        public static Color Edge(string status) {
            switch(status) {
                case "running":return Wire;case "review":return Review;
                case "failed":return Red;case "unknown":return Grey;case "complete":return Review;
                default:return Wait;
            }
        }
        public static Color Blend(Color a,Color b,float t) {
            return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
    }

    public sealed class StageCanvas : Control {
        private class Hit {
            public RectangleF Box;
            public Action Action;
            public Hit(RectangleF r,Action a){Box=r;Action=a;}
        }
        private sealed class CardPos {
            public TaskRecord Task;
            public RectangleF Box;
            public bool Right;
            public CardPos(TaskRecord t,RectangleF box,bool right){Task=t;Box=box;Right=right;}
        }
        private readonly StudioWindow owner;
        private readonly List<Hit> hits=new List<Hit>();
        private State state=new State();
        private string error;
        private float leftScroll,rightScroll,historyScroll,dpi=1,leftMax,rightMax,historyMax;
        private bool mini;
        private readonly Font fs10=new Font("Segoe UI",10,FontStyle.Regular,GraphicsUnit.Pixel),
            fs11=new Font("Segoe UI",11,FontStyle.Regular,GraphicsUnit.Pixel),
            fs11b=new Font("Segoe UI Semibold",11,FontStyle.Bold,GraphicsUnit.Pixel),
            fs13=new Font("Segoe UI Semibold",13,FontStyle.Bold,GraphicsUnit.Pixel),
            fs15=new Font("Segoe UI Semibold",15,FontStyle.Bold,GraphicsUnit.Pixel),
            fs18=new Font("Segoe UI Semibold",18,FontStyle.Bold,GraphicsUnit.Pixel),
            fs22=new Font("Segoe UI Semibold",22,FontStyle.Bold,GraphicsUnit.Pixel);

        public StageCanvas(StudioWindow host) {
            owner=host;
            DoubleBuffered=true; ResizeRedraw=true; TabStop=true;
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
            BackColor=Palette.Bg; ForeColor=Palette.Ink;
            AccessibleName="Dotster panel. Enter toggles mini mode. F5 refreshes.";
        }
        public void SetState(State s,string message){state=s??new State();error=message;Invalidate();}
        public void SetMini(bool value){mini=value;leftScroll=rightScroll=historyScroll=0;Invalidate();}
        protected override void OnPaintBackground(PaintEventArgs e) { }
        private static RectangleF R(float x,float y,float w,float h){return new RectangleF(x,y,Math.Max(0,w),Math.Max(0,h));}
        private static GraphicsPath RoundRect(RectangleF r,float radius) {
            float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));GraphicsPath p=new GraphicsPath();
            if(d<=0){p.AddRectangle(r);return p;}
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        private static void Fill(Graphics g,RectangleF r,Color color,float radius=0) {
            using(SolidBrush b=new SolidBrush(color)) {
                if(radius>0){using(GraphicsPath p=RoundRect(r,radius)){g.FillPath(b,p);}}else g.FillRectangle(b,r);
            }
        }
        private static void Stroke(Graphics g,RectangleF r,Color color,float radius=8) {
            using(Pen p=new Pen(color,1)) using(GraphicsPath path=RoundRect(r,radius)) g.DrawPath(p,path);
        }
        private static void DrawText(Graphics g,string value,Font font,Color color,RectangleF area,bool center=false,bool wrap=false) {
            if(String.IsNullOrEmpty(value)||area.Width<=0||area.Height<=0)return;
            using(Brush brush=new SolidBrush(color)) using(StringFormat f=new StringFormat(StringFormat.GenericDefault)) {
                f.Alignment=center?StringAlignment.Center:StringAlignment.Near;f.LineAlignment=StringAlignment.Near;
                f.Trimming=StringTrimming.EllipsisCharacter;
                f.FormatFlags=StringFormatFlags.LineLimit|(wrap?(StringFormatFlags)0:StringFormatFlags.NoWrap);
                g.DrawString(value,font,brush,area,f);
            }
        }
        private static string Percent(TaskRecord t){return t.progress.HasValue?t.progress.Value+"%":"";}
        private static PointF Lerp(PointF a,PointF b,float t){return new PointF(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);}
        private static GraphicsPath Hex(RectangleF r) {
            PointF[] v=new PointF[6];
            for(int i=0;i<6;i++) {
                double a=(i*60-90)*Math.PI/180;
                v[i]=new PointF(r.X+r.Width*(0.5f+(float)Math.Cos(a)*0.55f),r.Y+r.Height*(0.5f+(float)Math.Sin(a)*0.50f));
            }
            GraphicsPath p=new GraphicsPath();
            for(int i=0;i<6;i++) {
                PointF before=Lerp(v[i],v[(i+5)%6],0.23f),after=Lerp(v[i],v[(i+1)%6],0.23f);
                if(i==0)p.StartFigure();
                else p.AddLine(p.GetLastPoint(),before);
                p.AddBezier(before,Lerp(before,v[i],0.75f),Lerp(after,v[i],0.75f),after);
            }
            p.CloseFigure();return p;
        }
        private void Avatar(Graphics g,RectangleF box) {
            Image custom=owner.AvatarImage;
            if(custom!=null){
                float scale=Math.Min(box.Width/custom.Width,box.Height/custom.Height);
                RectangleF imageBox=R(box.X+(box.Width-custom.Width*scale)/2,box.Y+(box.Height-custom.Height*scale)/2,custom.Width*scale,custom.Height*scale);
                InterpolationMode previous=g.InterpolationMode;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(custom,imageBox);
                g.InterpolationMode=previous;
                hits.Add(new Hit(box,delegate(){owner.ToggleMini();}));
                return;
            }
            using(SolidBrush b=new SolidBrush(Palette.Accent)) using(GraphicsPath p=Hex(box)) g.FillPath(b,p);
            float eyeW=box.Width*0.095f,eyeH=box.Height*0.155f,eyeY=box.Y+box.Height*0.445f;
            Fill(g,R(box.X+box.Width*0.34f,eyeY,eyeW,eyeH),Palette.Bg,eyeW/2);
            Fill(g,R(box.X+box.Width*0.565f,eyeY,eyeW,eyeH),Palette.Bg,eyeW/2);
            hits.Add(new Hit(box,delegate(){owner.ToggleMini();}));
        }
        private void Stars(Graphics g,float w,float h) {
            using(SolidBrush a=new SolidBrush(Color.FromArgb(42,255,255,255))) using(SolidBrush b=new SolidBrush(Color.FromArgb(18,255,255,255))) {
                for(int i=0;i<102;i++){
                    float x=((i*73+19)%997)/997f*w,y=((i*137+71)%991)/991f*h,s=i%11==0?1.5f:0.9f;
                    g.FillEllipse(i%11==0?a:b,x,y,s,s);
                }
            }
        }
        private void Card(Graphics g,CardPos c,RectangleF clip) {
            TaskRecord t=c.Task;RectangleF b=c.Box;
            int quiet=Commands.QuietMinutes(t);Color edge=quiet>0?Palette.Red:Palette.Edge(t.status);
            Fill(g,b,t.status=="review"?Palette.Bg:Palette.Surface,13);
            Stroke(g,b,Palette.Blend(Palette.Surface,edge,quiet>0?0.9f:t.status=="review"?0.85f:0.28f),13);
            string pct=Percent(t);
            DrawText(g,quiet>0?"QUIET FOR "+Commands.Age(quiet):Commands.Label(t.status).ToUpperInvariant(),fs10,edge,R(b.X+12,b.Y+10,b.Width-(pct.Length>0?68:22),15));
            if(pct.Length>0){SizeF p=g.MeasureString(pct,fs18); DrawText(g,pct,fs18,Palette.Ink,R(b.Right-p.Width-12,b.Y+8,p.Width+6,25));}
            DrawText(g,t.title,fs15,Palette.Ink,R(b.X+12,b.Y+31,b.Width-24,37),false,true);
            DrawText(g,t.detail,fs11,Palette.Grey,R(b.X+12,b.Y+70,b.Width-24,29),false,true);
            if(t.progress.HasValue){
                Fill(g,R(b.X+12,b.Bottom-17,b.Width-24,3),Palette.Weak,1.5f);
                if(t.progress.Value>0)Fill(g,R(b.X+12,b.Bottom-17,(b.Width-24)*t.progress.Value/100f,3),edge,1.5f);
            }
            string info=t.tool??"";
            if(t.etaSeconds.HasValue&&t.status=="running"){
                if(info.Length>0)info+="  ·  ";
                info+="≈ "+Math.Max(1,(int)Math.Ceiling(t.etaSeconds.Value/60.0))+" min";
            }
            DrawText(g,info,fs10,Palette.Grey,R(b.X+12,b.Bottom-31,b.Width-24,14));
            RectangleF hit=RectangleF.Intersect(clip,b);if(hit.Width>0&&hit.Height>0)hits.Add(new Hit(hit,delegate(){owner.ShowTask(t.id);}));
        }
        private List<CardPos> LayoutCards(List<TaskRecord> list,RectangleF clip,float scroll,bool right) {
            List<CardPos> result=new List<CardPos>();
            for(int i=0;i<list.Count;i++) {
                RectangleF r=R(clip.X,clip.Y+i*144-scroll,clip.Width,134);
                if(r.Bottom>clip.Y && r.Y<clip.Bottom)result.Add(new CardPos(list[i],r,right));
            }
            return result;
        }
        private void Wire(Graphics g,RectangleF avatar,CardPos item,RectangleF clip) {
            float ey=Math.Max(clip.Y+3,Math.Min(clip.Bottom-3,item.Box.Y+item.Box.Height/2));
            float ax=item.Right?avatar.Right:avatar.Left, ay=avatar.Y+avatar.Height/2;
            float ex=item.Right?item.Box.Left:item.Box.Right,mid=(ax+ex)/2;
            Color color=Commands.QuietMinutes(item.Task)>0?Palette.Red:item.Right?Palette.Wire:Palette.Wait;
            using(Pen pen=new Pen(Palette.Blend(Palette.Bg,color,item.Right ? .80f : .55f),item.Right?1.8f:1.2f)){
                pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;
                if(!item.Right)pen.DashStyle=DashStyle.Dash;
                g.DrawBezier(pen,new PointF(ax,ay),new PointF(mid,ay),new PointF(mid,ey),new PointF(ex,ey));
            }
            using(Brush b=new SolidBrush(color))g.FillEllipse(b,ex-2.5f,ey-2.5f,5,5);
        }
        private void PaintMini(Graphics g,float w,float h,List<TaskRecord> current) {
            RectangleF a=R((w-105)/2,27,105,105);Avatar(g,a);
            int quiet=current.Count(t=>Commands.QuietMinutes(t)>0);
            string label=quiet>0?(quiet+" task"+(quiet==1?"":"s")+" went quiet"):current.Count==0?"No active tasks":current.Count==1?(current[0].status=="running"?"Working":Commands.Label(current[0].status)):"Active tasks: "+current.Count;
            DrawText(g,"DOTSTER / VOLYANT",fs10,Palette.Grey,R(10,6,w-20,16),true);
            DrawText(g,label,fs13,quiet>0?Palette.Red:Palette.Ink,R(10,144,w-20,20),true);
            for(int i=0;i<Math.Min(2,current.Count);i++) {
                TaskRecord t=current[i];string s=t.title+(t.progress.HasValue?"  ·  "+Percent(t):"");
                DrawText(g,s,fs11,Palette.Grey,R(10,168+i*18,w-20,18),true);
            }
            if(error!=null)DrawText(g,"Data unavailable · F5",fs10,Palette.Wire,R(10,h-20,w-20,16),true);
        }
        private void Pill(Graphics g,RectangleF box,string label,bool primary,Action action) {
            if(primary)Fill(g,box,Palette.Accent,9);else{Fill(g,box,Palette.Surface,9);Stroke(g,box,Palette.Border,9);}
            DrawText(g,label,fs13,primary?Palette.Bg:Palette.Ink,R(box.X,box.Y+(box.Height-18)/2,box.Width,19),true);
            hits.Add(new Hit(box,action));
        }
        // First run: nothing has been reported yet, so say what to do instead of showing an empty panel.
        private void PaintWelcome(Graphics g,float w,float h) {
            bool tall=h>=470;float size=tall?112:64,block=size+(tall?250:214);
            float y=Math.Max(8,(h-block-36)/2);
            Avatar(g,R((w-size)/2,y,size,size));y+=size+(tall?18:8);
            DrawText(g,"Your AI agent's task board",fs22,Palette.Ink,R(10,y,w-20,30),true);y+=32;
            DrawText(g,"See its reported tasks, progress and when it stops updating.",fs13,Palette.Grey,R(10,y,w-20,20),true);y+=23;
            DrawText(g,"Self-reported status, not activity tracking. Red after 10 minutes without an update.",fs11,Palette.Grey,R(10,y,w-20,18),true);y+=tall?30:24;
            string[] steps={"Connect this computer to your AI agent and allow its commands",
                "Copy setup instructions and send them to your agent",
                "Give it work. Reported task cards appear here."};
            float sw=Math.Min(500,w-40),sx=(w-sw)/2;
            for(int i=0;i<steps.Length;i++){
                Fill(g,R(sx,y,22,22),Palette.Surface,11);
                DrawText(g,(i+1).ToString(),fs11b,Palette.Accent,R(sx,y+4,22,16),true);
                DrawText(g,steps[i],fs13,Palette.Ink,R(sx+32,y+2,sw-32,20));y+=30;
            }
            y+=tall?18:8;
            Pill(g,R(w/2-206,y,200,38),owner.Copied?"Copied \u2713":"Copy instructions",true,delegate(){owner.CopyInstructions();});
            Pill(g,R(w/2+6,y,200,38),"Show me a demo",false,delegate(){owner.ToggleDemo();});
            DrawText(g,"Original Dotster by Pavel Kavrus  /  English edition by Volyant",fs10,Palette.Grey,R(10,y+51,w-20,18),true);
        }
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;dpi=Math.Max(1,g.DpiX/96f);g.ScaleTransform(dpi,dpi);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            float w=ClientSize.Width/dpi,h=ClientSize.Height/dpi;g.Clear(Palette.Bg);hits.Clear();Stars(g,w,h);
            List<TaskRecord> sorted=Commands.Sorted(state);
            List<TaskRecord> active=sorted.Where(t=>!Commands.Done(t)&&t.status!="deferred").ToList();
            List<TaskRecord> done=sorted.Where(Commands.Done).Take(5).ToList();
            if(mini){PaintMini(g,w,h,active);return;}
            if(error==null&&state.tasks.Count==0){PaintWelcome(g,w,h);return;}
            float bodyTop=54;
            DrawText(g,owner.Demo?"DEMO / SAMPLE TASKS":"AGENT TASK BOARD",fs15,Palette.Ink,R(16,8,w-32,20));
            DrawText(g,owner.Demo?"Illustrative data only - nothing is saved.":"Self-reported updates  /  Red after 10 min without an update",fs11,Palette.Grey,R(16,29,w-32,19));
            if(error!=null){
                DrawText(g,"Data: "+error,fs11,Palette.Red,R(16,48,w-32,19));bodyTop=76;
            }
            float bodyBottom=Math.Max(bodyTop+80,h-89);
            float size=Math.Max(84,Math.Min(152,Math.Min(w*0.19f,(bodyBottom-bodyTop)*0.40f)));
            float centerY=(bodyTop+bodyBottom)/2-12, ax=(w-size)/2;
            RectangleF avatar=R(ax,centerY-size/2,size,size);
            float cw=Math.Max(130,ax-45-18);
            RectangleF l=R(16,bodyTop+22,cw,Math.Max(30,bodyBottom-bodyTop-22)), r=R(w-cw-16,bodyTop+22,cw,Math.Max(30,bodyBottom-bodyTop-22));
            List<TaskRecord> waiting=active.Where(t=>t.status!="running").ToList(),running=active.Where(t=>t.status=="running").ToList();
            leftMax=Math.Max(0,waiting.Count*144-10-l.Height);rightMax=Math.Max(0,running.Count*144-10-r.Height);
            leftScroll=Math.Max(0,Math.Min(leftMax,leftScroll));rightScroll=Math.Max(0,Math.Min(rightMax,rightScroll));
            List<CardPos> left=LayoutCards(waiting,l,leftScroll,false),right=LayoutCards(running,r,rightScroll,true);
            DrawText(g,"WAITING / REVIEW  ·  "+waiting.Count,fs11b,Palette.Grey,R(l.X,bodyTop,l.Width,19));
            DrawText(g,"WORKING  ·  "+running.Count,fs11b,Palette.Grey,R(r.X,bodyTop,r.Width,19));
            if(waiting.Count==0){Fill(g,R(l.X,l.Y,l.Width,64),Palette.Surface,10);DrawText(g,"Nothing waiting",fs11,Palette.Grey,R(l.X+12,l.Y+23,l.Width-24,20),true);}
            if(running.Count==0){Fill(g,R(r.X,r.Y,r.Width,64),Palette.Surface,10);DrawText(g,"No running tasks",fs11,Palette.Grey,R(r.X+12,r.Y+23,r.Width-24,20),true);}
            foreach(CardPos c in left) Wire(g,avatar,c,l);
            foreach(CardPos c in right) Wire(g,avatar,c,r);
            GraphicsState mark=g.Save();g.SetClip(l);foreach(CardPos c in left)Card(g,c,l);g.Restore(mark);
            mark=g.Save();g.SetClip(r);foreach(CardPos c in right)Card(g,c,r);g.Restore(mark);
            Avatar(g,avatar);
            int silent=active.Count(t=>Commands.QuietMinutes(t)>0);
            string caption=silent>0?(silent==1?"1 task went quiet":silent+" tasks went quiet"):active.Count==0?"Idle":active.Count>1?"Tasks: "+active.Count:(active[0].status=="running"?"Working":Commands.Label(active[0].status));
            DrawText(g,caption,fs13,silent>0?Palette.Red:Palette.Ink,R(ax-30,avatar.Bottom+14,size+60,22),true);
            if(owner.Demo)Pill(g,R(ax-20,avatar.Bottom+40,size+40,30),"Exit demo",false,delegate(){owner.ToggleDemo();});
            else DrawText(g,"Reported by your agent",fs10,Palette.Grey,R(ax-45,avatar.Bottom+37,size+90,22),true);
            if(leftMax>0)DrawText(g,"↕",fs13,Palette.Grey,R(l.Right-14,bodyTop,15,20));
            if(rightMax>0)DrawText(g,"↕",fs13,Palette.Grey,R(r.Right-14,bodyTop,15,20));
            Fill(g,R(0,h-82,w,82),Palette.Bg);Fill(g,R(16,h-83,w-32,1),Palette.Border);
            DrawText(g,"DONE",fs11b,Palette.Grey,R(16,h-71,105,20));
            DrawText(g,"History",fs11,Palette.Grey,R(w-73,h-71,61,20));
            hits.Add(new Hit(R(w-87,h-78,76,27),delegate(){owner.ShowHistory();}));
            RectangleF hist=R(16,h-43,w-32,34);
            historyMax=Math.Max(0,done.Count*202-hist.Width);historyScroll=Math.Max(0,Math.Min(historyMax,historyScroll));
            if(done.Count==0)DrawText(g,"No finished tasks yet",fs11,Palette.Grey,R(16,h-39,w-32,26));
            else{
                mark=g.Save();g.SetClip(hist);
                for(int i=0;i<done.Count;i++){
                    TaskRecord t=done[i];RectangleF box=R(hist.X+i*202-historyScroll,h-43,194,30);
                    Fill(g,box,Palette.Surface,8);DrawText(g,t.status=="complete"?"✓":"×",fs13,Palette.Edge(t.status),R(box.X+9,box.Y+7,17,18));
                    DrawText(g,t.title,fs11,Palette.Ink,R(box.X+27,box.Y+8,t.status=="complete"?117:158,16));
                    if(t.status=="complete")DrawText(g,"100%",fs10,Palette.Grey,R(box.Right-40,box.Y+8,37,16));
                    RectangleF hit=RectangleF.Intersect(hist,box); if(hit.Width>0)hits.Add(new Hit(hit,delegate(){owner.ShowTask(t.id);}));
                }
                g.Restore(mark);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            Focus();if(e.Button!=MouseButtons.Left)return;
            PointF p=new PointF(e.X/dpi,e.Y/dpi);
            for(int i=hits.Count-1;i>=0;i--)if(hits[i].Box.Contains(p)){Action a=hits[i].Action;a();return;}
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            PointF p=new PointF(e.X/dpi,e.Y/dpi);Cursor=hits.Any(z=>z.Box.Contains(p))?Cursors.Hand:Cursors.Default;
        }
        protected override void OnMouseWheel(MouseEventArgs e) {
            float x=e.X/dpi,y=e.Y/dpi,w=ClientSize.Width/dpi,h=ClientSize.Height/dpi;float delta=e.Delta/120f;
            if(y>=h-82)historyScroll=Math.Max(0,Math.Min(historyMax,historyScroll-delta*130));
            else if(x<w/2)leftScroll=Math.Max(0,Math.Min(leftMax,leftScroll-delta*100));
            else rightScroll=Math.Max(0,Math.Min(rightMax,rightScroll-delta*100));
            Invalidate();
        }
        protected override bool IsInputKey(Keys keyData) { return keyData==Keys.Enter || keyData==Keys.Space || base.IsInputKey(keyData); }
        protected override void OnKeyDown(KeyEventArgs e) {
            if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){owner.ToggleMini();e.Handled=true;}
            else if(e.KeyCode==Keys.F5){owner.Reload();e.Handled=true;}
            base.OnKeyDown(e);
        }
        protected override void Dispose(bool disposing) {
            if(disposing){fs10.Dispose();fs11.Dispose();fs11b.Dispose();fs13.Dispose();fs15.Dispose();fs18.Dispose();fs22.Dispose();}
            base.Dispose(disposing);
        }
    }

    public sealed class StudioWindow : Form {
        private Store store; private State current=new State();
        private FileSystemWatcher watcher;
        private readonly System.Windows.Forms.Timer debounce,avatarDebounce;
        private FileSystemWatcher avatarWatcher;
        private readonly StageCanvas stage;
        private readonly Panel bar;
        private bool mini;
        private Size previous;
        private Bitmap avatarImage, brandImage;
        private Button copySetupButton;
        private Label productLabel;
        
        public Image AvatarImage { get { return avatarImage; } }
        private string AvatarPath { get { return Path.Combine(Store.DefaultDirectory,"avatar.png"); } }
        public StudioWindow(){
            Text="Dotster | Volyant edition - agent task board";StartPosition=FormStartPosition.CenterScreen;
            Size=new Size(1020,680);MinimumSize=new Size(760,540);
            AutoScaleMode=AutoScaleMode.Dpi;BackColor=Palette.Bg;ForeColor=Palette.Ink;KeyPreview=true;
            try{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            stage=new StageCanvas(this);stage.Dock=DockStyle.Fill;
            bar=new Panel{Dock=DockStyle.Top,Height=46,BackColor=Palette.Surface};
            FlowLayoutPanel actions=new FlowLayoutPanel{Dock=DockStyle.Right,Width=520,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(8,7,5,5)};
            actions.Controls.Add(Button("Avatar",62,delegate(){ShowAvatarOptions();}));
            actions.Controls.Add(Button("Demo",57,delegate(){ToggleDemo();}));
            copySetupButton=Button("Copy setup",83,delegate(){CopyInstructions();});actions.Controls.Add(copySetupButton);
            actions.Controls.Add(Button("↻",42,delegate(){Reload();}));
            actions.Controls.Add(Button("History",65,delegate(){ShowHistory();}));
            actions.Controls.Add(Button("Deferred",73,delegate(){ShowDeferred();}));
            actions.Controls.Add(Button("Projects",68,delegate(){ShowProjects();}));
            bar.Controls.Add(actions);
            try {
                using(Stream asset=typeof(StudioWindow).Assembly.GetManifestResourceStream("Dotster.VolyantSignature")) {
                    if(asset!=null)using(Image logo=Image.FromStream(asset))brandImage=new Bitmap(logo);
                }
            } catch {}
            PictureBox brand=new PictureBox{Location=new Point(12,9),Size=new Size(122,28),SizeMode=PictureBoxSizeMode.Zoom,Image=brandImage,AccessibleName="Volyant"};
            bar.Controls.Add(brand);
            productLabel=new Label{Text=brandImage==null?"VOLYANT / DOTSTER":"DOTSTER",AutoSize=true,Location=new Point(brandImage==null?12:146,14),ForeColor=Palette.Ink,Font=new Font("Segoe UI Semibold",11,FontStyle.Bold,GraphicsUnit.Point)};
            bar.Controls.Add(productLabel);Controls.Add(stage);Controls.Add(bar);
            bar.Resize+=delegate{productLabel.Visible=brandImage==null||bar.Width>=820;};
            debounce=new System.Windows.Forms.Timer{Interval=140};debounce.Tick+=delegate{debounce.Stop();Reload();};
            System.Windows.Forms.Timer age=new System.Windows.Forms.Timer{Interval=30000};
            age.Tick+=delegate{stage.Invalidate();};age.Start();FormClosed+=delegate{age.Dispose();};
            avatarDebounce=new System.Windows.Forms.Timer{Interval=150};avatarDebounce.Tick+=delegate{avatarDebounce.Stop();LoadAvatar();};
            LoadAvatar();
            Shown+=delegate{Reload();StartAvatarWatcher();stage.Focus();};
            FormClosed+=delegate{debounce.Stop();debounce.Dispose();avatarDebounce.Stop();avatarDebounce.Dispose();if(watcher!=null)watcher.Dispose();if(avatarWatcher!=null)avatarWatcher.Dispose();if(avatarImage!=null)avatarImage.Dispose();if(brandImage!=null)brandImage.Dispose();};
            KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.F5){Reload();LoadAvatar();StartAvatarWatcher();e.Handled=true;}
                else if(e.Control&&e.KeyCode==Keys.V){PasteAvatar();e.Handled=true;e.SuppressKeyPress=true;}
                else if(e.KeyCode==Keys.Escape&&Demo){ToggleDemo();e.Handled=true;}
            };
        }
        private Button Button(string label,int width,Action action){
            Button b=new Button{Text=label,Width=width,Height=31,Margin=new Padding(3,0,0,0),BackColor=Palette.Surface,ForeColor=Palette.Ink,FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",9,FontStyle.Regular,GraphicsUnit.Point)};
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Palette.Border;b.Click+=delegate{action();};return b;
        }
        private void StartAvatarWatcher() {
            if(avatarWatcher!=null)return;
            try {
                avatarWatcher=new FileSystemWatcher(Store.DefaultDirectory,"avatar.png");
                avatarWatcher.NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size|NotifyFilters.CreationTime;
                avatarWatcher.SynchronizingObject=this;
                avatarWatcher.Changed+=delegate{ScheduleAvatarReload();};
                avatarWatcher.Created+=delegate{ScheduleAvatarReload();};
                avatarWatcher.Deleted+=delegate{ScheduleAvatarReload();};
                avatarWatcher.Renamed+=delegate(object sender,RenamedEventArgs e){ScheduleAvatarReload();};
                avatarWatcher.Error+=delegate{if(avatarWatcher!=null){avatarWatcher.Dispose();avatarWatcher=null;}};
                avatarWatcher.EnableRaisingEvents=true;
            }catch{if(avatarWatcher!=null){avatarWatcher.Dispose();avatarWatcher=null;}}
        }
        private void ScheduleAvatarReload(){avatarDebounce.Stop();avatarDebounce.Start();}
        private void SetAvatarImage(Bitmap value) {
            Bitmap old=avatarImage; avatarImage=value; if(old!=null)old.Dispose(); stage.Invalidate();
        }
        private void LoadAvatar() {
            try{
                if(File.Exists(AvatarPath)) SetAvatarImage(AvatarStore.ReadImage(AvatarPath));else SetAvatarImage(null);
            } catch { /* Invalid manual avatar file: keep the original face; never reset data. */ }
        }
        private void SaveAvatar(Image source) {
            AvatarStore.SaveImage(source,Store.DefaultDirectory);LoadAvatar();
        }
        private void PasteAvatar() {
            try {
                if(!Clipboard.ContainsImage()){MessageBox.Show(this,"Copy an image first, then press Ctrl+V.","Avatar");return;}
                using(Image image=Clipboard.GetImage()){if(image==null)throw new IOException("No image on the clipboard.");SaveAvatar(image);}
            } catch(Exception e){MessageBox.Show(this,e.Message,"Avatar");}
        }
        private void ChooseAvatar() {
            using(OpenFileDialog dialog=new OpenFileDialog{Title="Choose agent avatar",Filter="Image files|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*",CheckFileExists=true,Multiselect=false}){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try{using(Bitmap chosen=AvatarStore.ReadImage(dialog.FileName)) SaveAvatar(chosen);}
                catch(Exception e){MessageBox.Show(this,e.Message,"Avatar");}
            }
        }
        private void ResetAvatar() {
            try {
                AvatarStore.Reset(Store.DefaultDirectory);SetAvatarImage(null);
            } catch(Exception e){MessageBox.Show(this,e.Message,"Avatar");}
        }
        private void ShowAvatarOptions() {
            ContextMenuStrip menu=new ContextMenuStrip();
            menu.Items.Add("Paste image (Ctrl+V)",null,delegate(object sender,EventArgs e){PasteAvatar();});
            menu.Items.Add("Choose image...",null,delegate(object sender,EventArgs e){ChooseAvatar();});
            menu.Items.Add("Restore original face",null,delegate(object sender,EventArgs e){ResetAvatar();});
            menu.Closed+=delegate{menu.Dispose();}; menu.Show(bar,new Point(Math.Max(0,bar.Width-155),bar.Height));
        }
        private bool demo,copied,demoFromEmpty;
        public bool Demo { get { return demo; } }
        public bool Copied { get { return copied; } }
        private static string Instructions() {
            using(Stream data=typeof(StudioWindow).Assembly.GetManifestResourceStream("Dotster.AgentInstructions")) {
                if(data==null)throw new IOException("Agent instructions were not included in this build.");
                using(StreamReader reader=new StreamReader(data,Encoding.UTF8))
                    return reader.ReadToEnd().Replace("$env:LOCALAPPDATA\\Programs\\Dotster\\DotsterCLI.exe",Path.Combine(Application.StartupPath,"DotsterCLI.exe"));
            }
        }

        public void CopyInstructions() {
            try{Clipboard.SetText(Instructions());copied=true;if(copySetupButton!=null)copySetupButton.Text="Copied";stage.Invalidate();}
            catch(Exception e){MessageBox.Show(this,e.Message,"Clipboard");}
        }
        // The demo lives only in memory and never touches the real data file.
        private static State DemoState() {
            State s=new State();
            Action<string,string,string,int?,string,int> add=delegate(string id,string title,string status,int? progress,string detail,int minutesAgo){
                string when=DateTime.UtcNow.AddMinutes(-minutesAgo).ToString("o");
                s.tasks[id]=new TaskRecord{id=id,title=title,status=status,progress=progress,detail=detail,tool="Demo",created=when,updated=when};
            };
            add("a","Landing page redesign","running",62,"Rebuilding the pricing section",1);
            add("b","Competitor research","running",35,"Comparing 14 products",23);
            add("c","Sort support inbox","waiting",null,"Which refunds should I approve?",5);
            add("d","Fix flaky tests","review",90,"Ready for you to check",8);
            add("e","Logo variations","complete",100,"",40);
            add("f","Meeting notes","complete",100,"",60);
            return s;
        }
        public void ToggleDemo() {
            demo=!demo;
            if(demo){demoFromEmpty=current.tasks.Count==0;current=DemoState();stage.SetState(current,null);}else Reload();
            stage.Focus();
        }
        public void Reload() {
            try{
                if(store==null)store=new Store(Store.DefaultDirectory);
                State fresh=store.Read(150);
                if(demo&&demoFromEmpty&&fresh.tasks.Count>0)demo=false; // actual first card replaces the initial demo
                if(!demo){current=fresh;stage.SetState(current,null);}
                if(watcher==null)try{
                    watcher=new FileSystemWatcher(store.DirectoryPath,"state.json");
                    watcher.NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size|NotifyFilters.CreationTime;
                    watcher.SynchronizingObject=this;
                    watcher.Changed+=Changed;watcher.Created+=Changed;watcher.Deleted+=Changed;watcher.Renamed+=delegate(object s,RenamedEventArgs e){ScheduleReload();};
                    watcher.Error+=delegate{if(watcher!=null){watcher.Dispose();watcher=null;}stage.SetState(current,"Auto-refresh unavailable; press F5.");};
                    watcher.EnableRaisingEvents=true;
                }catch(Exception e){if(watcher!=null){watcher.Dispose();watcher=null;}stage.SetState(current,e.Message+" · F5");}
            }catch(Exception e){stage.SetState(current,e.Message);}
        }
        private void Changed(object sender,FileSystemEventArgs e){ScheduleReload();}
        private void ScheduleReload(){debounce.Stop();debounce.Start();}
        public void ToggleMini(){
            if(!mini){previous=Size;mini=true;MinimumSize=new Size(220,230);bar.Visible=false;stage.SetMini(true);Size=new Size(246,258);TopMost=true;}
            else{mini=false;TopMost=false;bar.Visible=true;stage.SetMini(false);MinimumSize=new Size(760,540);Size=previous;}
            stage.Focus();
        }
        private static string TaskDetail(TaskRecord t){
            StringBuilder sb=new StringBuilder();
            sb.AppendLine(t.title);sb.AppendLine(Commands.Label(t.status)+(t.progress.HasValue?" · "+t.progress.Value+"%":" · progress unknown"));
            if(!String.IsNullOrEmpty(t.detail))sb.AppendLine(t.detail);
            if(!String.IsNullOrEmpty(t.tool))sb.AppendLine("Tool reported by the agent: "+t.tool);
            if(t.etaSeconds.HasValue && t.status=="running")sb.AppendLine("ETA: "+Math.Max(1,(int)Math.Ceiling(t.etaSeconds.Value/60.0))+" min");
            if(!String.IsNullOrEmpty(t.project))sb.AppendLine("Project: "+t.project);
            if(!String.IsNullOrEmpty(t.resume)){sb.AppendLine("Resume prompt:");sb.AppendLine(t.resume);}
            DateTime d;if(DateTime.TryParse(t.updated,null,System.Globalization.DateTimeStyles.RoundtripKind,out d))sb.AppendLine("Updated: "+d.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
            return sb.ToString();
        }
        public void ShowTask(string id){TaskRecord t;if(current.tasks.TryGetValue(id,out t))ShowText("Task",TaskDetail(t),t.resume);}
        public void ShowHistory(){ShowList("History",Commands.Sorted(current).Where(Commands.Done),"History is empty.");}
        public void ShowDeferred(){ShowList("Deferred tasks",Commands.Sorted(current).Where(t=>t.status=="deferred"),"No deferred tasks.");}
        private void ShowList(string title,IEnumerable<TaskRecord> list,string empty){
            List<TaskRecord> rows=list.ToList();StringBuilder s=new StringBuilder();
            foreach(TaskRecord t in rows){s.Append(TaskDetail(t));s.AppendLine("──────────────────────────────────");s.AppendLine();}
            ShowText(title,rows.Count==0?empty:s.ToString(),null);
        }
        public void ShowProjects(){
            StringBuilder s=new StringBuilder();
            foreach(ProjectRecord p in current.projects.Values.OrderByDescending(x=>x.updated,StringComparer.Ordinal)){
                s.AppendLine(p.title);if(!String.IsNullOrEmpty(p.detail))s.AppendLine(p.detail);
                foreach(TaskRecord t in Commands.Sorted(current).Where(x=>x.project==p.id))s.AppendLine("• "+Commands.Label(t.status)+" · "+t.title+(t.progress.HasValue?" · "+t.progress.Value+"%":""));
                s.AppendLine("──────────────────────────────────");s.AppendLine();
            }
            ShowText("Projects",s.Length==0?"No projects yet.":s.ToString(),null);
        }
        private void ShowText(string heading,string value,string resume){
            using(Form dialog=new Form{Text=heading,StartPosition=FormStartPosition.CenterParent,Size=new Size(560,435),MinimumSize=new Size(440,320),BackColor=Palette.Bg,ForeColor=Palette.Ink,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false}){
                RichTextBox box=new RichTextBox{Dock=DockStyle.Fill,ReadOnly=true,Text=value,BackColor=Palette.Bg,ForeColor=Palette.Ink,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",10,FontStyle.Regular,GraphicsUnit.Point),DetectUrls=false,HideSelection=false};
                Panel pad=new Panel{Dock=DockStyle.Fill,Padding=new Padding(16),BackColor=Palette.Bg};pad.Controls.Add(box);
                FlowLayoutPanel buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=47,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(10,7,8,7),BackColor=Palette.Surface};
                buttons.Controls.Add(Button("Close",90,delegate(){dialog.Close();}));
                if(!String.IsNullOrEmpty(resume))buttons.Controls.Add(Button("Copy resume prompt",200,delegate(){try{Clipboard.SetText(resume);}catch(Exception e){MessageBox.Show(dialog,e.Message,"Clipboard");}}));
                dialog.Controls.Add(pad);dialog.Controls.Add(buttons);dialog.ShowDialog(this);
            }
        }
    }
    public static class GuiProgram {
        [DllImport("user32.dll")]private static extern bool SetProcessDPIAware();
        [STAThread] public static void Main(){
            try{SetProcessDPIAware();}catch{}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            bool created;
            using(Mutex instance=new Mutex(true,@"Local\Dotster.Gui",out created)){
                if(!created){MessageBox.Show("Dotster is already open.","Dotster",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
                try{Application.Run(new StudioWindow());}
                finally{instance.ReleaseMutex();}
            }
        }
    }
}
