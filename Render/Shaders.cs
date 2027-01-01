namespace SurfGame.Render;

/// <summary>Each visual upgrade is a uniform switch (uWater, uFoam, ...). 0 draws the plain look.</summary>
static class Shaders
{
    internal const string Common = """
    uniform vec3 uCam, uSun, uKey; uniform float uTime, uCurl, uFlow;
    uniform int uSky, uLight, uFoam, uWater, uDusk, uAir, uWarm, uRim, uThru, uCloud;
    uniform sampler2D uNoise; uniform sampler2DShadow uShadowMap; uniform mat4 uShadowVP;
    #define SUN uKey
    float sat(float x){ return clamp(x,0.,1.); }
    // Sunset sky, coloured by height and by angle to the sun.
    vec3 dusk(vec3 d){
        float h=max(d.y,0.), ang=sqrt(max(2.-2.*dot(d,uSun),0.));
        float side=.5+.5*dot(d.xz,uSun.xz)/max(length(d.xz)*length(uSun.xz),1e-4);
        vec3 c=mix(vec3(.008,.045,.200),vec3(.060,.250,.480),exp(-h*3.2));
        vec3 low=mix(vec3(.42,.38,.38),vec3(1.04,.56,.19),side*side);
        c=mix(c,low,exp(-h*mix(11.,8.,side)));
        return c+vec3(1.,.56,.20)*(.30*exp(-ang*4.6)+.90*exp(-ang*11.))+vec3(1.,.80,.48)*2.2*exp(-ang*36.);
    }
    // Cool light from the sky above and the water below, with a little gold from the sunny side.
    vec3 cool(vec3 n){
        vec3 c=mix(vec3(.022,.105,.175),vec3(.165,.325,.690),n.y*.5+.5);
        return c+vec3(.50,.25,.08)*pow(sat(dot(n,normalize(vec3(uSun.x,.12,uSun.z)))),2.)*.55;
    }
    // Distant back-lit rock: the land behind shades its steep grooves, so only tops catch the sun.
    float shaded(vec3 N,vec3 V,float dist){
        return mix(1.,smoothstep(.25,.65,N.y),smoothstep(.1,-.4,dot(V,uSun))*smoothstep(25.,90.,dist));
    }
    // Thin warm edge where a back-lit body turns away from the viewer.
    vec3 rimLight(vec3 N,vec3 V,float sh){
        if(uRim==0) return vec3(0.);
        float b=dot(uSun,V), edge=pow(1.-sat(dot(N,V)),4.6);
        float side=sat(.50+.95*dot(N,uSun-V*b));
        return vec3(1.,.60,.26)*8.5*edge*side*smoothstep(.55,-.45,b)*(.45+.55*sh);
    }
    vec3 sky(vec3 d){
        if(uDusk==1) return dusk(d);
        if(uSky==0) return vec3(.30,.55,.80);
        float h=max(d.y,0.), s=max(dot(d,uSun),0.);
        vec3 c=mix(vec3(.62,.60,.60),vec3(.10,.25,.55),1.-exp(-h*3.6));
        c=mix(c,vec3(1.15,.68,.36),exp(-h*7.)*(.25+.75*pow(s,3.)));
        c+=vec3(1.,.62,.30)*(.30*pow(s,8.)+.9*pow(s,90.));
        return c;
    }
    // Cloud cover at a point of the ceiling. The mip level comes from the height above the horizon, not from
    // neighbouring pixels, so it stays right inside branches. k is texels per pixel for a frequency of one.
    float cloudNoise(vec2 p,float k){ return textureLod(uNoise,p,max(log2(k),0.)).z; }
    float body(vec2 p,float k){
        float big=cloudNoise(p*.62+.17,k*.62), n=cloudNoise(p*1.35,k*1.35)*.54+cloudNoise(p*3.9+.3,k*3.9)*.28+cloudNoise(p*10.3+.6,k*10.3)*.13+cloudNoise(p*25.,k*25.)*.05;
        return smoothstep(.55,.73,n+(big-.5)*.62);
    }
    // One layer of cloud on a flat ceiling. Light is dimmed by the cloud between each point and the sun;
    // thin edges pass it on, so they glow when the sun is close behind them.
    vec3 clouds(vec3 c,vec3 d,float s,float soft){
        if(d.y<.06) return c;
        float k=soft*.028/((d.y+.14)*(d.y+.14));
        vec2 p=d.xz/(d.y+.14)*.060, toSun=uSun.xz/(uSun.y+.14)*.060-p; p+=uTime*vec2(.0008,.0003);
        float thick=body(p,k); if(thick<=0.) return c;
        vec2 stepTo=toSun/max(length(toSun),.02)*.011;
        float shade=body(p+stepTo,k)+body(p+stepTo*2.3,k)*.9+body(p+stepTo*4.2,k)*.7;
        float reach=exp(-shade*2.7), cover=1.-exp(-thick*7.), ang=sqrt(max(2.-2.*s,0.));
        float near=exp(-ang*2.1), halo=exp(-ang*3.6);
        vec3 gold=uWarm==1||uDusk==1?vec3(1.,.64,.32):vec3(1.,.90,.78);
        vec3 dark=mix(vec3(.085,.125,.245),vec3(.150,.120,.165),near);
        vec3 lit=dark+gold*reach*(.30+.22*near);
        float edge=exp(-thick*6.5);                        // peaks where the cloud is thin
        lit+=vec3(1.,.72,.40)*edge*(4.2*halo+.45*near);
        return mix(c,lit,cover*smoothstep(.06,.21,d.y)*.95);
    }
    // Sunlight that has crossed the water, in metres. Red is absorbed fastest, then blue, then green.
    vec3 throughWater(float metres,vec3 N,vec3 V){
        vec3 left=exp(-vec3(.40,.080,.093)*(max(metres,0.)+1.5));
        float against=max(dot(-V,uSun),0.);
        float aim=.10+.55*against*against+.75*pow(against,8.);      // water scatters light mostly forwards
        float behind=smoothstep(.45,-.25,dot(N,uSun));               // strongest with the sun behind the wave
        vec3 light=mix(vec3(dot(SUN,vec3(.2126,.7152,.0722))),SUN,.22)*vec3(.9,.97,1.22); // the sky adds some blue
        return light*left*aim*(.25+.75*behind)*.42;
    }
    vec3 haze(vec3 c, vec3 p){
        if(uAir==1){ // fade into exactly the sky that lies behind this point
            vec3 a=p-uCam; float l=length(a); if(l<30.) return c; a/=l; a.y=max(a.y,.002);
            a=normalize(a); vec3 behind=sky(a);
            // Far peaks take the blurred colour of the clouds behind them, a little darker so they stay in front.
            if(uCloud==1&&l>600.) behind=mix(behind,clouds(behind,a,max(dot(a,uSun),0.),40.)*.86,smoothstep(600.,1100.,l)*smoothstep(.0,.09,a.y));
            return mix(c, behind, 1.-exp(-max(l-30.,0.)*.00115));
        }
        if(uSky==0) return c;
        vec3 v=p-uCam; float d=length(v); if(d<25.) return c; v/=d; v.y=max(v.y,.015);
        return mix(c, sky(normalize(v)), 1.-exp(-max(d-25.,0.)*.00042));
    }
    float shadow(vec3 p){
        if(uLight==0) return 1.;
        vec3 q=(uShadowVP*vec4(p,1.)).xyz*.5+.5;
        if(any(lessThan(q,vec3(0.)))||any(greaterThan(q,vec3(1.)))) return 1.;
        float s=0.; for(int i=-1;i<2;i++) for(int j=-1;j<2;j++) s+=texture(uShadowMap,vec3(q.xy+vec2(i,j)/2048.*1.3,q.z-.0012));
        return s/9.;
    }
    float whitewater(float rel, float z, float n){
        float broken=smoothstep(1.5,-3.,rel+n*2.5);
        float front=mix(2.,8.5,smoothstep(0.,-12.,rel));
        return broken*smoothstep(front+1.2,front-1.2,z+n*2.)*smoothstep(-7.,-1.,z);
    }
    """;

