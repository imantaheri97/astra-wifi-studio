// SPDX-License-Identifier: MIT
#version 330 compatibility
in vec3 radiance;
in float pin;
out vec4 color;
void main(){
    vec2 uv=gl_PointCoord*2.-1.;
    float r=dot(uv,uv);
    float s=max(0.,1.-r);
    float falloff=s*s*(1.+pin*1.3);
    if(pin>1.5){
        float crosshair=exp(-116.*min(uv.x*uv.x,uv.y*uv.y));
        falloff=s*s*(exp(-10.*r)*1.7+.51*crosshair);
    }
    color=vec4(radiance*falloff,1.);
}
