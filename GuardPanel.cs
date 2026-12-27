// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Linq;

partial class Astra {
    sealed class GuardPanel:Form {
        static readonly Color Canvas=Color.FromArgb(7,13,25),Card=Color.FromArgb(16,28,45),
            Field=Color.FromArgb(25,41,62),Ink=Color.FromArgb(237,245,255),
            Dim=Color.FromArgb(166,187,209),Sky=Color.FromArgb(144,209,245),
            Mint=Color.FromArgb(93,228,222),Amber=Color.FromArgb(255,195,120),
            Selected=Color.FromArgb(17,55,66),Edge=Color.FromArgb(39,59,81),
            InputColor=Color.FromArgb(9,20,36),Coral=Color.FromArgb(255,151,143);
        readonly Astra app;
        readonly Timer refresh=new Timer{Interval=250};
        readonly System.Windows.Forms.Panel[] pages=new System.Windows.Forms.Panel[4];
        readonly Button[] tabs=new Button[4],modes=new Button[3];
        readonly Label status,feedback,explanation,pairInfo,pairCode,activity,transport,method;
        readonly Button arm,link;
        readonly CheckBox tg,control,mail,audio,sleep,log,background,login,connection;
        readonly TextBox token,sender,password,recipient;
        readonly NumericUpDown minutes,window,gap;
        readonly System.Threading.CancellationTokenSource life=new System.Threading.CancellationTokenSource();
        System.Threading.CancellationTokenSource pairing;
        string linkedToken;
        long owner;
        int mode,version;
        bool sending;