    public const string WaterVs = Common + """
    layout(location=0) in vec3 aPos; layout(location=1) in vec3 aNrm; layout(location=2) in float aLip; layout(location=3) in float aThick;
    uniform mat4 uVP; out vec3 vP, vN; out float vRel, vLip, vThick;
    void main(){
        vec3 p=aPos; vRel=p.x; vLip=aLip; vThick=aThick; vN=aNrm; p.x+=uCurl;
        vec2 w=vec2(p.x,p.z+uFlow*uTime);
        if(aLip<0. && uFoam==1){
            float n=textureLod(uNoise,w*.045+vec2(0.,uTime*.15),1.).z, m=textureLod(uNoise,w*.13-uTime*.12,1.).z;
            p+=aNrm*whitewater(aPos.x,aPos.z,n-.5)*(1.5*n+.9*m-.55);
        }
        vP=p; gl_Position=uVP*vec4(p,1.);
    }
    """;

    public const string WaterFs = Common + """
    in vec3 vP, vN; in float vRel, vLip, vThick; out vec4 o; uniform int uShape;
    void main(){
        vec3 V=normalize(uCam-vP), N=normalize(vN); float dist=length(uCam-vP);
        bool pile=vLip>1.5, lip=vLip>=0. && !pile;
        if((lip||pile) && dot(N,V)<0.) N=-N;
        vec2 w=vec2(vP.x, vP.z+uFlow*uTime);
        if(lip) w=vec2(vP.x*2.6, vLip*3.2-uTime*3.4);
        float h=sat(vP.y/4.5), z=vP.z;
        float broken=smoothstep(1.,-2.,vRel);
        float sh=shadow(vP+N*.04), ndl=dot(N,uSun);
        vec3 col;
        if(uWater==0){
            col=vec3(.03,.24,.42)*(.55+.6*sat(dot(N,normalize(vec3(.15,.62,.78)))));
            if(uShape==1){ // flat tints, lit from above so the curve of the face reads
                float edge=texture(uNoise,w*.03).z*.10;
                vec3 tint=h+edge<.20?vec3(.020,.17,.31):h+edge<.62?vec3(.025,.25,.40):vec3(.045,.36,.48);
                col=tint*(.28+.92*sat(dot(N,normalize(vec3(.30,.90,-.18)))));
            }
            if(lip) col=mix(vec3(.05,.33,.47),vec3(.13,.47,.56),step(.30,vLip))*(.62+.5*sat(dot(N,normalize(vec3(.15,.62,.78)))));
            col*=mix(.55,1.,sh); if(uWarm==1) col*=cool(N)*1.9+SUN*.20*sat(ndl)*sh;
        } else {
            float face=smoothstep(.05,.5,length(N.xz));
            vec2 g=(texture(uNoise,w*.018+uTime*.004).xy)*.55
                  +(texture(uNoise,w*.071-uTime*vec2(.011,.017)).xy)*.40
                  +(texture(uNoise,w*vec2(.31,.23)+uTime*vec2(.03,-.02)).xy)*.22;
            vec2 st=texture(uNoise,vec2(w.x*.24,w.y*.028)).xy;
            g=mix(g,g*.45+vec2(st.x*.38,0.),face);
            g*=mix(.42,.16,sat(dist/400.));
            vec3 T=normalize(vec3(1.,-N.x/max(N.y,.2),0.)), B=normalize(cross(T,N));
            vec3 n=normalize(N-T*g.x-B*g.y);
            float nv=max(dot(n,V),.02);
            float F=.02+.98*pow(1.-nv,5.); F*=mix(1.,.62,sat(dist/250.));
            vec3 R=reflect(-V,n); R.y=abs(R.y);
            vec3 refl=sky(normalize(R));
            float back=pow(max(dot(-V,uSun),0.),2.);
            vec3 body=mix(vec3(.004,.050,.075),vec3(.008,.135,.150),sat(.25+nv*.5+h*.3));
            float thin=lip?1.:pow(h,2.2)*smoothstep(-1.5,.6,z);
            float glow=thin*(.16+.85*back)*mix(.45,1.,sh);
            body+=vec3(.018,.30,.225)*glow*(1.+1.6*g.x);
            body+=vec3(.10,.32,.12)*pow(thin,3.)*back*.8*sh;
            if(uThru==1) body=vec3(.002,.026,.033)+throughWater(lip?mix(3.2,.2,sqrt(vLip)):vThick,N,V)*mix(.35,1.,sh);
            col=mix(body,refl,F);
            vec3 H=normalize(V+uSun);
            float gl=pow(max(dot(n,H),0.),mix(420.,120.,sat(dist/300.)));
            col+=SUN*gl*mix(5.,1.6,sat(dist/300.))*sh;
        }
        if(uFoam==0 && uShape==1){
            float jag=texture(uNoise,w*.06).z-.5;
            float white=pile||(lip&&vLip>.80)?1.:lip?0.:step(vRel+jag*7.,-2.5)*step(-8.+jag*9.,z)*step(z,3.);
            col=mix(col,vec3(.80,.87,.90)*(.50+.55*sat(dot(N,normalize(vec3(.15,.62,.78)))))*mix(.7,1.,sh),white);
        }
        else if(uFoam==0) col=mix(col,vec3(.62,.72,.78),broken*(lip?.7:.75*smoothstep(9.,4.,z)*smoothstep(-9.,-2.,z)));
        else {
            float n1=texture(uNoise,w*.045+vec2(0.,uTime*.15)).z, n2=texture(uNoise,w*.19).z, n3=texture(uNoise,w*.55+uTime*.05).z;
            float web=texture(uNoise,w*.085+(n2-.5)*.08).w, web2=texture(uNoise,w*.23+(n1-.5)*.1).w;
            float tex=sat(.42*n2+.33*n3+.35*web2);
            float d;
            if(pile) d=1.25;
            else if(lip) d=.10+.80*smoothstep(.35,1.,vLip)*smoothstep(8.,2.,vRel)+smoothstep(-2.,-7.,vRel)*.6;
            else {
                float ww=whitewater(vRel,z,n1-.5);
                float wake=smoothstep(3.,-5.,vRel)*(z>0.?smoothstep(20.,5.,z):exp(z/55.));
                float crest=smoothstep(16.,1.,vRel)*exp(-pow((z-.15+(n1-.5)*1.2)/.75,2.));
                float faceWeb=smoothstep(26.,4.,vRel)*smoothstep(8.,2.,z)*smoothstep(-1.,1.,z);
                d=max(ww*1.15,max(crest*.85,max(wake*pow(web,1.6)*.95,faceWeb*pow(web,3.)*.62)));
                d=max(d,.42*pow(web,4.)*smoothstep(.5,.75,n1)*smoothstep(300.,20.,dist));
            }
            float f=smoothstep(1.-d,1.-d+.34,tex+.12*d);
            float relief=pile?.85+.4*(n3-.5)+.3*(n2-.5):lip?.95+.45*(n3-.5):.72+.55*(n3-.5)+.7*(n2-.5);
            vec3 fc=vec3(.80,.86,.90)*((uWarm==1?cool(N):vec3(.40,.50,.60)*(.55+.45*N.y))+SUN*.24*(.35+.65*sat(ndl+.35))*mix(.45,1.,sh))*relief;
            fc+=vec3(.05,.22,.18)*(1.-f)*.5; if(lip) fc+=vec3(.16,.30,.28)*mix(.5,1.,sh);
            col=mix(col,fc,f*.97);
        }
        o=vec4(haze(col,vP),1.);
    }
    """;

