namespace SurfGame.Render;

static class ParticleShaders
{
    /// <summary>Wave.H and WaveShape.Surface again, for the graphics card.</summary>
    const string Water = """
    uniform int uShape;
    float amp(float r){ return 4.5*(r>0.?(1.-.55*smoothstep(12.,70.,r))*(1.-smoothstep(90.,260.,r)):(1.-.5*smoothstep(0.,14.,-r))*(1.-smoothstep(60.,220.,-r))); }
    float waveH(float r,float z){
        float front=4.6+1.6*smoothstep(0.,14.,-r), b=z<0.?exp(-z*z/81.):exp(-pow(z/front,1.5)), d=(z-10.)/4.;
        return amp(r)*(b-.08*exp(-d*d));
    }
    float surf(float r,float z){
        float h=waveH(r,z); if(uShape==0||r>-2.||z<.3||z>6.) return h;
        return h-1.35*smoothstep(2.,7.,-r)*(1.-smoothstep(12.,24.,-r))*smoothstep(.3,2.,z)*(1.-smoothstep(2.8,6.,z));
    }
    """;

    /// <summary>Moves one particle, or releases a new one if this slot was handed out this frame.</summary>
    public const string MoveVs = Water + """

    layout(location=0) in vec4 aA; layout(location=1) in vec4 aB; layout(location=2) in vec4 aC; // place+age, speed+life, size growth opacity seed
    out vec4 oA,oB,oC;
    uniform float uDt,uTime,uCurl,uFlow,uTurn,uSpeed; uniform int uMist,uSize,uFrame;
    uniform vec3 uFrom,uTo,uVel,uFwd,uSide,uUp,uHand[2],uFrom8[8]; uniform sampler2D uNoise;
    uint seed;
    float r1(){ seed=seed*747796405u+2891336453u; uint w=((seed>>((seed>>28u)+4u))^seed)*277803737u; return float(((w>>22u)^w)>>8u)/16777216.; }
    float R(float a,float b){ return a+(b-a)*r1(); }

    // Half the width of the board, l metres ahead of its middle.
    float rail(float l){ float t=l/1.86+.5; return .243*sqrt(max(1.-pow(abs(t-.52)/.56,2.2),0.)); }

    // Offshore wind: blows up the face and off the back of the crest.
    vec3 wind(vec3 p){
        float r=p.x-uCurl, h=max(p.y-surf(r,p.z),0.), blow=-(uFlow+1.6), slope=(waveH(r,p.z+.1)-waveH(r,p.z-.1))/.2;
        return vec3(.3,blow*slope*.75*exp(-h*.8),blow);
    }

    void release(int kind,float power){
        bool m=uMist==1; float k=r1(), life,size,grow=0.,op; vec3 p,v; vec3 board=mix(uFrom,uTo,k);
        if(m){ life=R(.7,1.5); size=R(.07,.17); grow=R(.45,.95); op=.15; } else { life=R(.45,1.1); size=.0035+.0105*pow(r1(),3.); op=.95; }
        if(kind==0){
            // A sheet peeling off the rail on the outside of the turn, mostly behind the back foot.
            float hard=min(abs(uTurn),1.3), away=-sign(uTurn), l=mix(.10,-.90,sqrt(r1())), e=R(.22,1.12), far=sqrt(r1());
            p=board+uFwd*l+uSide*away*rail(l)+uUp*.05;
            vec3 rise=normalize(uUp+vec3(0.,1.,0.));
            v=uFwd*uSpeed*R(.18,.42)+(uSide*away*cos(e)+rise*sin(e))*(1.1+5.6*hard)*mix(.35,1.,far)*(m?R(.45,1.15):1.);
            if(m){ op*=.42+.33*min(hard,1.); grow*=1.25; }
        } else if(kind==1){
            // Takeoff: water pulled up with the board and thrown back off both rails and the tail.
            float l=R(-.92,.55), s=r1()<.5?-1.:1.;
            p=board+uFwd*l+uSide*s*rail(l)*r1(); v=uVel*R(.25,.75)+uSide*s*R(.2,2.6)*power+vec3(0.,R(.3,3.4)*power,0.)-uFwd*R(0.,2.2);
        } else if(kind==2){
            // Landing: a crown all round the board, flatter and wider than a takeoff.
            float a=R(0.,6.2832), q=R(.35,1.); vec3 o=uFwd*cos(a)+uSide*sin(a);
            p=board+uFwd*cos(a)*.85+uSide*sin(a)*.25; p.y=surf(p.x-uCurl,p.z)+.05;
            v=vec3(uVel.x,0.,uVel.z)*.45+o*R(1.2,4.6)*q*power+vec3(0.,R(1.4,5.6)*q*power,0.);
        } else if(kind==3){
            p=board+vec3(R(-.7,.7),.1,R(-.5,.5)); v=vec3(R(-3.,7.),R(1.,7.),R(-3.5,4.5)); if(m){ size*=1.5; op*=1.15; }
        } else if(kind==4){
            // Off the lip, all the time: feathers that start at the crest and along the top of the thrown sheet.
            float r=mix(-8.,15.,pow(r1(),1.15)), x=uCurl+r, near=smoothstep(16.,4.,r)*smoothstep(-9.5,-4.,r);
            float out1=uShape==1?smoothstep(-2.5,7.5,-r+5.)*r1()*r1()*.75:0., top=waveH(r,0.);
            p=vec3(x-.6*out1,top+.55*out1-(top+1.)*pow(out1,2.5)+.04,5.5*out1+R(-.5,.15)*(1.-out1));
            float gust=smoothstep(.36,.68,textureLod(uNoise,vec2(x*.031,uTime*.055),2.).z);
            v=vec3(R(-.6,1.4),R(.7,2.6)*(.5+.8*gust),-R(.8,3.4));
            if(m){ life=R(1.1,2.5); size=R(.06,.16); grow=R(.45,.95); op=.19*near*(.25+.95*gust); } else { v.y+=R(0.,1.6); size*=.75; op*=near*(.3+.7*gust); }
        } else if(kind==5){
            // Where the lip lands and explodes.
            float r=mix(.6,-11.,r1()), z=R(3.,7.6), heap=uShape==1?R(.5,2.5)*smoothstep(1.,7.,-r):0.; // from on top of the white water, not inside it
            p=vec3(uCurl+r,waveH(r,z)+R(.05,.5)+heap,z);
            v=vec3(R(-1.,3.),R(1.5,6.2),R(-1.,3.8)); if(m){ size=R(.14,.34); grow=R(.55,1.1); op=.20; } else size*=1.35;
        } else {
            vec3 h=uHand[kind-6]; p=vec3(h.x,waveH(h.x-uCurl,h.z)+.02,h.z)+vec3(R(-.06,.06),0.,R(-.06,.06));
            v=vec3(R(-.5,.5),R(.5,1.7),R(-.5,.5)-uFlow*.6)-uFwd*.5; life=R(.25,.5); size*=.8;
        }
        // Released part-way through the frame, so a fast board leaves an even trail and not clumps.
        float age=(1.-k)*uDt; if(kind!=4&&kind!=5) p+=v*age;
        oA=vec4(p,age+1e-5); oB=vec4(v,life); oC=vec4(size,grow,op,r1());
    }

    void main(){
        gl_Position=vec4(0.); oA=aA; oB=aB; oC=aC;
        seed=uint(gl_VertexID)*1973u+uint(uFrame)*9277u+uint(uMist)*26699u; r1(); r1();
        for(int k=0;k<8;k++) if((gl_VertexID-int(uFrom8[k].x)+uSize)%uSize<int(uFrom8[k].y)){ release(k,uFrom8[k].z); return; }
        if(aB.w<=0.) return;
        float age=aA.w+uDt; if(age>=aB.w){ oB.w=0.; return; }
        // Drops keep their speed and fall at full weight. Mist is caught by the wind, hangs, spreads and thins out.
        vec3 v=aB.xyz, air=wind(aA.xyz); float drag=uMist==1?2.3:.22, weight=uMist==1?.55:9.8;
        v.y-=weight*uDt; v=air+(v-air)*exp(-drag*uDt); vec3 p=aA.xyz+(aB.xyz+v)*.5*uDt;
        float under=surf(p.x-uCurl,p.z)-p.y;
        if(uMist==0&&under>.03){ oB.w=0.; return; }                 // a drop is gone when it lands
        if(uMist==1&&under>-.05){ p.y+=under+.05; v.y=max(v.y,0.); } // mist slides along the water
        oA=vec4(p,age); oB=vec4(v,aB.w); oC.x=aC.x+aC.y*exp(-age*.7)*uDt;
    }
    """;