        static void Round(Graphics g,Rectangle bounds,int r,Color fill,Color edge){
            int d=r*2,x=bounds.X,y=bounds.Y,right=bounds.Right-1,bottom=bounds.Bottom-1;
            using(var path=new GraphicsPath())
            using(var brush=new SolidBrush(fill))
            using(var pen=new Pen(edge)){
                path.AddArc(x,y,d,d,180,90);path.AddArc(right-d,y,d,d,270,90);
                path.AddArc(right-d,bottom-d,d,d,0,90);path.AddArc(x,bottom-d,d,d,90,90);
                path.CloseFigure();g.FillPath(brush,path);g.DrawPath(pen,path);
            }
        }
        static void WriteText(Graphics g,string value,Font font,Color color,Rectangle bounds,bool center){
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var format=new StringFormat(StringFormatFlags.DirectionRightToLeft))
            using(var brush=new SolidBrush(color)){
                format.Alignment=center?StringAlignment.Center:StringAlignment.Near;
                format.LineAlignment=StringAlignment.Center;
                g.DrawString(value,font,brush,bounds,format);
            }
        }
        enum Glyph { None, Bell, Telegram, Mail, History, Return, Shield, Check, Test, Plus, Minus }
        static void Symbol(Graphics g,Glyph glyph,float x,float y,float scale,Color color){
            var state=g.Save();
            g.TranslateTransform(x,y);g.ScaleTransform(scale,scale);
            using(var p=new Pen(color,1.7f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
                switch(glyph){
                case Glyph.Bell:
                    g.DrawArc(p,-6,-8,12,12,180,180);
                    g.DrawLines(p,new[]{new Point(-6,-2),new Point(-6,2),new Point(-8,5),
                        new Point(8,5),new Point(6,2),new Point(6,-2)});
                    g.DrawArc(p,-2,6,4,3,10,160);break;
                case Glyph.Telegram:
                case Glyph.Test:
                    g.DrawPolygon(p,new[]{new Point(-10,0),new Point(9,-8),new Point(5,9),new Point(-2,3)});
                    g.DrawLine(p,-2,3,3,-2);break;
                case Glyph.Mail:
                    g.DrawRectangle(p,-9,-6,18,13);
                    g.DrawLines(p,new[]{new Point(-8,-5),new Point(0,1),new Point(8,-5)});break;
                case Glyph.History:
                    g.DrawLines(p,new[]{new Point(-10,0),new Point(-6,0),new Point(-3,-8),new Point(2,8),
                        new Point(5,0),new Point(10,0)});break;
                case Glyph.Return:
                    g.DrawLine(p,-8,0,8,0);g.DrawLine(p,8,0,2,-6);g.DrawLine(p,8,0,2,6);break;
                case Glyph.Shield:
                    g.DrawLines(p,new[]{new Point(-8,-6),new Point(0,-9),new Point(8,-6)});
                    g.DrawBezier(p,-8,-6,-8,4,-6,6,0,10);g.DrawBezier(p,8,-6,8,4,6,6,0,10);
                    g.DrawLine(p,-3,0,-1,2);g.DrawLine(p,-1,2,3,-2);break;
                case Glyph.Check:
                    g.DrawLine(p,-6,0,-2,4);g.DrawLine(p,-2,4,6,-5);break;
                case Glyph.Plus:
                case Glyph.Minus:
                    g.DrawLine(p,-5,0,5,0);if(glyph==Glyph.Plus)g.DrawLine(p,0,-5,0,5);break;
                }
            }
            g.Restore(state);
        }

        // Keep the native button, checkbox and numeric editor handling keyboard
        // navigation, validation and accessibility. Only their surfaces change.
        sealed class SurfaceButton:Button {
            public Glyph GlyphId;
            public bool Navigation;
            bool hover,held;
            public SurfaceButton(){DoubleBuffered=true;}
            protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
            protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
            protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);held=true;Invalidate();}
            protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);held=false;Invalidate();}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
                bool selected=BackColor==Selected;
                var fill=BackColor;
                if(Enabled&&hover)fill=held?ControlPaint.Dark(fill,.07f):Color.FromArgb(
                    Math.Min(fill.R+10,255),Math.Min(fill.G+13,255),Math.Min(fill.B+17,255));
                var edge=selected?Color.FromArgb(45,115,123):BackColor==Field?Edge:fill;
                if(Focused&&ShowFocusCues)edge=Ink;
                Round(g,ClientRectangle,Height>=42?12:9,fill,edge);
                var text=ClientRectangle;
                var ink=Enabled?ForeColor:Dim;
                if(GlyphId!=Glyph.None){
                    if(Navigation){
                        Symbol(g,GlyphId,Width-26,Height/2,.95f,ink);
                        text.Width-=47;
                    }else if(Text.Length==0)Symbol(g,GlyphId,Width/2,Height/2,1,ink);
                    else{
                        float w=g.MeasureString(Text,Font).Width;
                        Symbol(g,GlyphId,(Width+w)/2+5,Height/2,.93f,ink);
                        text.Width-=28;
                    }
                }
                WriteText(g,Text,Font,ink,text,!Navigation);
            }
        }
        sealed class Switch:CheckBox {
            public Switch(){
                // CheckBox may skip its normal background pass. We own every
                // pixel of this row, including the space behind RTL text.
                BackColor=Card;
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
            }
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;
                g.Clear(BackColor);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var rect=new Rectangle(1,7,37,20);
                var fill=Checked?Mint:Color.FromArgb(54,73,96);
                Round(g,rect,9,fill,Focused&&ShowFocusCues?Ink:fill);
                using(var brush=new SolidBrush(Checked?Canvas:Ink))g.FillEllipse(brush,Checked?20:4,10,13,13);
                WriteText(g,Text,Font,Enabled?ForeColor:Dim,new Rectangle(45,0,Width-45,Height),false);
            }
        }
        sealed class Caption:Label {
            protected override void OnPaint(PaintEventArgs e){
                if(RightToLeft==RightToLeft.No){base.OnPaint(e);return;}
                WriteText(e.Graphics,Text,Font,ForeColor,ClientRectangle,TextAlign==ContentAlignment.MiddleCenter);
            }
        }
        sealed class Sheet:System.Windows.Forms.Panel {
            public int Index;
            public Sheet(){BackColor=Card;DoubleBuffered=true;}
            protected override void OnPaint(PaintEventArgs e){
                base.OnPaint(e);
                using(var p=new Pen(Edge)){
                    if(Index==0)e.Graphics.DrawLine(p,26,148,496,148);
                    if(Index==1)e.Graphics.DrawLine(p,26,311,496,311);
                    if(Index==3)e.Graphics.DrawLine(p,26,207,496,207);
                }
            }
        }
        static Label Note(Control p,string title,int x,int y,int w,int h,int size,Color color,bool bold=false){
            var l=new Caption{Text=title,AutoSize=false,RightToLeft=RightToLeft.Yes,
                UseCompatibleTextRendering=true,TextAlign=ContentAlignment.MiddleLeft,ForeColor=color,
                Font=UiFont(size,bold),BackColor=Color.Transparent,Padding=new Padding(0)};
            l.SetBounds(x,y,w,h);p.Controls.Add(l);return l;
        }
        static Button Action(Control p,string title,int x,int y,int w,int h,EventHandler click,Glyph glyph=Glyph.None,bool nav=false){
            var b=new SurfaceButton{Text=title,BackColor=Field,ForeColor=Ink,FlatStyle=FlatStyle.Flat,GlyphId=glyph,Navigation=nav,
                UseCompatibleTextRendering=true,Font=UiFont(16,true),Cursor=Cursors.Hand,RightToLeft=RightToLeft.Yes};
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(39,70,94);
            b.SetBounds(x,y,w,h);b.Click+=click;p.Controls.Add(b);return b;
        }
        static CheckBox Check(Control p,string title,int x,int y,int w,bool initial){
            var c=new Switch{Text=title,Checked=initial,ForeColor=Ink,UseCompatibleTextRendering=true,
                RightToLeft=RightToLeft.Yes,Cursor=Cursors.Hand,Font=UiFont(16)};
            c.SetBounds(x,y,w,34);p.Controls.Add(c);return c;
        }
        static TextBox Input(Control p,string value,int y,bool secret){
            var box=new System.Windows.Forms.Panel{BackColor=InputColor};
            box.SetBounds(26,y-3,474,36);p.Controls.Add(box);
            var field=new TextBox{Text=value,UseSystemPasswordChar=secret,RightToLeft=RightToLeft.No,
                BorderStyle=BorderStyle.None,BackColor=InputColor,ForeColor=Ink,MaxLength=254,Font=new Font("Segoe UI",12)};
            field.SetBounds(12,7,450,24);box.Controls.Add(field);
            box.Paint+=(o,e)=>{
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.Clear(Card);
                Round(e.Graphics,box.ClientRectangle,10,InputColor,field.Focused?Mint:Edge);
            };
            field.GotFocus+=(o,e)=>box.Invalidate();field.LostFocus+=(o,e)=>box.Invalidate();
            box.Click+=(o,e)=>field.Focus();return field;
        }
        static NumericUpDown Number(Control p,string title,int y,int min,int max,int value){
            Note(p,title,160,y,340,34,16,Ink);
            // The central clip hosts the native text editor. The surrounding
            // buttons call its increment methods and honour its enabled state.
            var clip=new System.Windows.Forms.Panel{BackColor=Card};
            clip.SetBounds(61,y+3,50,28);p.Controls.Add(clip);
            var n=new NumericUpDown{Minimum=min,Maximum=max,Value=value,RightToLeft=RightToLeft.No,
                AccessibleName=title,BackColor=Card,ForeColor=Ink,BorderStyle=BorderStyle.None,
                TextAlign=HorizontalAlignment.Center,Font=new Font("Segoe UI",12)};
            n.SetBounds(0,1,68,28);clip.Controls.Add(n);
            var minus=Action(p,"",26,y,34,34,(o,e)=>n.DownButton(),Glyph.Minus);
            var plus=Action(p,"",112,y,34,34,(o,e)=>n.UpButton(),Glyph.Plus);
            minus.AccessibleName="کاهش "+title;plus.AccessibleName="افزایش "+title;
            plus.ForeColor=minus.ForeColor=Mint;
            n.EnabledChanged+=(o,e)=>minus.Enabled=plus.Enabled=n.Enabled;
            return n;
        }
        void Message(string text,bool warning=false){
            feedback.Text=text;feedback.ForeColor=warning?Amber:Mint;
        }
        public void Tab(int k){
            for(int i=0;i<pages.Length;i++){
                pages[i].Visible=i==k;tabs[i].ForeColor=i==k?Mint:Dim;tabs[i].BackColor=i==k?Selected:Canvas;
            }
        }
        void Mode(int k){
            mode=k;
            for(int i=0;i<modes.Length;i++){
                modes[i].BackColor=i==k?Selected:Field;
                modes[i].ForeColor=i==k?Mint:Dim;
            }
            method.Text=new[]{"هر رویداد تشخیص‌داده‌شده، با رعایت فاصلهٔ هشدارها",
                "۲ رویداد در بازهٔ بررسی یا یک تغییر حداقل ۵ دسی‌بلی",
                "۳ رویداد در بازهٔ بررسی یا یک تغییر حداقل ۸ دسی‌بلی"}[k];
        }
        public GuardPanel(Astra parent){
            app=parent;var s=app.settings;version=app.revision;
            Text="آسترا   |   نگهبان";Icon=parent.Icon;BackColor=Canvas;
            FormBorderStyle=FormBorderStyle.FixedDialog;MinimizeBox=MaximizeBox=false;
            StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
            ClientSize=new Size(772,642);DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
            Note(this,"نگهبان",576,14,121,46,26,Ink,true);
            status=Note(this,"",26,17,283,41,17,Mint,true);
            status.TextAlign=ContentAlignment.MiddleCenter;
            for(int i=0;i<tabs.Length;i++){
                int j=i;
                tabs[i]=Action(this,new[]{"تنظیم هشدار","تلگرام","ایمیل پشتیبان","پایش و گزارش"}[i],
                    566,78+i*54,186,46,(o,e)=>Tab(j),new[]{Glyph.Bell,Glyph.Telegram,Glyph.Mail,Glyph.History}[i],true);
                pages[i]=new Sheet{Index=i};
                pages[i].SetBounds(22,82,522,422);Controls.Add(pages[i]);
            }
            Note(this,"دقت تشخیص",573,314,162,28,15,Sky,true);
            Note(this,"تشخیص بر اساس نوسان وای‌فای است. تداخل هم ممکن است هشدار ایجاد کند.",573,344,162,94,14,Dim);
            Action(this,"بازگشت",566,466,186,42,(o,e)=>Close(),Glyph.Return,true);
            var a=pages[0];
            Note(a,"خروج از محیط",24,12,476,37,19,Ink,true);
            minutes=Number(a,"فرصت خروج (دقیقه)",58,5,60,s.Minutes);
            explanation=Note(a,"",24,95,476,54,15,Sky);
            Note(a,"فیلتر هشدار",24,156,476,33,18,Ink,true);
            for(int i=0;i<3;i++){
                int j=i;
                modes[i]=Action(a,GuardSettings.Modes[i],347-i*161,196,153,40,(o,e)=>Mode(j));
            }
            method=Note(a,"",22,240,478,46,15,Dim);
            Mode(s.Mode);
            window=Number(a,"بازهٔ بررسی رویدادها (ثانیه)",293,2,15,s.Window);
            gap=Number(a,"فاصلهٔ هشدارهای متوالی (ثانیه)",339,5,600,s.Gap);
            audio=Check(a,"پخش آژیر سه‌ثانیه‌ای در رایانه",26,380,474,s.Sound);
            var b=pages[1];
            tg=Check(b,"ارسال هشدار به تلگرام",26,12,474,s.Telegram);
            Note(b,"در تلگرام با ‎@BotFather‎ یک ربات اختصاصی بسازید. توکن ربات را فقط در کادر زیر وارد کنید.",24,52,476,60,15,Dim);
            token=Input(b,s.Token,121,true);
            token.MaxLength=100;
            linkedToken=s.Token;owner=s.Owner;
            link=Action(b,"اتصال با کد موقت",285,167,215,42,Pair);
            Action(b,"پاک کردن اتصال",26,167,242,42,(o,e)=>{
                CancelPair();linkedToken="";owner=0;token.Clear();control.Checked=tg.Checked=false;
                pairInfo.Text="برای حذف کامل، ذخیره را بزنید.";pairCode.Text="";
            });
            pairInfo=Note(b,owner>0?"چت خصوصی جفت شده است.":"برای اتصال، ابتدا توکن را وارد کنید.",24,218,476,62,15,Sky);
            pairCode=Note(b,"",26,278,474,35,19,Amber,true);
            pairCode.RightToLeft=RightToLeft.No;pairCode.TextAlign=ContentAlignment.MiddleCenter;
            pairCode.Font=new Font("Consolas",14,FontStyle.Bold);
            token.TextChanged+=(o,e)=>{CancelPair();pairCode.Text="";pairInfo.Text="برای توکن جدید دوباره اتصال را انجام دهید.";};
            control=Check(b,"کنترل دوطرفه فقط از چت خصوصی جفت‌شده",26,319,474,s.Remote);
            Note(b,"با کنترل دوطرفه، پس از ذخیره ‎/start‎ را بفرستید. فقط زمان، وضعیت و دادهٔ سیگنال را با ربات خود به اشتراک بگذارید.",26,354,474,62,14,Dim);
            var c=pages[2];
            mail=Check(c,"ارسال از طریق جیمیل",26,12,474,s.Mail);
            Note(c,"در صورت خطای تلگرام، هشدار به این نشانی فرستاده می‌شود. اگر تلگرام خاموش باشد، ایمیل مسیر اصلی است.",24,48,476,58,15,Dim);
            Note(c,"حساب فرستندهٔ جیمیل",26,110,474,30,15,Ink);
            sender=Input(c,s.Sender,143,false);
            Note(c,"رمز برنامهٔ گوگل (۱۶ کاراکتر)",26,185,474,30,15,Ink);
            password=Input(c,s.Password,218,true);
            Note(c,"نشانی گیرندهٔ هشدار",26,260,474,30,15,Ink);
            recipient=Input(c,s.Recipient,293,false);
            Note(c,"در حساب گوگل تأیید دومرحله‌ای را فعال و رمز برنامه بسازید. رمز اصلی حساب گوگل را اینجا وارد نکنید.",26,342,474,64,15,Amber);
            var d=pages[3];
            background=Check(d,"هنگام کوچک‌سازی، کنار ساعت ویندوز بماند",26,12,474,s.Background);
            sleep=Check(d,"جلوگیری از خواب خودکار هنگام نگهبانی",26,51,474,s.KeepAwake);
            login=Check(d,"اجرای آسترا بعد از ورود به ویندوز (نگهبان خاموش)",26,90,474,s.StartAtLogin);
            connection=Check(d,"اطلاع‌رسانی قطع و بازگشت وای‌فای هنگام پایش",26,129,474,s.Connection);
            log=Check(d,"تاریخچهٔ ۲۴ ساعت اخیر فقط در حافظهٔ این اجرا",26,168,474,s.History);
            Note(d,"وضعیت ارسال پیام",26,216,474,29,16,Ink,true);
            transport=Note(d,"",26,244,474,49,15,Sky);
            Note(d,"آخرین هشدارها",26,294,474,29,16,Ink,true);
            activity=Note(d,"",26,323,474,93,15,Dim);
            feedback=Note(this,"",22,519,730,45,15,Dim);
            arm=Action(this,"فعال‌سازی نگهبان",486,574,266,48,(o,e)=>{
                if(app.guard.Enabled){Message(app.DeactivateGuard());RefreshState();return;}
                if(app.demo||!app.Connected){Message(app.ActivateGuard(),true);return;}
                if(!Commit())return;
                Message(app.ActivateGuard(),!app.guard.Enabled||(!app.settings.Telegram&&!app.settings.Mail));RefreshState();
            },Glyph.Shield);
            Action(this,"ذخیرهٔ تنظیمات",254,574,220,48,(o,e)=>{
                if(Commit())Message("تنظیمات برای حساب ویندوز شما ذخیره شد.");
            },Glyph.Check);
            Action(this,"آزمایش ارسال",22,574,220,48,Test,Glyph.Test);
            if(!s.Telegram && !s.Mail)Message("ارسال به گوشی خاموش است. تلگرام یا ایمیل را تنظیم و آزمایش کنید.",true);
            else Message("برای بررسی دریافت پیام، آزمایش ارسال را بزنید.");
            if(!String.IsNullOrEmpty(app.lastDelivery))Message(app.lastDelivery);
            Tab(0);RefreshState();
            refresh.Tick+=(o,e)=>RefreshState();
            Shown+=(o,e)=>refresh.Start();
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            Round(g,new Rectangle(20,16,294,43),20,Card,Edge);
            Round(g,new Rectangle(16,71,534,444),20,Card,Edge);
            Round(g,new Rectangle(706,15,46,46),15,Selected,Color.FromArgb(36,88,98));
            Symbol(g,Glyph.Shield,728,37,1.3f,Mint);
            using(var p=new Pen(Edge))g.DrawLine(p,572,302,749,302);
            for(int i=0;i<12;i++){
                var path=new PointF[81];
                for(int j=0;j<path.Length;j++){
                    double t=j/80.0,weight=Math.Pow(Math.Sin(Math.PI*t),2);
                    double height=weight*(12*Math.Sin(14*t+i*.29)+6*Math.Cos(17*t-i*.16));
                    path[j]=new PointF(343+j*3,37+(float)height);
                }
                using(var p=new Pen(Color.FromArgb(90-i*5,i<6?Mint:Sky),1f))g.DrawLines(p,path);
            }
        }
        void RefreshState(){
            bool active=app.guard.Enabled;
            status.Text=Persian(app.guard.State(app.Now));
            status.ForeColor=!active?Dim:app.guard.Watching?Mint:Amber;
            arm.Text=active?(app.guard.Left(app.Now)>0?"لغو شمارش معکوس":"خاموش کردن نگهبان"):"فعال‌سازی نگهبان";
            arm.BackColor=active?Coral:Mint;arm.ForeColor=Canvas;
            minutes.Enabled=!active;
            explanation.Text=active?(app.guard.Left(app.Now)>0?"برای ترک محیط "+Persian(app.guard.Delay)+" دقیقه فرصت دارید. در این مدت هشدار حرکتی ارسال نمی‌شود.":"فرصت خروج پایان یافته است. زمان را پس از خاموش کردن تغییر دهید."):
                "پس از فعال‌سازی "+Persian((int)minutes.Value)+" دقیقه برای ترک محیط وقت دارید. حداقل زمان خروج ۵ دقیقه است.";
            string delivery=(app.botStatus+"\n"+app.lastDelivery).Trim();
            transport.Text=delivery.Length==0?"هنوز گزارشی از ارسال پیام وجود ندارد.":delivery;
            activity.Text=String.Join("\n",app.Recent(false).Split('\n').Take(4));
        }
        GuardSettings ReadFields(){
            var s=new GuardSettings{Minutes=(int)minutes.Value,Mode=mode,Window=(int)window.Value,Gap=(int)gap.Value,
                Sound=audio.Checked,KeepAwake=sleep.Checked,Background=background.Checked,StartAtLogin=login.Checked,
                Connection=connection.Checked,History=log.Checked,Telegram=tg.Checked,Remote=tg.Checked&&control.Checked,
                Mail=mail.Checked,Sender=sender.Text.Trim(),Recipient=recipient.Text.Trim(),
                Password=password.Text.Replace(" ","").Trim(),Token=token.Text.Trim()};
            s.Owner=linkedToken==s.Token?owner:0;
            return s;
        }
        bool Commit(){
            if(version!=app.revision){Message("تنظیمات از تلگرام تغییر کرده است. این پنجره را ببندید و دوباره باز کنید.",true);return false;}
            if(pairing!=null){Message("ابتدا اتصال را کامل یا لغو کنید.",true);return false;}
            var s=ReadFields();var problem=s.Validate();
            if(problem!=null){Message(problem,true);return false;}
            if(!s.Mail){s.Sender=s.Password=s.Recipient="";}
            if(!s.Telegram){s.Token="";s.Owner=0;}
            try{
                app.SaveSettings(s);version=app.revision;
                if(!s.Telegram){
                    owner=0;linkedToken="";token.Clear();control.Checked=false;
                    pairInfo.Text="برای اتصال، ابتدا توکن را وارد کنید.";
                }
                if(!s.Mail){sender.Clear();recipient.Clear();password.Clear();}
                return true;
            }
            catch{Message("ذخیرهٔ امن تنظیمات امکان‌پذیر نبود. دسترسی حساب ویندوز را بررسی کنید.",true);return false;}
        }
        void CancelPair(){
            if(pairing!=null){pairing.Cancel();pairing=null;}
            link.Text="اتصال با کد موقت";pairCode.Text="";
        }
        async void Pair(object o,EventArgs e){
            if(pairing!=null){CancelPair();pairInfo.Text="اتصال لغو شد.";return;}
            string key=token.Text.Trim();
            if(!GuardSettings.TokenOK(key)){Message("فرمت توکن تلگرام را بررسی کنید.",true);return;}
            if(app.settings.Remote && key==app.settings.Token){
                Message("برای اتصال مجدد، اول کنترل دوطرفه را خاموش و ذخیره کنید.",true);return;
            }
            using(var cancel=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(life.Token)){
                cancel.CancelAfter(120000);pairing=cancel;link.Text="لغو اتصال";
                pairInfo.Text="در حال بررسی ربات…";
                try{
                    string name=await GuardNetwork.Identify(key,cancel.Token);
                    cancel.Token.ThrowIfCancellationRequested();
                    string code="/pair "+GuardAccess.RandomCode();
                    pairCode.Text=code;
                    pairInfo.Text="این دستور را حداکثر تا ۲ دقیقه در چت خصوصی ‎"+name+"‎ بفرستید. کد را به اشتراک نگذارید.";
                    long offset=0,start=GuardNetwork.UnixNow();
                    while(true){
                        var batch=await GuardNetwork.Poll(key,offset,cancel.Token);
                        cancel.Token.ThrowIfCancellationRequested();
                        foreach(var u in batch){
                            offset=u.update_id+1;
                            if(!GuardAccess.Allowed(u.message,0,start,GuardNetwork.UnixNow())||u.message.text.Trim()!=code)continue;
                            owner=u.message.chat.id;linkedToken=key;tg.Checked=true;
                            pairInfo.Text="گفت‌وگوی خصوصی متصل شد. برای اعمال تنظیمات، ذخیره را بزنید.";
                            Message("اتصال تأیید شد. برای فرمان‌های ربات، کنترل دوطرفه را هم روشن کنید.");
                            return;
                        }
                    }
                }catch(Exception ex){
                    if(!IsDisposed&&pairing==cancel)pairInfo.Text=cancel.IsCancellationRequested?"کد منقضی شد. دوباره تلاش کنید.":GuardNetwork.Failure(ex);
                }finally{if(pairing==cancel){pairing=null;link.Text="اتصال با کد موقت";pairCode.Text="";}}
            }
        }
        async void Test(object o,EventArgs e){
            if(sending)return;
            var s=ReadFields();var problem=s.Validate();
            if(problem!=null||(!s.Telegram&&!s.Mail)){Message(problem??"ابتدا روش ارسال را روشن کنید.",true);return;}
            sending=true;Message("در حال آزمایش مسیرهای انتخابی…");
            var ct=life.Token;
            string text="آسترا | پیام آزمایشی نگهبان",result="";
            bool failed=false;
            if(s.Telegram){
                try{await GuardNetwork.Send(s,text,ct);result="تلگرام ✓  ";}
                catch(Exception ex){failed=true;result=GuardNetwork.Failure(ex)+"  ";}
            }
            if(s.Mail&&!ct.IsCancellationRequested){
                try{await GuardNetwork.Email(s,text,ct);result+="ایمیل ✓";}
                catch{failed=true;result+="ارسال ایمیل ناموفق بود.";}
            }
            if(!ct.IsCancellationRequested)Message(result,failed);
            sending=false;
        }
        protected override void Dispose(bool disposing){
            if(disposing&&!IsDisposed){
                refresh.Dispose();life.Cancel();life.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