    public const string SolidVs = Common + """
    layout(location=0) in vec3 aPos; layout(location=1) in vec3 aNrm; layout(location=2) in vec3 aCol;
    layout(location=3) in vec4 aBone; layout(location=4) in vec4 aWeight; layout(location=5) in vec3 aSuit; uniform int uSuit;
    uniform mat4 uVP, uModel; uniform mat4 uBones[15]; uniform int uCapsule; uniform vec3 uA,uB; uniform float uR1;
    out vec3 vP,vN,vC,vL,vLN,vSuit;
    void main(){
        vec3 p,n;
        if(uCapsule==1){
            vec3 d=normalize(uB-uA), s=normalize(abs(d.y)<.95?cross(d,vec3(0,1,0)):cross(d,vec3(1,0,0))), t=cross(s,d);
            n=s*aPos.x+d*aPos.y+t*aPos.z;
            p=mix(uA,uB,aNrm.x)+n*uR1;
        } else if(uCapsule==2){
            mat4 m=uBones[int(aBone.x)]*aWeight.x+uBones[int(aBone.y)]*aWeight.y+uBones[int(aBone.z)]*aWeight.z+uBones[int(aBone.w)]*aWeight.w;
            p=(m*vec4(aPos,1.)).xyz; n=normalize(mat3(m)*aNrm);
        } else { p=(uModel*vec4(aPos,1.)).xyz; n=normalize(mat3(uModel)*aNrm); }
        if(uSuit==1) p+=n*.0045*smoothstep(0.,.004,aSuit.x); // neoprene thickness
        vP=p; vN=n; vC=aCol; vL=aPos; vLN=aNrm; vSuit=aSuit; gl_Position=uVP*vec4(p,1.);
    }
    """;