    public const string DrawVs = Shaders.Common + """

    layout(location=0) in vec4 aA; layout(location=1) in vec4 aB; layout(location=2) in vec4 aC;
    uniform mat4 uVP; uniform vec3 uRight,uUp; uniform float uPixel; uniform int uMist;
    out vec2 vQ,vT; out vec3 vP; out vec4 vC; out float vSoft;
    void main(){
        gl_Position=vec4(2.,2.,2.,1.); vQ=vT=vec2(0.); vP=vec3(0.); vC=vec4(0.); vSoft=1.;
        if(aB.w<=0.||aC.z<.004) return;
        vec2 q=vec2(gl_VertexID&1,gl_VertexID>>1)*2.-1.; vQ=q; float t=aA.w/aB.w, dist=length(aA.xyz-uCam), size=aC.x, a=aC.z;
        vec2 o;
        if(uMist==1){
            a*=smoothstep(0.,.10,t)*pow(1.-t,1.6)*smoothstep(.5,2.2,dist-size);
            float c=cos(aC.w*6.2832+aA.w*(aC.w-.5)), s=sin(aC.w*6.2832+aA.w*(aC.w-.5)); o=vec2(c*q.x-s*q.y,s*q.x+c*q.y)*size;
            vT=q*.10+vec2(aC.w*7.3,aC.w*3.1); vSoft=max(size*.9,.06);
        } else {
            a*=min(1.,(1.-t)*3.)*smoothstep(.5,2.,dist);
            float least=uPixel*dist*.75, wide=max(min(size,dist*.0035),least); // no fat blobs right in front of the lens
            a*=min(1.,pow(size/wide,1.3)); // never thinner than a pixel, only fainter
            vec2 v=vec2(dot(aB.xyz,uRight),dot(aB.xyz,uUp)); float l=length(v); vec2 d=l>.01?v/l:vec2(0.,1.);
            o=(d*q.y*(1.+min(l*.28,2.6))+vec2(d.y,-d.x)*q.x)*wide; vSoft=.05;
        }
        if(a<.003) return;
        vP=aA.xyz+uRight*o.x+uUp*o.y; gl_Position=uVP*vec4(vP,1.);
        vec3 ray=(aA.xyz-uCam)/dist; float s=max(dot(ray,uSun),0.), sh=shadow(aA.xyz);
        // Water dust throws sunlight forwards, so it glows when the sun is behind it.
        vec3 sky=uWarm==1?vec3(.24,.35,.52):vec3(.58,.66,.73);
        vec3 gold=mix(vec3(dot(SUN,vec3(.2126,.7152,.0722))),SUN,.42); // many bounces wash the colour out
        if(uMist==1) vC.rgb=sky+gold*(.07+.34*pow(s,4.)+.30*pow(s,24.))*mix(.25,1.,sh);
        else vC.rgb=sky*1.15+gold*(.16+.75*pow(s,5.))*(.5+1.1*aC.w*aC.w)*mix(.2,1.,sh);
        vC.rgb=haze(vC.rgb,aA.xyz); vC.a=a;
    }
    """;

