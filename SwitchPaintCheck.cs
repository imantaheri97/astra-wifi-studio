// SPDX-License-Identifier: MIT
// Offline Windows Forms regression check for the Guardian switch controls.
// No Form.Show, Application.Run, InitGuard, radio, or messaging calls.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

class SwitchPaintCheck {
    const BindingFlags ObjectFlags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
    static int mismatched, mismatchedPairs, pairs, keyboard, click;
    static void Call(Control c,string name,object argument) {
        c.GetType().GetMethod(name,ObjectFlags).Invoke(c,new object[]{argument});
    }
    static Bitmap Draw(CheckBox box,Color dirty,bool background) {
        var image=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(image)) {
            g.Clear(dirty);
            var args=new PaintEventArgs(g,box.ClientRectangle);
            if(background)Call(box,"OnPaintBackground",args);
            Call(box,"OnPaint",args);
        }
        return image;
    }
    static void CheckBoxPaint(CheckBox box,bool normalPaint){
        using(var a=Draw(box,box.Parent.BackColor,normalPaint))
        using(var b=Draw(box,Color.Magenta,normalPaint)) {
            int different=0;
            for(int y=0;y<a.Height;y++)
                for(int x=0;x<a.Width;x++)
                    if(a.GetPixel(x,y)!=b.GetPixel(x,y))different++;
            pairs++;
            if(different!=0)mismatchedPairs++;
            mismatched+=different;
        }
    }
    [STAThread] static int Main(string[] args) {
        try {
            Application.EnableVisualStyles();
            var app=Assembly.LoadFrom(args[0]).GetType("Astra",true);
            app.GetMethod("Assets",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
            var panel=app.GetNestedType("GuardPanel",BindingFlags.NonPublic);
            using(var owner=(Form)Activator.CreateInstance(app))
            using(var dialog=(Form)Activator.CreateInstance(panel,owner)) {
                var pages=(Panel[])panel.GetField("pages",ObjectFlags).GetValue(dialog);
                var boxes=pages.SelectMany(p=>p.Controls.OfType<CheckBox>()).ToArray();
                if(boxes.Length!=9)throw new Exception("Expected nine switches");
                foreach(bool normalPaint in new[]{true,false}){
                    mismatched=mismatchedPairs=pairs=0;
                    foreach(var p in new[]{0,1,2,3,1,3,0,2}) {
                        panel.GetMethod("Tab",ObjectFlags).Invoke(dialog,new object[]{p});
                        foreach(var box in pages[p].Controls.OfType<CheckBox>()) {
                            bool initial=box.Checked;
                            CheckBoxPaint(box,normalPaint);
                            Call(box,"OnClick",EventArgs.Empty);
                            if(box.Checked==initial)throw new Exception("Click did not toggle");
                            click++;
                            CheckBoxPaint(box,normalPaint);
                            Call(box,"OnKeyDown",new KeyEventArgs(Keys.Space));
                            Call(box,"OnKeyUp",new KeyEventArgs(Keys.Space));
                            if(box.Checked==initial) keyboard++;
                            box.Checked=initial;
                        }
                    }
                    Console.WriteLine("{0}: {1}/{2} draws depend on previous pixels ({3} changed pixels)",
                        normalPaint?"background + paint":"paint only",mismatchedPairs,pairs,mismatched);
                    if(mismatched!=0) Environment.ExitCode=1;
                }
                Console.WriteLine("All 9 switches, 4 tabs. Toggles: {0} click, {1} keyboard",click,keyboard);
                if(click!=36||keyboard!=36)Environment.ExitCode=2;
                return Environment.ExitCode;
            }
        }catch(Exception e){Console.WriteLine(e);return 3;}
    }
}