    public const string SolidFs = Common + """
    in vec3 vP,vN,vC,vL; out vec4 o; uniform vec3 uTint; uniform float uGloss; uniform int uDepth;
    void main(){
        if(uDepth==1){ o=vec4(1.); return; }
        vec3 N=normalize(vN), V=normalize(uCam-vP), c=vC*uTint;
        if(dot(N,V)<0.) N=-N;
        float ndl=dot(N,uSun);
        vec3 r;
        if(uLight==0&&uWarm==0) r=c*(.55+.75*sat(dot(N,normalize(vec3(.2,.8,.6)))));
        else {
            float sh=shadow(vP+N*.02)*shaded(N,V,length(uCam-vP));
            vec3 amb=mix(vec3(.10,.24,.26),vec3(.42,.52,.68),N.y*.5+.5); if(uWarm==1) amb=cool(N);
            r=c*(amb*1.05+SUN*.62*sat(ndl)*sh);
            float rim=pow(1.-sat(dot(N,V)),3.);
            r+=vec3(1.5,.95,.55)*rim*sat(ndl+.45)*(.25+.75*sh)*.55*(uGloss>0.&&uRim==0?1.:0.);
        }
        if(uGloss>0. && (uLight==1||uWarm==1)){
            vec3 H=normalize(V+uSun);
            float F=.03+.6*pow(1.-sat(dot(N,V)),5.);
            r+=uGloss*(SUN*pow(sat(dot(N,H)),70.)*.9+sky(reflect(-V,N))*F*.6);
        }
        r+=rimLight(N,V,shadow(vP+N*.02));
        o=vec4(haze(r,vP),1.);
    }
    """;