    public const string DrawFs = Shaders.Common + """

    in vec2 vQ,vT; in vec3 vP; in vec4 vC; in float vSoft; out vec4 o;
    uniform sampler2D uDepth; uniform vec2 uScreen; uniform vec3 uView,uHead,uFeet; uniform int uMist; uniform float uThin;
    void main(){
        float r=dot(vQ,vQ); if(r>=1.) discard;
        float a=vC.a*(uMist==1?pow(1.-r,1.5):smoothstep(1.,.25,r)); vec3 c=vC.rgb;
        if(uMist==1){ float n=texture(uNoise,vT).z*.65+texture(uNoise,vT*2.7+.37).z*.35; a*=smoothstep(.30,.68,n)*1.45; c*=.82+.36*n; }
        // Fade out towards whatever solid surface lies behind, so no hard line shows where they meet.
        float z=1./gl_FragCoord.w, d=texture(uDepth,gl_FragCoord.xy/uScreen).r*2.-1., solid=6000.*.25/(6000.-d*5999.75);
        a*=sat((solid-z)/vSoft);
        // Keep the surfer readable: thin out anything between the camera and a zone round the body.
        vec3 ray=vP-uCam, mid=(uHead+uFeet)*.5; float far=dot(mid-uCam,uView); vec3 at=uCam+ray*far/max(dot(ray,uView),.01);
        vec3 ab=uHead-uFeet; float near=length(at-uFeet-ab*sat(dot(at-uFeet,ab)/max(dot(ab,ab),.01)));
        a*=1.-uThin*(uMist==1?.88:.78)*smoothstep(1.7,.55,near)*smoothstep(-.15,.35,far-z);
        o=vec4(c*a,a);
    }
    """;
}
