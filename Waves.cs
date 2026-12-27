// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Three-dimensional ripples projected onto a shallow viewing plane.
// Light from nearby particles adds up before tone mapping and bloom.
sealed class Waves : IDisposable {
    const int W=1080,H=380,Q=W/4,N=Q*(H/4);
    readonly float[] light=new float[W*H], halo=new float[N],buffer=new float[N];
    readonly int[] pixels=new int[W*H],palette=new int[4096],violet=new int[4096],dye=new int[W];
    readonly Bitmap frame=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
    const int Steps=1000;
    readonly double[] sn=new double[Steps],cs=new double[Steps];
    readonly float[] jitter=new float[65536];
    readonly double[] starts=new double[4], amplitudes=new double[4];
    int next;
    public void Reset(){Array.Clear(amplitudes,0,amplitudes.Length);}
    public void Launch(double time,double strength){
        starts[next]=time;amplitudes[next]=strength;
        next=(next+1)%starts.Length;
    }
    public Waves(){
        for(int i=0;i<4096;i++)sine[i]=(float)Math.Sin(i*Math.PI*2/4096);
        var rnd=new Random(7);
        for(int i=0;i<jitter.Length;i++)jitter[i]=(float)(rnd.NextDouble()+rnd.NextDouble()+rnd.NextDouble()-1.5);
        for(int i=0;i<Steps;i++){sn[i]=Math.Sin(i*Math.PI*2/Steps);cs[i]=Math.Cos(i*Math.PI*2/Steps);}
    }
    void Dot(double x,double y,double amount){
        int ix=(int)x, iy=(int)y;
        if(ix<1||ix>=W-2||iy<1||iy>=H-2)return;
        int k=iy*W+ix;
        float u=(float)(x-ix),v=(float)(y-iy),a=(float)amount;
        light[k]+=a*(1-u)*(1-v);light[k+1]+=a*u*(1-v);
        light[k+W]+=a*(1-u)*v;light[k+W+1]+=a*u*v;
        halo[(iy>>2)*Q+(ix>>2)]+=a*.0625f;
    }
    void Blur(int radius){
        float scale=1f/(radius*2+1);
        for(int row=0;row<N;row+=Q){
            float sum=0;
            for(int x=-radius;x<Q;x++){
                if(x+radius<Q)sum+=halo[row+x+radius];
                if(x>radius)sum-=halo[row+x-radius-1];
                if(x>=0)buffer[row+x]=sum*scale;
            }
        }
        for(int x=0;x<Q;x++){
            float sum=0;
            for(int y=-radius;y<H/4;y++){
                if(y+radius<H/4)sum+=buffer[(y+radius)*Q+x];
                if(y>radius)sum-=buffer[(y-radius-1)*Q+x];
                if(y>=0)halo[y*Q+x]=sum*scale;
            }
        }
    }
    static int Tone(double x){return (int)(255*(1-Math.Exp(-x)));}
    static int Shade(double r,double g,double b){
        return unchecked((int)0xff000000)|(Math.Min(255,8+Tone(r))<<16)|(Math.Min(255,10+Tone(g))<<8)|Math.Min(255,18+Tone(b));
    }
    public WaveState State {get;set;}
    readonly WaveTint colors=new WaveTint();
    double last;
    void Finish(double heat){
        Blur(2); Blur(4); Blur(3);
        for(int i=0;i<palette.Length;i++){
            double s=i/200.0;
            double r=(1-heat)*(.032*s+.076*s*s)+heat*1.5*s;
            double g=(1-heat)*(.97*s)+heat*(.23*s+.027*s*s);
            double b=(1-heat)*(.99*s)+heat*(.016*s+.006*s*s);
            double green=colors.green*(1-heat),gold=colors.gold*colors.Brightness;
            double original=Math.Max(0,1-green-colors.gold-colors.silver-colors.red);
            r=r*original+s*(green*(.012+.049*s)+gold*1.32+colors.silver*.29+colors.red*1.55);
            g=g*original+s*(green*1.18+gold*.72+colors.silver*.32+colors.red*.044);
            b=b*original+s*(green*(.36+.052*s)+gold*.063+colors.silver*.36+colors.red*.03);
            palette[i]=Shade(r,g,b);
            double cool=original*(1-heat)*s;
            violet[i]=Shade(r+.32*cool,g-.81*cool,b+.32*cool);
        }
        for(int x=0;x<W;x++){
            dye[x]=(int)(127.5+127.5*Sin(.014*x+last*.71));
        }
        for(int y=0;y<H;y++){
            int k=y*W;
            int l=(y>>2)*Q;
            float fade=Math.Min(1f,Math.Min(y,H-1-y)/57f);
            int shift=(int)(58*Sin(.027*y+last*.48));
            for(int x=0;x<W;x++,k++){
                float a=light[k]; int j=l+(x>>2),nx=x<W-4?1:0,ny=y<H-4?Q:0;
                float fx=(x&3)*.25f,fy=(y&3)*.25f;
                float h=(halo[j]*(1-fx)+halo[j+nx]*fx)*(1-fy)+(halo[j+ny]*(1-fx)+halo[j+ny+nx]*fx)*fy;
                float local=x>0&&x<W-1&&y>0&&y<H-1?(light[k-1]+light[k+1]+light[k+W]+light[k-W])*.115f:0;
                int ix=(int)((a+local+1.40f*h)*200*fade);
                if(ix<1){pixels[k]=unchecked((int)0xff080a12);continue;}
                if(ix>4095)ix=4095;
                int a1=palette[ix],b1=violet[ix],offset=x+shift;
                int mix=dye[offset<0?0:offset>=W?W-1:offset];
                int rb=(((a1&0xff00ff)*mix+(b1&0xff00ff)*(256-mix))>>8)&0xff00ff;
                int green=(((a1&0xff00)*mix+(b1&0xff00)*(256-mix))>>8)&0xff00;
                pixels[k]=unchecked((int)0xff000000)|rb|green;
            }
        }
        var bits=frame.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,frame.PixelFormat);
        try{Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);}finally{frame.UnlockBits(bits);}
    }
    // The fallback draws the same two twisted sheets and a closed crest.
    // A small periodic table avoids a transcendental call per thread sample.
    readonly float[] sine=new float[4096];
    double Sin(double phase){
        return sine[(int)(phase*(4096/(Math.PI*2)))&4095];
    }
    void Project(double x,double y,double z,double intensity){
        double p=1480/(1480-z);
        double screenX=x*p;
        if(screenX<-498||screenX>498)return;
        double fade=Math.Min(1,(498-Math.Abs(screenX))*.011);
        Dot(540+1.08*screenX,190-1.31*(y-z*.321)*p,intensity*fade*p);
    }
    public Bitmap Render(double time,double age,double ripple,double strength){
        colors.Step(State,time-last,time);last=time;
        Array.Clear(light,0,light.Length);Array.Clear(halo,0,halo.Length);
        double heat=age<0?0:Math.Min(1,Math.Max(0,(1.83-age)*1.95))*(1-Math.Exp(-age*26));
        double burst=heat*strength*Math.Exp(-age*3.1);
        double flicker=ripple>=0&&ripple<.62?Math.Sin(ripple*5.067)*Math.Exp(-ripple*3):0;
        double t=time;
        int ri=0;
        for(int bank=0;bank<2;bank++){
            double side=2*bank-1;
            for(int i=0;i<1000;i++){
                double x=i-500;
                double amount=Math.Min(1,Math.Max(0,(Math.Abs(x)-87)/126));
                amount*=Math.Min(1,(500-Math.Abs(x))*.010);
                if(amount==0)continue;
                double phase=.012*x+.83*t*side-.83+bank*2.4;
                double turn=.009*x-1.01*t+bank*3.1;
                for(int j=0;j<16;j++){
                    double v=j/7.5-1;
                    double z=54*Sin(phase+.6*v+1.57)+side*48+47*v*Sin(turn);
                    double arc=Sin(.016*x-t*.84+.72*v+bank*2.6);
                    double y=35*Sin(phase+.7*v)+20*arc+v*34*Sin(turn+.45*v+1.57);
                    y+=9*Sin(.024*x+1.11*t+2.7*v)+burst*arc*21-8;
                    double power=amount*(.214+.105*Sin(phase+2*v-2.4*t)+.06*arc);
                    Project(x,y,z,power);
                    if((j&1)==0){
                        double a=jitter[ri++&65535],b=jitter[ri++&65535];
                        Project(x+15*a,y+b*55,z,power*(.6+.58*Sin(2*t+b*7)));
                    }
                }
            }
        }
        for(int i=0;i<Steps;i++){
            double a=i*Math.PI*2/Steps,u=cs[i],v=sn[i];
            double baseR=141+6*Sin(1.38*t)+flicker*18-burst*13;
            for(int j=0;j<33;j++){
                double m=j/16.0-1,s=Math.Abs(m),rib=m*(.4+.6*s);
                double phi=a+.41*rib,at=t-.38*rib;
                double wave=.54*Sin(3*phi+1.24*at+.41*Sin(2*phi-at))+.29*Sin(5*phi-1.6*at+1.57)
                    +.13*Sin(8*phi+2.08*at)+.052*Sin(11*phi-2.6*at);
                double turn=Sin(2*a-1.12*t+1.7*rib+1.57);
                double braid=Sin(4*a+1.6*t+4.4*rib);
                double r=baseR+13*wave+8*turn+rib*(65+10*braid);
                double y=9+26*wave+8*turn+9*braid+rib*(13*Sin(3*a-t)+6)
                    -15*s*s+burst*(10+25*u*u);
                double crest=Math.Max(0,1-Math.Abs(m+.42)*5);
                double glow=(.48+.27*Sin(3*a-2.3*t+m*4.3+wave))*(.36+.64*(1-s)+1.4*crest);
                Project(u*r,y,v*r,glow);
                if(j%3==0){
                    double x=jitter[ri++&65535],z=jitter[ri++&65535];
                    Project(u*r+x*23,y+z*28,v*r,glow*(.48+.45*Sin(x*6+t*3)));
                }
            }
        }
        for(int i=0;i<2300;i++){
            double x=500*Sin(i*82.117+t*.046),y=130*Sin(i*1.387+t*.27);
            Project(x,y,jitter[i]*110,.062+.19*Math.Max(0,Sin(i+t*2.4)));
        }
        // Separate launch slots preserve earlier fronts during quick events.
        for(int slot=0;slot<starts.Length;slot++){
            double elapsed=time-starts[slot], power=amplitudes[slot];
            if(power<=0 || elapsed<0 || elapsed>=1.92)continue;
            double q=elapsed/1.92,path=q*(1.16-.16*q);
            double envelope=power*Math.Min(1,elapsed*7)*Math.Min(1,(1.92-elapsed)*.9);
            double rise=Math.Min(1,elapsed*2.6)*Math.Min(1,(1.92-elapsed)*.82);
            ri=slot*12403;
            for(int i=0;i<Steps;i++){
                double a=i*Math.PI*2/Steps,u=cs[i],v=sn[i];
                double curl=13*Sin(3*a+t*.71)+8*Sin(5*a-t+1.57)+4*Sin(9*a+t);
                double side=u*u*u*u;
                double radius=119+path*(331+55*power)+curl;
                double height=6+curl+rise*power*(9+36*side+curl*.7);
                for(int j=0;j<18;j++){
                    double m=j/8.5-1;
                    double r=radius+m*(18+39*path)+6*Sin(4*a-3*elapsed+4*m);
                    double y=height+m*14*Sin(4*a-2*elapsed+m)+8*Sin(5*a+t+m*3)-25*m*m;
                    double intensity=envelope*(.49+.44*side)*(1-.67*Math.Abs(m));
                    Project(u*r,y,v*r*(1-.44*path),intensity);
                    double z=jitter[ri++&65535],x=jitter[ri++&65535];
                    Project(u*r+x*44,y+z*39+rise*18,v*r*(1-.44*path),intensity*.54);
                }
            }
        }
        Finish(heat);return frame;
    }
    // The points already have subpixel weights and a blur at native resolution.
    // Avoid the slow GDI+ bilinear enlargement path on large displays.
    public static void Draw(Graphics g,Bitmap image,float x,float y,float width,float height){
        if(width<=image.Width){
            g.DrawImage(image,x,y,width,height);return;
        }
        var saved=g.Save();
        try{
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.CompositingMode=CompositingMode.SourceCopy;
            g.DrawImage(image,x,y,width,height);
        }finally{g.Restore(saved);}
    }
    public void Dispose(){frame.Dispose();}
}