    public const string QuadVs = """
    out vec2 vUv; void main(){ vUv=vec2((gl_VertexID<<1)&2,gl_VertexID&2); gl_Position=vec4(vUv*2.-1.,.99999,1.); }
    """;

    public const string SkyFs = Common + """
    in vec2 vUv; out vec4 o; uniform vec3 uF,uR,uU;
    float fbm(vec2 p){ return texture(uNoise,p).z*.55+texture(uNoise,p*2.7+.3).z*.28+texture(uNoise,p*7.1).z*.17; }
    void main(){
        vec2 q=vUv*2.-1.; vec3 d=normalize(uF+uR*q.x+uU*q.y); vec3 c=sky(d);
        float s=max(dot(d,uSun),0.);
        if(uDusk==1&&uSky==0) c+=SUN*8.*smoothstep(.99955,.9998,s);
        if(uSky==1){
            c+=SUN*8.*smoothstep(.99955,.9998,s);
            if(d.y>.01&&uCloud==0){
                vec2 p=d.xz/(d.y+.12)*.085+uTime*.0009;
                float n=fbm(p), n2=fbm(p+uSun.xz*.012);
                float m=smoothstep(.50,.72,n)*smoothstep(.01,.12,d.y);
                float lit=sat(.55+(n-n2)*5.);
                vec3 cl=mix(vec3(.42,.42,.52),vec3(1.25,.98,.78),lit)+vec3(1.3,.75,.4)*pow(s,10.)*(1.-m*.7);
                if(uDusk==1){
                    float near=exp(-sqrt(2.-2.*min(s,1.))*1.5);
                    cl=mix(vec3(.11,.17,.31),mix(vec3(.46,.40,.42),vec3(1.55,.84,.38),near),lit)+vec3(1.3,.66,.24)*pow(s,10.)*(1.-m*.7);
                }
                c=mix(c,cl,m*.82);
                float ci=smoothstep(.46,.8,fbm(vec2(p.x*.35+.2,p.y*1.5)));
                c=mix(c,uDusk==1?c*1.25+vec3(.30,.15,.07):vec3(1.1,.9,.8),ci*.28*smoothstep(.05,.3,d.y));
            }
        }
        if(uCloud==1) c=clouds(c,d,s,1.);
        o=vec4(c,1.);
    }
    """;

    public const string SprayVs = """
    layout(location=0) in vec4 aPos; layout(location=1) in vec4 aVel;
    uniform mat4 uVP; uniform vec3 uRight,uUp; out vec2 vQ; out float vA; out vec3 vP; out float vS;
    void main(){
        vQ=vec2(gl_VertexID&1,gl_VertexID>>1)*2.-1.;
        vec2 v=vec2(dot(aVel.xyz,uRight),dot(aVel.xyz,uUp)); float l=length(v);
        vec2 d=l>.01?v/l:vec2(0,1); float st=1.+min(l*.10,1.3);
        vec2 q=d*vQ.y*st+vec2(d.y,-d.x)*vQ.x;
        vP=aPos.xyz+(uRight*q.x+uUp*q.y)*aPos.w; vA=aVel.w; vS=aPos.w; gl_Position=uVP*vec4(vP,1.);
    }
    """;
    public const string SprayFs = Common + """
    in vec2 vQ; in float vA,vS; in vec3 vP; out vec4 o;
    void main(){
        float r=dot(vQ,vQ); if(r>1.) discard;
        float n=texture(uNoise,vQ*.11+vP.xy*.04).z;
        float a=vA*pow(1.-r,1.4)*mix(1.,smoothstep(.28,.7,n)*1.3,sat(vS*4.));
        float s=pow(max(dot(normalize(vP-uCam),uSun),0.),5.);
        vec3 c=uWarm==1?vec3(.26,.37,.54)+SUN*(.08+.45*s):vec3(.62,.70,.76)+SUN*(.07+.42*s);
        o=vec4(c,a);
    }
    """;

