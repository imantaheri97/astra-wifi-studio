// SPDX-License-Identifier: MIT
#version 330 compatibility
uniform vec4 scene;      // framebuffer, phase, heat
uniform vec4 tint;       // guarding, exit countdown, offline, alarm
uniform vec4 dynamics;   // front age, kick, small signal ripple, front power
out vec3 radiance;
out float pin;
const float TAU=6.283185307;
uint hash(uint v) {
    v ^= v>>16; v*=0x7feb352du; v^=v>>15; v*=0x846ca68bu; return v^(v>>16);
}
float rand(uint i) {return float(hash(i))*(1.0/4294967296.0);}
float sq(float x) {return x*x;}
float peak(float v) {return sq(sq(.5+.5*v));}

// Only integral azimuthal harmonics, so all strands close at the seam.
float ridge(float a, float t){
    return .54*sin(3.*a+1.24*t+.41*sin(2.*a-t))+.29*cos(5.*a-1.6*t)
          +.13*sin(8.*a+t*2.08)+.052*sin(11.*a-2.6*t);
}
vec3 silk(float z){
    vec3 violet=vec3(.43,.085,1.),blue=vec3(.024,.27,1.);
    return mix(mix(violet,blue,smoothstep(.03,.52,z)),vec3(.02,1.,.88),smoothstep(.42,.94,z));
}
void main(){
    uint id=uint(gl_VertexID);
    vec4 r=vec4(rand(id+721u),rand(id+300001u),rand(id+600013u),rand(id+932005u));
    vec4 n=vec4(rand(id+1252003u),rand(id+1530123u),rand(id+1837137u),rand(id+2137137u))-.5;
    float t=scene.z, heat=scene.w, age=dynamics.x, kick=dynamics.y, ripple=dynamics.z;
    float wide=smoothstep(.30,.56,scene.y/scene.x);
    float scale=min(scene.x/1000.,scene.y/280.);
    float size=1., energy=1.;
    vec3 pos=vec3(0.), pigment=vec3(1.);
    float glitter=peak(sin(t*(1.7+r.w*2.)+TAU*r.z));
    pin=0.;
    if(id<89500u){
        // A ruled surface with material coordinates. Trace 44 continuous
        // meridians, then scatter a skin of droplets over the same field.
        bool wire=id<56320u;
        float seed=float(id/1280u)/43.;
        float u=wire?seed*2.-1.:2.*r.y-1.;
        float a=wire?TAU*float(id%1280u)/1280.:TAU*r.x+t*(.33+.14*r.w);
        float s=abs(u), v=u*(.4+.6*s);
        float wave=ridge(a+.41*v,t-.38*v);
        float turn=cos(2.*a-1.12*t+1.7*v);
        float braid=sin(4.*a+1.6*t+4.4*v);
        float side=cos(a), front=sin(a);
        float spray=wire?0.:sq(r.z)*sq(r.z);
        float breathe=sin(1.38*t);
        float R=141.+6.*breathe+13.*wave+8.*turn+v*(65.+10.*braid)
               +ripple*18.-kick*13.+n.x*spray*50.;
        float y=9.+26.*wave+8.*turn+9.*braid+v*(13.*sin(3.*a-t)+6.)
              -15.*s*s+kick*(10.+25.*sq(side))+spray*n.y*(52.+24.*kick);
        pos=vec3(side*R,y,front*R);
        float strand=peak(cos(8.*u+2.*a+t*1.1));
        float flow=peak(sin(3.*a-2.3*t+u*4.3+wave));
        vec3 cold=silk(.5+.44*sin(2.*a+t*.68+1.67*u)+.18*turn);
        float edge=exp(-sq((u+.42)*7.));
        cold=mix(cold,vec3(.50,.86,1.),edge*.85);
        vec3 fire=mix(vec3(1.,.072,.009),vec3(1.,.61,.12),.36+.44*flow+.2*turn);
        pigment=mix(cold,mix(fire,vec3(1.,.85,.54),edge*.64),heat);
        energy=(.58+.54*flow+.17*turn)*(.31+.69*(1.-s))*(.4+.34*strand+.64*edge);
        if(wire){
            size=1.72+.35*edge;
            energy*=.6+.5*flow+.47*edge;
        }else{
            size=1.55+1.58*r.w+.51*glitter;
            energy*=(.19+.65*glitter+.22*r.w)*(.88-.37*spray);
            pin=glitter;
        }
    }else if(id<178000u){
        // Two counter-flowing silk sheets. Their cross-sections rotate in
        // space so the threads overlap, then resolve into individual lines.
        uint i=id-89500u;
        bool wire=i<56320u;
        float bank=wire?float(i/28160u):step(.5,r.z);
        float s=bank*2.-1.;
        float u=wire?float((i/1280u)%22u)/21.:r.y;
        float v=u*2.-1.;
        float x=wire?(float(i%1280u)/1279.-.5)*1050.:
               1050.*(fract(r.x+s*t*(.023+.026*r.w))-.5);
        float phi=.012*x+.83*t*s-.83+bank*2.4;
        float twist=.009*x-1.01*t+bank*3.1;
        float z=54.*cos(phi+.6*v)+s*48.+47.*v*sin(twist);
        float arc=sin(.016*x-t*.84+.72*v+bank*2.6);
        float y=35.*sin(phi+.7*v)+20.*arc+v*34.*cos(twist+.45*v);
        y+=9.*sin(.024*x+1.11*t+2.7*v)+kick*arc*21.;
        float scatter=wire?0.:4.+86.*sq(r.w);
        pos=vec3(x,y+scatter*n.y-8.,z+n.x*scatter);
        float f=smoothstep(83.,209.,abs(x))*(1.-smoothstep(317.,535.,abs(x)));
        float glint=peak(cos(phi+2.*v-2.4*t));
        vec3 cold=silk(.46+.44*sin(.008*x-.64*t+.92*v+bank*2.02));
        pigment=mix(cold,vec3(1.,.16+.23*glint,.02),heat*.72);
        energy=f*(.142+.20*glint+.064*arc)*(.58+.42*sq(u));
        if(wire)energy*=1.+.82*peak(sin(9.*v+phi-1.6*t));
        size=1.75;
        if(!wire){
            size=1.38+1.88*r.w+glitter;
            energy*=(.19+.89*glitter)*.85;
            pin=glitter;
        }
        // Slowly drifting out-of-focus motes, distributed by depth.
        if(i>82000u){
            float flight=fract(n.z+.5+t*(.06+.09*r.z));
            float arc=sin(flight*3.141593);
            pos=vec3(x*.92+18.*sin(t+r.y*TAU),-115.+flight*235.,n.w*425.);
            size=1.4+1.27*r.y+1.15*glitter;
            energy=arc*arc*(.016+.39*glitter)*(.17+.83*sq(r.w))*(1.-smoothstep(392.,512.,abs(x)));
            pigment=mix(vec3(.37,.74,1.),vec3(1.,.50,.11),heat);
            pin=1.;
            if(r.w>.982){size+=9.*glitter;pin=2.;energy*=2.;}
        }
    }else{
        // A decelerating detached wavefront. Every impact keeps its own
        // launch time and the strands dissolve into a fine spray.
        uint i=id-178000u;
        bool wire=i<32768u;
        float q=age/1.92, path=q*(1.16-.16*q),power=dynamics.w;
        float a=wire?TAU*float(i%2048u)/2048.:TAU*r.x+.19*t;
        float u=wire?float(i/2048u)/15.:r.y;
        float v=u*2.-1.;
        float front=sin(a),side=cos(a);
        float curl=ridge(a+.28*v,t);
        float peakTime=smoothstep(0.,.31,age)*(1.-smoothstep(.38,1.63,age));
        float petals=peak(cos(6.*a-t*1.67+curl*2.));
        float foam=wire?0.:sq(r.z);
        float rad=119.+path*(331.+55.*power)+curl*(13.+21.*path)+v*(18.+39.*path)
                 +6.*sin(a*4.-3.*age+4.*v)+n.x*foam*(27.+80.*path);
        float y=6.+21.*curl+v*14.*sin(4.*a-2.*age+v)+8.*sin(5.*a+t+v*3.)
               +peakTime*power*(9.+27.*sq(side)+24.*petals)-25.*v*v
               +foam*(n.y*50.+peakTime*32.);
        pos=vec3(side*rad,y,front*rad*(1.-.44*path));
        float temp=clamp(.17+.8*q+.26*abs(v)+.15*curl-.2*petals,0.,1.);
        pigment=mix(vec3(1.,.67,.105),vec3(1.,.19,.014),smoothstep(.02,.69,temp));
        pigment=mix(pigment,vec3(1.,.045,.038),smoothstep(.5,1.,temp));
        float envelope=smoothstep(.0,.125,age)*(1.-smoothstep(.65,1.92,age));
        energy=power*envelope*(.36+.38*sq(side)+.4*petals)*(.32+.68*sq(1.-abs(v)));
        size=2.04;
        if(!wire){
            size=1.65+1.6*r.w+.5*glitter;
            energy*=(.18+.31*r.w+.48*glitter)*(1.-.55*foam);
            pin=glitter;
        }
    }
    float tilt=mix(.322,.375,wide)+.019*sin(t*.57);
    float depth=pos.z*sqrt(1.-tilt*tilt)+pos.y*tilt;
    float p=1480./(1480.-depth);
    vec2 xy=vec2(pos.x,(pos.y-pos.z*tilt)*mix(.99,1.13,wide))*p;
    xy.y+=4.+2.*sin(t*.72);
    vec2 norm=xy*scale/scene.xy;
    float fade=(1.-smoothstep(.36,.5,abs(norm.y)))*(1.-smoothstep(.40,.51,abs(norm.x)));
    float diameter=size*p*scale;
    gl_PointSize=max(2.4,diameter);
    float level=max(max(pigment.r,pigment.g),pigment.b);
    float cold=1.-smoothstep(.0,.42,pigment.r-pigment.b);
    float glint=clamp(pigment.r*.93,0.,1.);
    vec3 emerald=vec3(.004+.5*glint,1.,.11+.53*pigment.g+.46*glint);
    vec3 amber=vec3(1.,.34+.42*pigment.g,.012+.18*glint);
    vec3 crimson=vec3(1.,.009+.045*glint,.024+.05*glint);
    float green=tint.x*cold;
    pigment=pigment*max(0.,1.-green-tint.y-tint.z-tint.w)+level*(
        green*emerald+tint.y*amber*(1.+.19*sin(2.55*t))+
        tint.z*vec3(.23,.252,.28)+tint.w*crimson);
    radiance=pigment*energy*fade*(.75+.39*smoothstep(-190.,130.,depth))*sq(diameter/gl_PointSize);
    gl_Position=vec4(norm*2.,0.,1.);
}
