// SPDX-License-Identifier: MIT
using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Astra Wi-Fi Motion contributors | MIT License")]
[assembly: System.Reflection.AssemblyTitle("Astra Wi-Fi Studio")]
[assembly: System.Reflection.AssemblyProduct("Astra Wi-Fi Studio")]
[assembly: System.Reflection.AssemblyVersion("1.2.2.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.2.0")]

class Radio {
    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int ver, IntPtr reserved,out int negotiated,out IntPtr handle);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr handle,IntPtr reserved,out IntPtr list);
    [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr handle,ref Guid guid,int op,IntPtr reserved,out int size,out IntPtr data, IntPtr type);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr data);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr handle,IntPtr reserved);
    static readonly IntPtr Z=IntPtr.Zero;
    static void Check(int rc) { if(rc!=0) throw new System.ComponentModel.Win32Exception(rc); }
    public static int Read(out string source){
        source="RSSI";
        IntPtr h,list,data;
        int ver,size;
        Check(WlanOpenHandle(2,Z,out ver,out h));
        try {
            Check(WlanEnumInterfaces(h,Z,out list));
            try {
                // WLAN_INTERFACE_INFO contains GUID, WCHAR[256] and WLAN_INTERFACE_STATE.
                int count=Marshal.ReadInt32(list);
                if(count==0) throw new Exception("کارت وای‌فای پیدا نشد");
                for(int i=0;i<count;i++){
                    IntPtr p=IntPtr.Add(list,8+i*532);
                    if(Marshal.ReadInt32(p,528)!=1) continue;
                    Guid id=(Guid)Marshal.PtrToStructure(p,typeof(Guid));
                    // Windows 11 WLAN_REALTIME_CONNECTION_QUALITY: 24-byte header,
                    // then the first link's RSSI at offset 12 in LINK_INFO.
                    const int realtimeQuality=19;
                    if(WlanQueryInterface(h,ref id,realtimeQuality,Z,out size,out data,Z)==0){
                        try {
                            if(size>=40 && Marshal.ReadInt32(data,20)>0){
                                int signal=Marshal.ReadInt32(data,36);
                                if(signal<0 && signal>=-110){
                                    source="Real-time RSSI";
                                    return signal;
                                }
                            }
                        } finally { WlanFreeMemory(data); }
                    }
                    const int wlan_intf_opcode_rssi=0x10000102;
                    Check(WlanQueryInterface(h,ref id,wlan_intf_opcode_rssi,Z,out size,out data,Z));
                    try {
                        if(size<4) throw new Exception("داده ناقص است");
                        int value=Marshal.ReadInt32(data);
                        if(value>=0 || value< -110) throw new Exception("قدرت سیگنال معتبر نیست");
                        return value;
                    } finally {WlanFreeMemory(data);}
                }
                return 0;
            } finally {WlanFreeMemory(list);}
        } finally {WlanCloseHandle(h,Z);}
    }
}