    public const string WakeVs = Common + """
    layout(location=0) in vec3 aPos; layout(location=1) in vec3 aUv; uniform mat4 uVP; out vec3 vU,vP;
    void main(){ vU=aUv; vP=aPos; gl_Position=uVP*vec4(aPos,1.); }
    """;
    public const string WakeFs = Common + """
    in vec3 vU,vP; out vec4 o;
    void main(){
        float age=vU.y, e=abs(vU.x); vec2 w=vec2(vP.x,vP.z+uFlow*uTime);
        float n=texture(uNoise,w*.33).z*.55+texture(uNoise,w*.9).z*.3+texture(uNoise,w*.21).w*.3;
        float d=vU.z*exp(-age*.75)*(smoothstep(1.,.75,e)*(.45+.55*smoothstep(.2,.8,e)))+exp(-age*5.)*.4*(1.-e);
        float a=smoothstep(1.-d,1.3-d,n+.18);
        o=vec4(haze(uWarm==1?vec3(.85)*(cool(vec3(0,1,0))+SUN*.62*uSun.y*shadow(vP)):vec3(.68,.76,.80),vP),a*.9);
    }
    """;

    public const string BloomFs = """
    in vec2 vUv; out vec4 o; uniform sampler2D uTex; uniform int uMode; uniform vec2 uPx;
    void main(){
        vec3 c=vec3(0.);
        if(uMode<2){ for(int i=0;i<4;i++) c+=texture(uTex,vUv+uPx*(vec2(i&1,i>>1)*2.-1.)).rgb*.25;
            if(uMode==0){ c=min(c,vec3(12.)); float l=max(c.r,max(c.g,c.b)); c*=smoothstep(.95,2.2,l); } }
        else { for(int x=-1;x<2;x++) for(int y=-1;y<2;y++) c+=texture(uTex,vUv+uPx*vec2(x,y)*1.2).rgb*(2.-abs(float(x)))*(2.-abs(float(y)))/16.; }
        o=vec4(c,1.);
    }
    """;
    public const string FinalFs = """
    in vec2 vUv; out vec4 o; uniform sampler2D uTex,uBloom; uniform int uPost; uniform float uTime;
    vec3 aces(vec3 x){ return clamp((x*(2.51*x+.03))/(x*(2.43*x+.59)+.14),0.,1.); }
    void main(){
        vec3 c=texture(uTex,vUv).rgb;
        if(uPost==1){
            c+=texture(uBloom,vUv).rgb*.16;
            vec2 q=vUv-.5; c*=1.-dot(q,q)*.55;
            c=aces(c*1.02);
            float l=dot(c,vec3(.2126,.7152,.0722));
            c=mix(vec3(l),c,1.14);
            c=mix(c*vec3(.95,1.01,1.05),c*vec3(1.04,1.,.95),smoothstep(.1,.75,l));
        }
        c=pow(clamp(c,0.,1.),vec3(1./2.2));
        if(uPost==1) c+=(fract(sin(dot(gl_FragCoord.xy+fract(uTime)*61.,vec2(12.9898,78.233)))*43758.5)-.5)*.012;
        o=vec4(c,1.);
    }
    """;
    public const string HudVs = """
    layout(location=0) in vec2 aPos; layout(location=1) in vec2 aUv; layout(location=2) in vec4 aCol;
    uniform vec2 uSize; out vec2 vUv; out vec4 vC;
    void main(){ vUv=aUv; vC=aCol; gl_Position=vec4(aPos.x/uSize.x*2.-1.,1.-aPos.y/uSize.y*2.,0.,1.); }
    """;
    public const string HudFs = """
    in vec2 vUv; in vec4 vC; out vec4 o; uniform sampler2D uTex;
    void main(){ o=vec4(vC.rgb, vC.a*(vUv.x<0.?1.:texture(uTex,vUv).r)); }
    """;
}
