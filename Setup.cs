// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Reflection;
[assembly:AssemblyVersion("1.2.2.0")]
[assembly:AssemblyProduct("Astra Wi-Fi Studio")]
[assembly:AssemblyTitle("Astra Studio Setup")]
class Setup : Form {
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] static extern int MsiQueryProductState(string code);
    const string Current="{A37B59E3-6C7A-47A4-8A93-028C15DB7CAB}";
    static readonly string defaultPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Astra Studio");
    bool busy,done;
    TextBox path=new TextBox();
    Button install=new Button(),browse=new Button(),cancel=new Button();
    ProgressBar bar=new ProgressBar();
    Label title,info,status;
    Label Line(string text,int y,int h,int size,bool bold){
        var l=new Label{Text=text,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),RightToLeft=RightToLeft.Yes,TextAlign=ContentAlignment.MiddleLeft};
        l.SetBounds(24,y,510,h);Controls.Add(l);return l;
    }
    void Btn(Button b,string text,int x,int y,int w){
        b.Text=text;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=Color.FromArgb(228,235,242);
        b.SetBounds(x,y,w,39);Controls.Add(b);
    }
    public Setup(){
        Text="آسترا استودیو  |  نصب";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
        BackColor=Color.White;ForeColor=Color.FromArgb(23,42,68);Font=new Font("Segoe UI",11);
        ClientSize=new Size(560,348);
        title=Line("نصب آسترا استودیو",13,48,19,true);
        info=Line("پوشهٔ نصب را انتخاب کنید. میانبر استودیو روی دسکتاپ و در منوی شروع ساخته می‌شود.",66,61,11,false);
        path.Text=defaultPath;path.SetBounds(136,150,395,34);Controls.Add(path);
        Btn(browse,"انتخاب پوشه",26,144,103);
        browse.Click+=(s,e)=>{
            using(var dlg=new FolderBrowserDialog{Description="پوشهٔ مقصد نصب استودیو را انتخاب کنید",SelectedPath=Directory.Exists(path.Text)?path.Text:Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}){
                if(dlg.ShowDialog()==DialogResult.OK)path.Text=ProtectDesktop(dlg.SelectedPath);
            }
        };
        status=Line("مسیر نصب را می‌توانید تایپ کنید یا با دکمهٔ انتخاب پوشه تغییر دهید.",189,42,10,false);
        bar.SetBounds(26,235,505,12);Controls.Add(bar);
        Btn(install,"نصب",379,280,152);install.BackColor=Color.FromArgb(19,86,151);install.ForeColor=Color.White;
        Btn(cancel,"انصراف",260,280,110);
        cancel.Click+=(s,e)=>Close();
        install.Click+=async(s,e)=>{
            if(done){Process.Start(Path.Combine(path.Text,"Astra-Studio.exe"));Close();return;}
            await RunSetup();
        };
        CancelButton=cancel;
        FormClosing+=(s,e)=>e.Cancel=busy;
    }
    static string ProtectDesktop(string dir){
        foreach(var special in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory})
            if(String.Equals(dir,Environment.GetFolderPath(special),StringComparison.OrdinalIgnoreCase))
                return Path.Combine(dir,"Astra Studio");
        return dir;
    }
    static string ValidateDestination(string input){
        string raw=input.Trim();
        if(raw.Length<3 || raw[1]!=':' || raw[2]!='\\'||raw.IndexOfAny(new[]{'"','*','?','\r','\n'})>=0)
            throw new Exception("مسیر کامل یک پوشهٔ محلی را وارد کنید.");
        string dir=Path.GetFullPath(raw).TrimEnd('\\');
        dir=ProtectDesktop(dir);
        if(dir.Length<4||dir.Length>220||File.Exists(dir))throw new Exception("یک پوشهٔ معتبر با مسیر کوتاه‌تر انتخاب کنید.");
        if(Directory.Exists(dir)){
            foreach(string name in new[]{"Astra.exe","Astra-Studio.exe","Uninstall.exe","Guide.txt","OFL.txt","LICENSE.txt"})
                if(File.Exists(Path.Combine(dir,name)))throw new Exception("فایلی با نام مشابه وجود دارد. پوشهٔ دیگری انتخاب کنید.");
        }
        return dir;
    }
    async Task RunSetup(){
        busy=true;browse.Enabled=cancel.Enabled=install.Enabled=path.Enabled=false;
        string folder=Path.Combine(Path.GetTempPath(),"Astra-Studio-"+Guid.NewGuid().ToString("N"));
        string msi=Path.Combine(folder,"Astra.msi");
        try{
            if(MsiQueryProductState(Current)==5)throw new Exception("استودیو قبلاً نصب شده است. برای تغییر مسیر ابتدا آن را از تنظیمات ویندوز حذف کنید.");
            string dest=ValidateDestination(path.Text);
            if(!String.Equals(path.Text.Trim(),dest,StringComparison.OrdinalIgnoreCase)){
                path.Text=dest;status.Text="مسیر نهایی را بررسی کنید و دوباره دکمهٔ نصب را بزنید.";return;
            }
            path.Text=dest;
            title.Text="در حال نصب آسترا استودیو";
            info.Text="لطفاً تا پایان نصب این پنجره را باز نگه دارید.";
            bar.Value=10;status.Text="آماده‌سازی فایل‌های نصب";
            await Task.Run(()=>{
                Directory.CreateDirectory(folder);
                using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Astra.msi"))
                using(var output=new FileStream(msi,FileMode.CreateNew,FileAccess.Write))src.CopyTo(output);
            });
            bar.Value=35;status.Text="نصب فایل‌ها و ساخت میانبرها در ویندوز";
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),
                "/i \""+msi+"\" /qn /norestart INSTALLDIR=\""+dest+"\""){UseShellExecute=false,CreateNoWindow=true};
            int result=await Task.Run(()=>{using(var proc=Process.Start(start)){proc.WaitForExit();return proc.ExitCode;}});
            if(result!=0&&result!=3010)throw new Exception("نصب انجام نشد. دسترسی نوشتن در پوشه و بسته بودن آسترا را بررسی کنید. کد "+result);
            bar.Value=85;status.Text="بررسی فایل‌های نصب‌شده";await Task.Yield();
            foreach(string name in new[]{"Astra-Studio.exe","Uninstall.exe","Guide.txt","OFL.txt","LICENSE.txt"})
                if(!File.Exists(Path.Combine(dest,name)))throw new Exception("فایل‌های نصب‌شده در مسیر انتخابی پیدا نشدند.");
            bar.Value=100;done=true;
            title.Text="آسترا استودیو نصب شد";
            info.Text=result==3010?"برای تکمیل نصب، ویندوز را دوباره راه‌اندازی کنید.":"از منوی شروع یا میانبر دسکتاپ هم می‌توانید آسترا را اجرا کنید.";
            status.Text="برای حذف برنامه، فایل Uninstall.exe را در همین پوشه اجرا کنید.";
            install.Text="اجرای استودیو";cancel.Text="پایان";browse.Visible=false;
        }catch(Exception ex){
            title.Text="نصب کامل نشد";info.Text=ex.Message;status.Text="مسیر را بررسی کنید و دوباره تلاش کنید.";bar.Value=0;
        }finally{
            busy=false;install.Enabled=cancel.Enabled=true;path.Enabled=browse.Enabled=!done;
            try{if(File.Exists(msi))File.Delete(msi);if(Directory.Exists(folder))Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    [STAThread]static void Main(string[] args){
        Application.EnableVisualStyles();
        Application.Run(new Setup());
    }
}