class Detector {
    public const int Hz=10,BaseCount=8*Hz;
    public readonly List<int> values=new List<int>();
    public readonly List<int> markers=new List<int>();
    int noisySteps;
    public int eventSize;
    public int level=2, events, remaining=BaseCount, still, total, delta;
    public string lastEvent="—";
    int last=-999, candidate, quiet;
    public int Limit { get{return Math.Max(1,3-level)+(noisySteps*8>=BaseCount?1:0);} }
    public bool active {get{return total-last<20;}}
    public void Add(int x){
        delta=values.Count==0?0:x-values.Last();
        total++;
        int prior=still;
        still=delta==0?still+1:0;
        values.Add(x);
        if(values.Count>60*Hz)values.RemoveAt(0);
        markers.RemoveAll(m=>total-m>=60*Hz);
        if(remaining>0){
            if(delta!=0)noisySteps++;
            remaining--;return;
        }
        // A single small change must persist for a second reading. Larger steps
        // register on arrival. Baseline chatter raises the threshold.
        int step=Math.Abs(delta);
        bool trigger=step>=Math.Max(2,Limit);
        if(step==0 && candidate!=0 && still==1 && quiet>=4)trigger=true;
        if(step!=0){candidate=step==1 && Limit==1?delta:0;quiet=prior;}
        if(!trigger || total-last<6)return;
        eventSize=Math.Max(1,step);markers.Add(total); events++; last=total;
        lastEvent=DateTime.Now.ToString("HH:mm:ss");
    }
}
partial class Astra:Form {
    static System.Drawing.Text.PrivateFontCollection fonts=new System.Drawing.Text.PrivateFontCollection();
    static System.Reflection.Assembly assembly=typeof(Astra).Assembly;
    static void Assets(){
        foreach(string name in new[]{"Regular","Bold"}){
            using(var stream=assembly.GetManifestResourceStream("Vazirmatn-"+name+".ttf"))
            using(var reader=new System.IO.BinaryReader(stream)){
                var bytes=reader.ReadBytes((int)stream.Length);
                var address=Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes,0,address,bytes.Length);
                fonts.AddMemoryFont(address,bytes.Length);
            }
        }
    }
    Aurora surface;
    bool measuring,softwareOnly;
    int step;
    long stage;
    string report;
    void LayoutField(){
        if(surface==null)return;
        float scale=ScaleUI;
        int top=full&&!measuring&&(guard.Enabled||demo||d.values.Count==0||d.remaining>0)?64:0;
        surface.Bounds=full?new Rectangle(0,top,ClientSize.Width,Math.Max(1,ClientSize.Height-top)):new Rectangle((int)(ClientSize.Width*.5-500*scale),(int)(ClientSize.Height*.5-272*scale),Math.Max(1,(int)(1000*scale)),Math.Max(1,(int)(288*scale)));
    }
    void Animate(){
        if(!measuring)Poll();
        if(surface==null)return;
        surface.paused=WindowState==FormWindowState.Minimized;
        if(surface.failed){
            if(measuring){System.IO.File.WriteAllText("gpu-test.txt",surface.message);Close();return;}
            Controls.Remove(surface);surface.Dispose();surface=null;
            timer.Interval=16;Invalidate();return;
        }
        if(measuring){Measure();if(IsDisposed)return;}
        if(full && !measuring){
            LayoutField();
            if(surface.Top>0)Invalidate(new Rectangle(0,0,ClientSize.Width,64));
        }
        if(!full&&!surface.paused && clock.ElapsedMilliseconds>=nextReadout){
            // The GL surface presents independently. Refresh the instrument
            // panel at the sample rate, and immediately on input.
            nextReadout=clock.ElapsedMilliseconds+85;Invalidate();
        }
    }
    void Measure(){
        if(!surface.running||clock.ElapsedMilliseconds<stage)return;
        if(step==0){
            report=surface.renderer+Environment.NewLine;
            surface.capture="gpu-blue.png";
            stage=clock.ElapsedMilliseconds+600;
        }else if(step==1){
            TestPulse(1.1f);stage=clock.ElapsedMilliseconds+520;
        }else if(step==2){
            surface.capture="gpu-fire.png";stage=clock.ElapsedMilliseconds+280;
        }else if(step==3){
            TestPulse(.95f);stage=clock.ElapsedMilliseconds+700;
        }else if(step==4){
            TestPulse(1.35f);stage=clock.ElapsedMilliseconds+750;
        }else if(step==5){
            report+="Window: "+surface.fps+" fps p95 "+surface.p95+" ms"+Environment.NewLine;
            Toggle();stage=clock.ElapsedMilliseconds+600;
        }else if(step==6 || step==7 || step==8){
            TestPulse(step==7?.95f:1.35f);stage=clock.ElapsedMilliseconds+710;
        }else{
            report+="Full: "+surface.fps+" fps p95 "+surface.p95+" ms"+Environment.NewLine;
            System.IO.File.WriteAllText("gpu-test.txt",report);Toggle();Close();return;
        }
        step++;
    }
    void TestPulse(float weight){
        surface.force=weight;surface.ripple=surface.impact=(float)clock.Elapsed.TotalSeconds;
    }
    readonly Waves waves=new Waves();
    double rippleStart=-20,eventStart=-20,strength;
    static string Fa(object input){
        return new string(input.ToString().Select(c=>c>='0'&&c<='9'?(char)('۰'+c-'0'):c=='-'?'−':c).ToArray());
    }
    void AcceptSignal(int x){
        int before=d.events;
        d.Add(x);
        if(!demo && !measuring){
            lastReading=Now;
            GuardTick();
            if(d.events>before && (d.delta!=0 || Now-guard.Deadline>.20))
                guard.Motion(Now,x,d.eventSize,settings);
        }
        if(d.delta!=0){
            rippleStart=clock.Elapsed.TotalSeconds;
            if(surface!=null)surface.ripple=(float)rippleStart;
        }
        if(d.events>before){
            eventStart=clock.Elapsed.TotalSeconds;
            strength=Math.Min(1.35,.62+Math.Abs(d.delta)*.14);
            waves.Launch(eventStart,strength);
            if(surface!=null){surface.force=(float)strength;surface.impact=(float)eventStart;}
        }
    }
    int hover=-1;
    float ScaleUI {get{return Math.Min(ClientSize.Width/1000f,ClientSize.Height/700f);}}

    Detector d=new Detector();
    bool demo,busy,full;
    Rectangle oldBounds; FormWindowState oldState;
    int tick,epoch;
    string error="در حال بررسی اتصال";
    Stopwatch clock=Stopwatch.StartNew();
    long due,nextReadout;
    Timer timer=new Timer{Interval=33};

    static int Sample(int n){
        int k=n%60;
        return -52+(n>=Detector.BaseCount && k>=21 && k<36?-5:0);
    }
    void Reset(){
        epoch++; tick=0; due=0; rippleStart=eventStart=-10;strength=0;
        d=new Detector{level=d.level};waves.Reset();
        if(surface!=null)surface.impact=surface.ripple=-20;
        error="در حال بررسی اتصال";
        // Demo data has a known baseline. Do not make the user wait through
        // the live radio's calibration when previewing the animation.
        if(demo){
            for(int i=0;i<Detector.BaseCount;i++)d.Add(-52);
            tick=((Detector.BaseCount+59)/60)*60;
        }
    }
    async void Poll(){
        if(busy || clock.ElapsedMilliseconds<due)return;
        busy=true;
        int stamp=epoch;
        due=Math.Max(due+100,clock.ElapsedMilliseconds+65);
        try {
            string kind="Demo";
            int x=demo?Sample(tick++):await Task.Run(()=>Radio.Read(out kind));
            if(stamp!=epoch || IsDisposed || Disposing)return;
            if(x==0) throw new Exception("وای‌فای را روشن کن و به مودم وصل شو");

            AcceptSignal(x);
        }catch(Exception ex){
            if(stamp!=epoch || IsDisposed || Disposing)return;
            if(d.values.Count>0)Reset();
            var e=ex as System.ComponentModel.Win32Exception;
            error=ex is DllNotFoundException || ex is EntryPointNotFoundException
                ?"سرویس وای‌فای ویندوز در دسترس نیست"
                :e==null?ex.Message:e.NativeErrorCode==5?"مجوز مکان ویندوز را برای برنامه‌های دسکتاپ بررسی کن":
                e.NativeErrorCode==1062?"سرویس وای‌فای ویندوز متوقف است":"خطای وای‌فای ویندوز  "+e.NativeErrorCode;
            due=clock.ElapsedMilliseconds+2000;
        }finally {busy=false;}
    }
    public Astra(){
        Text="آسترا استودیو   |   پایش حرکت با وای‌فای";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        RightToLeft=RightToLeft.Yes;
        ClientSize=new Size(1000,700); MinimumSize=new Size(790,600);
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(8,10,18);
        DoubleBuffered=true; ResizeRedraw=true;
        timer.Tick+=(s,e)=>{
            GuardTick();
            var state=guard.Wave(Now,Connected||demo||measuring);
            waves.State=state;
            if(surface!=null)surface.state=state;
            if(surface==null){Poll();if(WindowState!=FormWindowState.Minimized)Invalidate();}
            else Animate();
        };
        Resize+=(s,e)=>{LayoutField();TrayState();};
        Shown+=(s,e)=>{
            if(!measuring)InitGuard();
            if(softwareOnly){timer.Interval=16;timer.Start();return;}
            surface=new Aurora(clock){diagnostic=measuring};
            surface.Click+=(a,b)=>{if(full)Toggle();};
            LayoutField();Controls.Add(surface);timer.Start();
        };
        FormClosing+=(s,e)=>{
            if(guard.Enabled && e.CloseReason==CloseReason.UserClosing)
                e.Cancel=MessageBox.Show("با خروج از آسترا پایش نگهبان متوقف می‌شود. خارج می‌شوید؟","نگهبان",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2,
                    MessageBoxOptions.RightAlign|MessageBoxOptions.RtlReading)!=DialogResult.Yes;
        };
        FormClosed+=(s,e)=>{StopGuard();timer.Dispose();waves.Dispose();};
        KeyPreview=true;
        KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.F11 || (full&&e.KeyCode==Keys.Escape))Toggle();
        };
    }
    void Toggle(){
        if(!full){
            oldState=WindowState;oldBounds=oldState==FormWindowState.Normal?Bounds:RestoreBounds;
            Rectangle area=Screen.FromControl(this).Bounds;
            WindowState=FormWindowState.Normal;
            FormBorderStyle=FormBorderStyle.None;Bounds=area;
        }else{
            FormBorderStyle=FormBorderStyle.Sizable;Bounds=oldBounds;WindowState=oldState;
        }
        full=!full;LayoutField();keyboard=probe=segment=hover=-1;Invalidate();
    }
    // All pointer hit tests and drawing share the same 1000 x 700 canvas.
    static readonly Rectangle[] buttons={
        new Rectangle(36,616,182,56),new Rectangle(230,616,191,56),
        new Rectangle(433,616,190,56),new Rectangle(638,616,326,56),
        new Rectangle(36,18,134,42),new Rectangle(182,18,170,42)
    };
    static readonly int[] tabOrder={5,4,3,2,1,0};
    int keyboard=-1,probe=-1,held=-1;
    PointF Logical(Point p){
        return new PointF((p.X-ClientSize.Width*.5f)/ScaleUI+500,(p.Y-ClientSize.Height*.5f)/ScaleUI+350);
    }
    int Hit(Point p){
        if(full)return 4;
        var pt=Logical(p);
        for(int i=0;i<buttons.Length;i++){
            if(!buttons[i].Contains((int)pt.X,(int)pt.Y))continue;
            if(i==3 && (pt.X<646||pt.X>=851))return -1;
            return i;
        }
        return -1;
    }
    int segment=-1;
    static int LevelAt(float x){return Math.Max(0,Math.Min(2,(int)((851-x)/68.34f)));}
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        var p=Logical(e.Location);
        int target=Hit(e.Location);
        int i=target==3?LevelAt(p.X):-1;
        int offset=!full&&p.Y>=490&&p.Y<=578&&p.X>=56&&p.X<=440?
            Math.Max(0,(int)Math.Round((440-p.X)*599/384)):-1;
        if(offset>=d.values.Count)offset=-1;
        if(target!=hover || offset!=probe || segment!=i){
            hover=target;probe=offset;segment=i;
            Cursor=hover>=0?Cursors.Hand:probe>=0?Cursors.Cross:Cursors.Default;
            Invalidate();
        }
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);hover=probe=segment=held=-1;Cursor=Cursors.Default;Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);keyboard=-1;held=Hit(e.Location);Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);held=-1;Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(!full){
            if(key==Keys.Tab||key==(Keys.Tab|Keys.Shift)){
                int i=Array.IndexOf(tabOrder,keyboard);
                keyboard=tabOrder[(i<0?(key==Keys.Tab?0:5):i+(key==Keys.Tab?1:5))%6];
                Invalidate();return true;
            }
            if(keyboard==3&&(key==Keys.Left||key==Keys.Right)){
                d.level=(d.level+(key==Keys.Left?1:2))%3;Invalidate();return true;
            }
            if(keyboard>=0&&(key==Keys.Enter||key==Keys.Space)){
                ActivateAction(keyboard,-1);Invalidate();return true;
            }
            if(key==Keys.Escape){keyboard=-1;Invalidate();return true;}
        }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void OnMouseClick(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        ActivateAction(Hit(e.Location),LevelAt(Logical(e.Location).X));Invalidate();
    }
    void ActivateAction(int id,int level){
        switch(id){
            case 5: ShowGuard();break;
            case 0:
                if(guard.Enabled){ShowGuard();break;}
                demo=!demo;Reset();break;
            case 1:
                try{Process.Start("ms-settings:network-wifi");}
                catch(System.ComponentModel.Win32Exception){
                    MessageBox.Show(this,"تنظیمات وای‌فای را از منوی ویندوز باز کنید.","آسترا",
                        MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1,
                        MessageBoxOptions.RightAlign|MessageBoxOptions.RtlReading);
                }
                break;
            case 2: Reset();break;
            case 3: d.level=level<0?(d.level+1)%3:level;break;
            case 4: Toggle();break;
        }
    }
    static void Label(Graphics g,string str,float x,float y,float size,Color c,bool bold=false){
        using(var f=new Font(fonts.Families[0],size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(c))
        using(var fmt=new StringFormat(str.Any(ch=>ch>=0x621 && ch<=0x657 || ch>=0x670 && ch<=0x6ff)?
                StringFormatFlags.DirectionRightToLeft:0){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            g.DrawString(Fa(str),f,b,new PointF(x,y),fmt);
    }
    static void Rtl(Graphics g,string text,float right,float y,float size,Color color,bool bold=false){
        using(var f=new Font(fonts.Families[0],size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))
        using(var fmt=new StringFormat(StringFormatFlags.DirectionRightToLeft|StringFormatFlags.NoWrap){Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center})
            {
                if(!text.Any(c=>c>=0x600 && c<=0x6ff)){
                    fmt.FormatFlags=StringFormatFlags.NoWrap;
                    fmt.Alignment=StringAlignment.Far;
                }
                g.DrawString(Fa(text),f,b,new PointF(right,y),fmt);
            }
    }
    static readonly Color Ink=Color.FromArgb(239,246,255),Aqua=Color.FromArgb(93,228,222),
        Soft=Color.FromArgb(165,186,211),Edge=Color.FromArgb(35,52,75),
        Tile=Color.FromArgb(16,28,45),Lift=Color.FromArgb(24,43,65),
        Wash=Color.FromArgb(11,21,36),Sky=Color.FromArgb(112,194,255),
        Lilac=Color.FromArgb(176,157,255),Mint=Color.FromArgb(94,235,177),
        Coral=Color.FromArgb(255,111,118),Honey=Color.FromArgb(255,190,106);
    static GraphicsPath Rounded(RectangleF r,float radius){
        var a=new GraphicsPath();
        float s=radius*2;
        a.AddArc(r.Left,r.Top,s,s,180,90);a.AddArc(r.Right-s,r.Top,s,s,270,90);
        a.AddArc(r.Right-s,r.Bottom-s,s,s,0,90);a.AddArc(r.Left,r.Bottom-s,s,s,90,90);
        a.CloseFigure();return a;
    }
    static void Plate(Graphics g,RectangleF r,float radius,Color fill,Color edge){
        using(var path=Rounded(r,radius))
        using(var brush=new SolidBrush(fill)){
            g.FillPath(brush,path);
            if(edge.A!=0)using(var pen=new Pen(edge))g.DrawPath(pen,path);
        }
    }
    static void Disc(Graphics g,float x,float y,float radius,Color color){
        using(var b=new SolidBrush(color))g.FillEllipse(b,x-radius,y-radius,radius*2,radius*2);
    }
    static void Card(Graphics g,Rectangle r){
        using(var path=Rounded(r,19))
        using(var brush=new LinearGradientBrush(r,Tile,Color.FromArgb(12,22,38),105f))
        using(var pen=new Pen(Edge)){
            g.FillPath(brush,path);g.DrawPath(pen,path);
        }
    }
    enum Mark {Play,Back,Wifi,Reset,Expand,Shield,Clock,Pulse,Signal,Graph,Lock}
    static void IconAt(Graphics g,Mark mark,float x,float y,Color color,float size=1){
        var state=g.Save();
        g.TranslateTransform(x,y);g.ScaleTransform(size,size);
        using(var pen=new Pen(color,1.8f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
            switch(mark){
            case Mark.Play:
                g.DrawEllipse(pen,-9,-9,18,18);
                using(var b=new SolidBrush(color))g.FillPolygon(b,new[]{new Point(-2,-4),new Point(5,0),new Point(-2,4)});
                break;
            case Mark.Back:
                g.DrawLine(pen,-8,0,8,0);g.DrawLine(pen,3,-5,8,0);g.DrawLine(pen,3,5,8,0);break;
            case Mark.Wifi:
                for(int i=0;i<3;i++){float r=5+4.4f*i;g.DrawArc(pen,-r,7-r,r*2,r*2,226,88);}
                Disc(g,0,7,1.6f,color);break;
            case Mark.Reset:
                g.DrawArc(pen,-8,-8,16,16,-53,279);g.DrawLine(pen,-6,-5,-6,-10);g.DrawLine(pen,-6,-5,-1,-5);
                Disc(g,0,0,2,color);break;
            case Mark.Expand:
                for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
                    g.DrawLines(pen,new[]{new Point(3*a,8*b),new Point(8*a,8*b),new Point(8*a,3*b)});
                }
                break;
            case Mark.Shield:
                g.DrawLines(pen,new[]{new Point(-8,-6),new Point(0,-9),new Point(8,-6)});
                g.DrawBezier(pen,-8,-6,-8,4,-6,6,0,10);g.DrawBezier(pen,8,-6,8,4,6,6,0,10);
                g.DrawLine(pen,-3,0,-1,2);g.DrawLine(pen,-1,2,3,-2);break;
            case Mark.Clock:
                g.DrawEllipse(pen,-8,-8,16,16);g.DrawLine(pen,0,0,0,-4);g.DrawLine(pen,0,0,3,2);break;
            case Mark.Pulse:
                g.DrawLines(pen,new[]{new Point(-10,0),new Point(-5,0),new Point(-2,-7),new Point(2,7),
                    new Point(5,0),new Point(10,0)});break;
            case Mark.Signal:
                pen.Width=2.7f;for(int j=0;j<4;j++)g.DrawLine(pen,j*5-7,7,j*5-7,5-j*4);break;
            case Mark.Graph:
                g.DrawLines(pen,new[]{new Point(-9,-7),new Point(-9,8),new Point(9,8)});
                g.DrawLines(pen,new[]{new Point(-5,2),new Point(-1,-2),new Point(3,0),new Point(8,-6)});break;
            case Mark.Lock:
                g.DrawArc(pen,-4,-9,8,10,180,180);g.DrawRectangle(pen,-7,-4,14,12);
                g.DrawLine(pen,0,1,0,3);break;
            }
        }
        g.Restore(state);
    }
    static void Brand(Graphics g){
        // Echo the application icon in the header at vector resolution.
        using(var grad=new LinearGradientBrush(new Rectangle(916,15,51,49),Aqua,Color.FromArgb(131,139,255),75))
        using(var pen=new Pen(grad,3.3f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
            g.DrawArc(pen,916,19,51,52,224,92);
            g.DrawArc(pen,923,26,37,38,227,86);
            g.DrawLines(pen,new[]{new Point(923,55),new Point(931,55),new Point(941,35),new Point(952,55),new Point(960,55)});
            Disc(g,941.5f,53,3.2f,Ink);
        }
        Rtl(g,"آسترا",905,38,27,Ink,true);
    }
    void ActionTile(Graphics g,int id,Mark icon,string text,Color accent,bool emphasis=false){
        Rectangle r=buttons[id];int cx=r.X+r.Width/2,cy=r.Y+r.Height/2;
        bool over=hover==id;
        Color fill=over?Lift:Wash;
        Color stroke=over?Color.FromArgb(125,accent):Edge;
        Color ink=icon==Mark.Lock?Soft:Ink;
        if(emphasis){
            fill=over?ControlPaint.Light(accent,.24f):accent;ink=accent=BackColor;stroke=fill;
        }
        if(held==id && over)fill=ControlPaint.Dark(fill,.13f);
        Plate(g,r,13,fill,stroke);
        using(var f=UiFont(16,true)){
            float half=g.MeasureString(text,f).Width*.5f;
            IconAt(g,icon,cx+half+4,cy,accent,id==5?1.06f:1f);
        }
        Label(g,text,cx-14,cy,16,ink,true);
    }
    void Header(Graphics g,bool has,double now){
        Brand(g);
        var indicator=demo?Honey:has?Mint:Soft;
        int w=demo?151:117;
        Plate(g,new Rectangle(817-w,22,w,34),17,Color.FromArgb(19,indicator),Color.FromArgb(42,indicator));
        Disc(g,797,39,7,Color.FromArgb(27,indicator));Disc(g,797,39,3.6f,indicator);
        Label(g,demo?"نمایش آزمایشی":has?"پایش زنده":"بدون اتصال",809-w/2,39,15,indicator,true);
        ActionTile(g,4,Mark.Expand,"تمام‌صفحه",Soft);
        string text=!guard.Enabled?"نگهبان":guard.Left(now)>0?"فرصت خروج":guard.Watching?"نگهبان فعال":"نگهبان در انتظار";
        Color accent=!guard.Enabled?Aqua:guard.Left(now)>0?Honey:
            guard.Wave(now,Connected)==WaveState.Alarm?Coral:guard.Watching?Mint:Soft;
        ActionTile(g,5,Mark.Shield,text,accent,true);
        using(var p=new Pen(Color.FromArgb(22,36,55)))g.DrawLine(p,36,77,964,77);
    }
    void Status(Graphics g,bool has,bool hot,double now){
        bool preparing=has&&d.remaining>0;
        bool flat=has&&d.still>=100;
        bool exit=guard.Left(now)>0;
        var state=guard.Wave(now,Connected||demo||measuring);
        string title=!has?"اتصال برقرار نیست":preparing?"در حال تنظیم محیط":hot?"حرکت احتمالی":flat?"سیگنال ثابت است":"در حال پایش محیط";
        string desc=!has?error:preparing?"محیط را آرام نگه دارید  ·  "+Math.Ceiling(d.remaining/10.0)+" ثانیه مانده":
            demo?"در این حالت، تغییرات سیگنال شبیه‌سازی می‌شوند":
            hot?"تغییر قدرت سیگنال می‌تواند نشانهٔ حرکت باشد":flat?"کارت وای‌فای تغییری گزارش نکرده است":
            "تغییرات قدرت سیگنال وای‌فای بررسی می‌شود";
        Color color=hot?Honey:Ink;
        if(exit){
            title=guard.State(now);color=Honey;
            desc="برای ترک محیط "+guard.Delay+" دقیقه فرصت دارید. هشدار حرکت هنوز فعال نیست.";
        }else if(state==WaveState.Alarm){
            title="هشدار حرکت";color=Coral;desc="نگهبان تغییر سیگنال را به‌عنوان حرکت احتمالی ثبت کرد";
        }else if(guard.Enabled && state==WaveState.Offline && !preparing){
            title=guard.State(now);color=Honey;
        }else if(state==WaveState.Armed&&!hot){
            title="نگهبان فعال است";color=Mint;
            desc=flat?"سیگنال وای‌فای ثابت است":"نگهبان تغییرات سیگنال وای‌فای را بررسی می‌کند";
        }
        Label(g,title,500,383,27,color,true);
        Label(g,desc,500,415,16,Soft);
        if(preparing||exit){
            float percent=exit?1-guard.Left(now)/(guard.Delay*60f):1-d.remaining/(float)Detector.BaseCount;
            using(var p=new Pen(Edge,3){StartCap=LineCap.Round,EndCap=LineCap.Round}){
                g.DrawLine(p,378,436,622,436);
                p.Color=exit?Honey:Aqua;g.DrawLine(p,622-244*percent,436,622,436);
            }
        }
    }
    void Stats(Graphics g,bool has,bool hot){
        Card(g,new Rectangle(475,452,489,143));
        using(var p=new Pen(Edge)){
            g.DrawLine(p,787,478,787,569);g.DrawLine(p,647,478,647,569);
        }
        IconAt(g,Mark.Signal,931,486,Aqua,.96f);Rtl(g,"قدرت سیگنال",910,486,16,Soft,true);
        IconAt(g,Mark.Pulse,753,486,Lilac);Rtl(g,"رویدادها",732,486,16,Soft,true);
        IconAt(g,Mark.Clock,615,486,Sky);Rtl(g,"آخرین رویداد",594,486,16,Soft,true);
        Label(g,has?d.values.Last().ToString():"—",876,529,32,has?Aqua:Soft,true);
        Label(g,"دسی‌بل میلی‌وات",876,565,14,Soft);
        Label(g,d.events.ToString(),717,539,d.events>99999?23:31,hot?Honey:Ink,true);
        Label(g,d.lastEvent,561,539,24,Ink,true);
    }
    void History(Graphics g){
        Card(g,new Rectangle(36,452,425,143));
        IconAt(g,Mark.Graph,427,481,Aqua,.91f);Rtl(g,"نوسان سیگنال",407,481,16,Ink,true);
        bool show=probe>=0&&probe<d.values.Count;
        if(show){
            var v=d.values[d.values.Count-1-probe];
            Label(g,probe==0?"اکنون":Math.Round(probe*.1,1)+" ثانیه پیش",163,481,15,Aqua,true);
            Label(g,v.ToString(),81,481,15,Aqua,true);
        }else Label(g,"۶۰ ثانیهٔ اخیر",108,481,14,Soft);
        using(var grid=new Pen(Edge){DashPattern=new float[]{3,5}}){
            for(int i=0;i<=2;i++)g.DrawLine(grid,56,511+i*27,440,511+i*27);
        }
        if(d.values.Count==0){Label(g,"در انتظار سیگنال",248,539,15,Soft);return;}
        int count=d.values.Count,lo=d.values.Min()-1,hi=d.values.Max()+1;
        var points=new PointF[count];
        for(int i=0;i<count;i++)points[i]=new PointF(440-(count-1-i)*384f/599,510+54f*(hi-d.values[i])/(hi-lo));
        if(count>1){
            using(var path=new GraphicsPath())
            using(var wash=new LinearGradientBrush(new Rectangle(56,509,384,71),Color.FromArgb(83,Aqua),Color.FromArgb(0,Aqua),90))
            using(var pen=new Pen(Aqua,1.75f){LineJoin=LineJoin.Round}){
                path.AddLines(points);path.AddLine(440,578,points[0].X,578);path.CloseFigure();
                g.FillPath(wash,path);g.DrawLines(pen,points);
            }
            foreach(int m in d.markers){
                var pt=points[count-1-(d.total-m)];
                Disc(g,pt.X,pt.Y,4,Wash);Disc(g,pt.X,pt.Y,2.7f,Honey);
            }
        }
        var end=points[count-1-(show?probe:0)];
        if(show)using(var p=new Pen(Soft))g.DrawLine(p,end.X,505,end.X,574);
        Disc(g,end.X,end.Y,7.5f,Color.FromArgb(41,Aqua));Disc(g,end.X,end.Y,3.5f,Aqua);
    }
    void Footer(Graphics g,bool has){
        if(guard.Enabled)ActionTile(g,0,Mark.Lock,hover==0?"تنظیمات نگهبان":"نمایش آزمایشی",Soft);
        else ActionTile(g,0,demo?Mark.Back:Mark.Play,demo?"بازگشت به پایش":"نمایش آزمایشی",demo?Honey:Lilac,demo);
        ActionTile(g,1,Mark.Wifi,"تنظیمات وای‌فای",has?Sky:Aqua,!has);
        ActionTile(g,2,Mark.Reset,"تنظیم دوبارهٔ محیط",Aqua);
        Plate(g,buttons[3],13,Wash,Edge);
        Rtl(g,"حساسیت",944,644,16,Ink,true);
        for(int i=0;i<3;i++){
            int x=784-i*68;
            bool selected=d.level==i;
            var fill=selected?Color.FromArgb(21,62,73):segment==i?Lift:Tile;
            var stroke=selected?Color.FromArgb(47,126,133):Color.Transparent;
            Plate(g,new Rectangle(x,624,62,40),10,fill,stroke);
            Label(g,new[]{"کم","متوسط","زیاد"}[i],x+31,644,15,selected?Aqua:Soft,true);
        }
        if(keyboard>=0){
            var ring=buttons[keyboard];ring.Inflate(3,3);
            Plate(g,ring,16,Color.Transparent,Aqua);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        if(ClientSize.Width<=0||ClientSize.Height<=0)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        bool has=d.values.Count>0;
        double now=clock.Elapsed.TotalSeconds;
        bool hot=has && now-eventStart<2;
        if(surface==null)waves.State=guard.Wave(now,Connected||demo||measuring);
        var frame=surface==null?waves.Render(now,now-eventStart,now-rippleStart,strength):null;
        if(full){
            float w=Math.Min(ClientSize.Width*1.14f,ClientSize.Height*2.3f),h=w*380/1080;
            if(frame!=null)Waves.Draw(g,frame,(ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
            if(guard.Enabled)Rtl(g,guard.State(now),ClientSize.Width-32,35,18,guard.Watching?Mint:Honey,true);
            else if(!measuring&&(demo||!has||d.remaining>0))Rtl(g,demo?"نمایش آزمایشی":has?"در حال تنظیم محیط":error,ClientSize.Width-32,35,18,Soft);
            return;
        }
        if(frame!=null)Waves.Draw(g,frame,(ClientSize.Width-1000*ScaleUI)/2,ClientSize.Height*.5f-272*ScaleUI,1000*ScaleUI,288*ScaleUI);
        g.TranslateTransform((ClientSize.Width-1000*ScaleUI)/2,(ClientSize.Height-700*ScaleUI)/2);
        g.ScaleTransform(ScaleUI,ScaleUI);
        Header(g,has,now);Status(g,has,hot,now);
        Stats(g,has,hot);History(g);Footer(g,has);
    }
    [STAThread] static int Main(string[] args){
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        Application.EnableVisualStyles(); Assets();
        if(args.Contains("--privacy-test")){
            try{GuardTests.Privacy();return 0;}catch{return 12;}
        }
        if(args.Contains("--test")){
            try{GuardTests.Run();}catch(Exception ex){
                System.IO.File.WriteAllText("guard-test-error.txt",ex.GetType().Name+" "+ex.Message);return 11;
            }
            var test=new Detector();
            for(int i=0;i<160;i++)test.Add(-52);
            if(test.events!=0)return 1;
            test.Add(-51);test.Add(-52);
            if(test.events!=0)return 2;
            for(int i=0;i<20;i++)test.Add(-52);
            test.Add(-53);test.Add(-53);
            if(test.events!=1)return 3;
            for(int i=0;i<620;i++)test.Add(-53);
            if(test.markers.Count!=0 || test.values.Count!=600)return 4;
            test.Add(-57);
            if(!test.active || test.events!=2)return 5;
            var noisy=new Detector();
            for(int i=0;i<200;i++)noisy.Add(-52+i%2);
            if(noisy.events!=0)return 6;
            using(var app=new Astra())
            using(var img=new Bitmap(app.Width,app.Height)){
                app.demo=true;
                if(app.ActivateGuard()==null || app.guard.Enabled)return 13;
                for(int i=0;i<445;i++)app.AcceptSignal(Sample(i));
                app.eventStart=app.clock.Elapsed.TotalSeconds-.38;
                app.waves.Reset();app.waves.Launch(app.eventStart,app.strength);
                app.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("preview.png");
                app.demo=false;app.Reset();
                for(int i=0;i<160;i++)app.AcceptSignal(-52);
                app.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("flat.png");
                app.guard.Arm(app.Now,5);
                app.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("exit-test.png");
                app.guard.Disarm();
                // Exercise the real detector and Guardian bridge without any
                // network transport, personal settings or live radio readings.
                int alerts=0;
                app.guard.Notice=(text,motion)=>{if(motion)alerts++;};
                app.guard.Arm(app.Now-301,5);
                app.AcceptSignal(-59);
                if(alerts!=1)return 14;
                app.guard.Disarm();
                app.full=true;
                app.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("focus.png");
            }
            return 0;
        }
        if(args.Contains("--probe")){
            try{string src;return Radio.Read(out src)==0?10:0;}
            catch(System.ComponentModel.Win32Exception ex){return 1000+ex.NativeErrorCode;}
            catch{return 99;}
        }
        var window=new Astra{measuring=args.Contains("--gpu-test"),softwareOnly=args.Contains("--software")};
        if(args.Contains("--demo")&&!window.measuring){window.demo=true;window.Reset();}
        if(args.Contains("--background"))window.Shown+=(o,e)=>window.WindowState=FormWindowState.Minimized;
        if(args.Contains("--guard-preview")){
            using(var panel=new GuardPanel(window)){
                panel.StartPosition=FormStartPosition.Manual;panel.Location=new Point(-5000,-5000);
                panel.ShowInTaskbar=false;panel.Show();Application.DoEvents();
                using(var img=new Bitmap(panel.Width,panel.Height)){
                    for(int i=0;i<4;i++){
                        panel.Tab(i);Application.DoEvents();
                        panel.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("guardian"+i+".png");
                    }
                }
            }
            return 0;
        }
        if(window.measuring){Application.Run(window);return 0;}
        bool created;
        using(var instance=new System.Threading.Mutex(true,@"Local\AstraWifiMotion.Guardian",out created)){
            if(!created){MessageBox.Show("آسترا در حال اجراست. پنجره یا نماد کنار ساعت را بررسی کنید.","آسترا");return 0;}
            Application.Run(window);
        }
        return 0;
    }
}
