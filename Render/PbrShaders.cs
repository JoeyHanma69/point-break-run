namespace SurfGame.Render;

/// <summary>Physically based materials: GGX highlights, Schlick Fresnel, sky-lit ambient, and variance-aware bumps.</summary>
static class PbrShaders
{
    const string Pbr = "#extension GL_ARB_derivative_control : enable\n" + Shaders.Common + """
    uniform sampler2D uHeight,uRipple,uLace,uRock,uStrata,uBoard,uWear,uKnit;
    const float PI=3.14159265;
    // Above zero when any pixel of the 2x2 block is. Texture reads are skipped per block, never per pixel,
    // because the GPU picks the mip level from the differences inside a block.
    #ifdef GL_ARB_derivative_control
    float block(float x){ x+=abs(dFdxFine(x)); return x+abs(dFdyFine(x)); }
    #else
    float block(float x){ return 1.; }
    #endif
    float hgt(vec2 p){ return texture(uHeight,p).r; }
    float lum(vec3 c){ return dot(c,vec3(.2126,.7152,.0722)); }
    float ggx(float nh,float a2){ float d=nh*nh*(a2-1.)+1.; return a2/(PI*d*d); }
    float smith(float nv,float nl,float a2){ return .5/(nl*sqrt(nv*nv*(1.-a2)+a2)+nv*sqrt(nl*nl*(1.-a2)+a2)+1e-4); }
    vec3 irradiance(vec3 n){
        if(uWarm==1) return cool(n);
        if(uSky==0) return mix(vec3(.12,.26,.32),vec3(.42,.62,.82),n.y*.5+.5);
        vec3 c=mix(vec3(.10,.22,.25),vec3(.42,.52,.68),n.y*.5+.5);
        return c+vec3(.62,.36,.17)*pow(sat(dot(n,normalize(vec3(uSun.x,.12,uSun.z)))),2.)*.55;
    }
    vec3 env(vec3 r,float rough){
        vec3 s=sky(normalize(vec3(r.x,max(r.y,0.)+rough*.22,r.z)));
        s=mix(s,irradiance(r),rough*rough);
        return mix(vec3(.015,.10,.125)+irradiance(vec3(0,1,0))*.05,s,smoothstep(-.10-rough*.45,.05+rough*.45,r.y));
    }
    vec2 envBrdf(float rough,float nv){
        vec4 r=rough*vec4(-1.,-.0275,-.572,.022)+vec4(1.,.0425,1.04,-.04);
        float a=min(r.x*r.x,exp2(-9.28*nv))*r.x+r.y; return vec2(-1.04,1.04)*a+r.zw;
    }
    // Roughness that also covers bumps and curvature smaller than a pixel.
    float widen(float rough,float variance,vec3 n){
        vec3 dx=dFdx(n),dy=dFdy(n); float curve=min(.30*(dot(dx,dx)+dot(dy,dy)),.20);
        float a=rough*rough; return min(a*a+variance+curve,1.);
    }
    // Bumps must not catch sun on a side of the shape that faces away from it.
    float lit(vec3 n){ return smoothstep(-.02,.22,dot(n,uSun)); }
    vec3 bump(vec3 n,vec3 grad){ return normalize(n-(grad-n*dot(grad,n))); }
    vec3 lobe(vec3 f0,float a2,vec3 N,vec3 V,float sh,float ao){
        float nv=max(dot(N,V),.03), nl=sat(dot(N,uSun)); vec3 H=normalize(V+uSun);
        vec3 F=f0+(1.-f0)*pow(1.-sat(dot(V,H)),5.);
        vec3 c=SUN*.62*PI*min(ggx(sat(dot(N,H)),a2)*smith(nv,nl,a2),30.)*F*nl*sh;
        float rough=pow(a2,.25); vec2 ab=envBrdf(rough,nv);
        return c+env(reflect(-V,N),rough)*(f0*ab.x+ab.y)*ao;
    }
    vec3 diffuse(vec3 base,vec3 N,float sh,float ao){ return base*(irradiance(N)*ao+SUN*.62*sat(dot(N,uSun))*sh); }
    """;

    public const string WaterFs = Pbr + """
    in vec3 vP, vN; in float vRel, vLip, vThick; out vec4 o;
    // One ripple layer: xy slope, z variance lost to the mip level.
    vec3 layer(vec2 uv,vec2 stretch,float gain){ vec4 t=texture(uRipple,uv*stretch); t.xyz*=vec3(gain,gain,gain*gain); return vec3(t.xy,max(t.z-dot(t.xy,t.xy),0.)); }
    void main(){
        vec3 toCam=uCam-vP; float dist=length(toCam); vec3 V=toCam/dist, N=normalize(vN);
        bool pile=vLip>1.5, lip=vLip>=0.&&!pile;
        if((lip||pile)&&dot(N,V)<0.) N=-N;
        vec2 w=vec2(vP.x,vP.z+uFlow*uTime); if(lip) w=vec2(vP.x,vLip*5.5-uTime*4.6);
        float h=sat(vP.y/4.5), z=vP.z, broken=smoothstep(1.,-2.,vRel), sh=shadow(vP+N*.04);
        float face=lip?.8:smoothstep(.05,.5,length(N.xz));

        // Two ripple layers drifting in different directions. On the face the flow draws them out into long lines.
        float gust=mix(.65,1.25,hgt(w*.0061+uTime*.002));
        vec2 warp=(vec2(hgt(w*.0043),hgt(w.yx*.0051+.4))-.5)*1.1; // hides the tiling
        vec2 a=w/19.+warp+uTime*vec2(.021,.013), b=mat2(.80,.60,-.60,.80)*w/4.3+warp*1.7+uTime*vec2(-.052,.061);
        vec3 L1=vec3(0.),L2=vec3(0.); // texture reads whose weight is zero are skipped here and below
        if(block(1.-face)>0.){ L1=layer(a,vec2(1.),1.)*(1.-face); L2=layer(b,vec2(1.),1.)*(1.-face); }
        if(block(face)>0.){ L1+=layer(w/8.5+uTime*vec2(.012,0.),vec2(1.,.21),.72)*face; L2+=layer(w/2.9-uTime*vec2(.03,0.),vec2(1.,.27),.46)*face; }
        float k2=1.-smoothstep(45.,190.,dist), k1=1.-smoothstep(260.,1100.,dist);
        vec2 s=(L1.xy*k1*.62+L2.xy*k2*.46)*gust;
        float lost=(L1.z*.38+dot(L1.xy,L1.xy)*.38*(1.-k1*k1)+L2.z*.21+dot(L2.xy,L2.xy)*.21*(1.-k2*k2))*gust*gust;
        vec3 T=normalize(vec3(1.,-N.x/max(N.y,.2),0.)), B=normalize(cross(T,N));
        vec3 n=normalize(N-T*s.x-B*s.y);
        // At grazing angles only the ripple sides that face the viewer are seen.
        float nv=dot(n,V); if(nv<.03){ n=normalize(n+V*(.03-nv)); nv=.03; }

        float a2=widen(.075,lost,N), rough=pow(a2,.25);
        float F=.02+(max(1.-rough,.02)-.02)*pow(1.-nv,5.)*mix(1.,.80,sat(dist/500.));
        vec3 R=reflect(-V,n); R.y=abs(R.y)+.004;
        vec3 refl=env(normalize(R),rough);
        vec3 H=normalize(V+uSun); float nl=sat(dot(n,uSun));
        vec3 sun=SUN*.62*PI*min(ggx(sat(dot(n,H)),a2)*smith(nv,nl,a2),22.)*(.02+.98*pow(1.-sat(dot(V,H)),5.))*nl*sh*lit(N);

        // Light inside the water: absorption with depth, scatter through the thin top of the wave.
        float back=pow(max(dot(-V,uSun),0.),2.), thin=lip?1.:pow(h,2.2)*smoothstep(-1.5,.6,z);
        vec3 body=mix(vec3(.004,.046,.072),vec3(.007,.120,.140),sat(.2+nv*.5+h*.3));
        if(block(thin)>0.){
            float focus=1.+2.4*(texture(uRipple,w*vec2(.12,.05)+uTime*.01).a-.5);
            body+=vec3(.016,.27,.205)*thin*(.16+.95*back)*mix(.45,1.,sh)*focus;
        }
        body+=vec3(.10,.30,.11)*pow(thin,3.)*back*.7*sh;
        if(uWarm==1) body=body*mix(vec3(.60,.74,1.10),vec3(1.,.95,.90),thin*back)+vec3(.34,.20,.02)*pow(thin,2.5)*back*mix(.3,1.,sh);
        if(uThru==1){
            // Ripples bend the light: some lines cross less water and carry more of it, others the opposite.
            float lens=texture(uRipple,w*vec2(.12,.05)+uTime*.01).a*.6+texture(uRipple,w*vec2(.31,.11)-uTime*.013).a*.4-.5;
            float metres=(lip?mix(3.2,.2,sqrt(vLip)):clamp(vThick,1.,40.))*(.72+.45*nv)*clamp(1.-.75*lens-.5*s.y,.5,1.6);
            vec3 deep=vec3(.0015,.019,.025)+irradiance(N)*vec3(.003,.033,.026);
            body=deep+throughWater(metres,N,V)*mix(.35,1.,sh)*clamp(1.+1.15*lens,.5,1.8);
        }
        vec3 col=body*(1.-F)+refl*F+sun;

        // Lace foam: strands around open cells. More foam thickens the strands until the holes close.
        float n1=hgt(w*.045+vec2(0.,uTime*.15)), n2=hgt(w*.19), d;
        if(pile) d=1.35;
        else if(lip) d=.16+1.05*smoothstep(.42,1.,vLip)*smoothstep(8.,2.,vRel)+smoothstep(-2.,-7.,vRel)*.6;
        else {
            float ww=whitewater(vRel,z,n1-.5), after=smoothstep(3.,-5.,vRel)*(z>0.?smoothstep(20.,5.,z):exp(z/55.));
            float crest=smoothstep(16.,1.,vRel)*exp(-pow((z-.15+(n1-.5)*1.2)/.75,2.)), drawn=smoothstep(30.,3.,vRel)*smoothstep(9.,1.5,z)*smoothstep(-1.,1.,z);
            d=max(ww*1.3,max(crest*.85,max(after*.55,drawn*.22*smoothstep(.36,.66,n1))));
            float drift=hgt(w*.0083+.2); d=max(d,.27*smoothstep(.54,.70,drift*.6+n1*.4)*smoothstep(300.,50.,dist));
        }
        vec3 fn=normalize(N-T*(s.x*.8)-B*(s.y*.8)); float fa=widen(.55,0.,fn);
        if(block(d)>0.){
            vec2 q=w*mix(vec2(1.),vec2(1.,.62),face);
            float hole=1.;
            if(block(max(260.-dist,0.))>0.){
                vec4 big=texture(uLace,q/3.7+(n2-.5)*.03+warp*.8), small=texture(uLace,mat2(.8,.6,-.6,.8)*q/1.7+.37+warp);
                hole=min(big.r,mix(1.,small.g*1.05+.10,sat(d*1.9)));
                hole+=(hgt(w*.42)-.5)*.34*(1.-sat(d-.6)); // strands fray and break
            }
            float soft=max(.05+.5*sat(dist/130.),fwidth(hole)*1.5);
            float f=smoothstep(d*.80+soft*.5,d*.80-soft*.5,hole)*smoothstep(0.,.10,d);
            f=mix(f,sat(d*.75)*.8,smoothstep(90.,260.,dist)); // far away, only the average coverage remains
            float bubbles=.45; if(block(max(30.-dist,0.))>0.) bubbles=mix(texture(uLace,w/.9).b,.45,smoothstep(8.,30.,dist));
            float depthF=sat((d*.80-hole)*2.2);
            vec3 fb=mix(vec3(.55,.70,.72),vec3(.84,.87,.88),depthF)*(.80+.28*bubbles)*(pile?.80+.40*hgt(w*.4):1.);
            vec3 foam=diffuse(fb,fn,mix(.45,1.,sh)*mix(.35,1.,lit(N)),mix(.85,1.,depthF)*.95)+fb*SUN*.10*sat(dot(-V,uSun))*(lip?1.6:1.);
            foam+=lobe(vec3(.02),fa,fn,V,sh,.5);
            if(lip) foam+=vec3(.05,.13,.12);
            col=mix(col,foam,f*.96);
        }
        o=vec4(haze(col,vP),1.);
    }
    """;

    public const string WakeFs = Pbr + """
    in vec3 vU,vP; out vec4 o;
    void main(){
        float age=vU.y, e=abs(vU.x), dist=length(uCam-vP); vec2 w=vec2(vP.x,vP.z+uFlow*uTime);
        float ragged=hgt(w*.31); float d=vU.z*exp(-age*.85)*smoothstep(1.,.62,e+(ragged-.5)*.5)*(.30+.62*smoothstep(.05,.75,e))+exp(-age*5.)*.8*(1.-e);
        vec4 big=texture(uLace,w/2.1), small=texture(uLace,mat2(.8,.6,-.6,.8)*w/.95);
        float hole=min(big.r,small.g+.12), soft=max(.10+.4*sat(dist/90.),fwidth(hole)*1.5);
        float f=smoothstep(d+soft*.5,d-soft*.5,hole)*smoothstep(0.,.08,d);
        vec3 c=diffuse(vec3(.82,.86,.87)*(.84+.24*small.b),vec3(0,1,0),shadow(vP),1.);
        o=vec4(haze(c,vP),f*.95);
    }
    """;

    /// <summary>uMat: 1 rock, 2 surfer, 3 board, 4 foliage.</summary>
    public const string SolidFs = Pbr + """
    in vec3 vP,vN,vC,vL,vLN,vSuit; out vec4 o; uniform vec3 uTint; uniform int uMat; uniform float uWet; uniform mat4 uModel;
    void main(){
        vec3 toCam=uCam-vP; float dist=length(toCam); vec3 V=toCam/dist, N=normalize(vN); if(uMat!=1&&dot(N,V)<0.) N=-N;
        vec3 base=vC*uTint, col; float sh=shadow(vP+N*.02)*lit(N);
        if(uMat==1){
            sh*=mix(1.,smoothstep(.12,.50,dot(N,V)),smoothstep(25.,90.,dist))*shaded(N,V,dist); // sunlit slivers thinner than a pixel would sparkle
            vec3 p=vL; vec2 wt=abs(N.xz)+.001; wt=wt*wt; wt/=wt.x+wt.y;
            // Bedding: tilted, gently folded layers read from height, so they wrap right around a stack.
            float fold=(hgt(p.xz*.0016)-.5)*34., sy=p.y+p.x*.045+fold;
            vec4 sx=texture(uStrata,vec2(p.z/60.,sy/47.)), sz=texture(uStrata,vec2(p.x/60.,sy/47.)), S=sx*wt.x+sz*wt.y;
            // Broken faces and grain, projected from three sides.
            vec3 tw=pow(abs(N),vec3(4.)); tw/=tw.x+tw.y+tw.z;
            vec4 rx=texture(uRock,p.zy/8.), ry=vec4(0.), rz=texture(uRock,p.xy/8.), fx=vec4(0.), fz=vec4(0.);
            if(block(max(tw.y-.0005,0.))>0.) ry=texture(uRock,p.xz/8.);
            if(block(max(220.-dist,0.))>0.){ fx=texture(uRock,p.zy/2.1+.4); fz=texture(uRock,p.xy/2.1+.4); }
            float kf=1.-smoothstep(60.,220.,dist), kr=1.-smoothstep(250.,900.,dist);
            vec3 grad=(vec3(0.,rx.y,rx.x)*tw.x+vec3(ry.x,0.,ry.y)*tw.y+vec3(rz.x,rz.y,0.)*tw.z)*.95*kr;
            grad+=(vec3(0.,fx.y,fx.x)*tw.x+vec3(fz.x,fz.y,0.)*tw.z)*.35*kf;
            grad+=vec3(sz.x*wt.y,S.y,sx.x*wt.x)*1.1*kr*(1.-tw.y);
            float cav=mix(.6,rx.a*tw.x+ry.a*tw.y+rz.a*tw.z,.4+.6*kr), lost=max(S.z-dot(S.xy,S.xy),0.)*.4+max(rx.z-dot(rx.xy,rx.xy),0.)*.4;

            float big=hgt(p.xz*.011+p.y*.004), streak=hgt(vec2((p.x+p.z)*.045,p.y*.006));
            vec3 sand=vec3(.47,.35,.22), rust=vec3(.33,.165,.085), grey=vec3(.23,.205,.18), cream=vec3(.52,.42,.30);
            vec3 r=S.a<.34?mix(grey,rust,smoothstep(.10,.34,S.a)):S.a<.62?mix(rust,sand,smoothstep(.34,.62,S.a)):mix(sand,cream,smoothstep(.62,.9,S.a));
            r=mix(r,vec3(.36,.26,.175),.38); r*=vec3(1.16,1.,.80)*mix(.50,1.12,cav)*mix(.72,1.22,big); r=mix(r,r*vec3(.50,.47,.44),smoothstep(.54,.74,streak)*.65*(1.-tw.y)); // run-off stains
            float rough=.86, ao=mix(.45,1.,cav);

            // Plants only hold on shallow slopes above the salt line.
            float veg=0.;
            if(block(max(N.y-.61,0.))>0.){
                float tuft=hgt(p.xz*.09), leaf=texture(uRock,p.xz/3.1).a;
                veg=smoothstep(.70,.80,normalize(vN).y+(tuft-.5)*.16)*smoothstep(9.,13.,p.y+(big-.5)*8.);
                vec3 g=mix(vec3(.050,.085,.020),vec3(.135,.165,.045),tuft); g=mix(g,vec3(.25,.215,.085),smoothstep(.56,.76,big)*.55)*mix(.55,1.25,mix(.55,leaf,kr));
                r=mix(r,g,veg); rough=mix(rough,.93,veg); grad=mix(grad,vec3(ry.x,0.,ry.y)*.9*kr,veg);
            }

            // Tide line: black algae and wet rock, with a pale barnacle fringe just above.
            float wet=0.;
            if(block(max(9.5-vP.y,0.))>0.){
                float edge=vP.y+(hgt(p.xz*.05)-.5)*2.6+(cav-.5)*1.1+.25*sin(uTime*.8+p.x*.05);
                wet=smoothstep(5.0,4.1,edge); float algae=smoothstep(4.0,1.6,edge), salt=smoothstep(4.3,5.1,edge)*smoothstep(7.0,5.3,edge);
                r=mix(r,vec3(.52,.49,.42),salt*.34*(1.-veg)*smoothstep(.45,.7,cav)); r*=mix(1.,.24,wet); r=mix(r,vec3(.020,.027,.016),algae*.65);
                rough=mix(rough,.24,wet); grad*=mix(1.,.6,wet);
            }
            vec3 n=bump(N,grad); float a2=widen(rough,lost*mix(1.,.5,wet),N);
            col=diffuse(r,n,sh,ao)+lobe(vec3(mix(.035,.05,wet)),a2,n,V,sh,ao);
        } else if(uMat==2){
            vec3 tw=pow(abs(normalize(vLN)),vec3(4.)); tw/=tw.x+tw.y+tw.z; vec3 p=vL;
            bool hair=lum(vC)<.06; float aa=max(fwidth(vSuit.x),1e-4), suit=hair?0.:smoothstep(-aa,aa,vSuit.x);
            // Water film: always wet from the knees down, patchy and running higher up.
            float run=texture(uNoise,vec2((p.x+p.z)*1.7,p.y*.32-uTime*.05)).z, patchy=hgt(p.xy*.9+p.z*.7);
            float wet=sat(uWet*1.35+smoothstep(.75,.25,p.y)*.55-.35+(run-.5)*.9+(patchy-.5)*.5); wet=smoothstep(.15,.75,wet);
            // Knit texture up close; stretch folds around the joints.
            vec4 kx=texture(uKnit,p.zy/.05), ky=texture(uKnit,p.xz/.05), kz=texture(uKnit,p.xy/.05); float near=1.-smoothstep(3.,9.,dist);
            vec3 knit=(vec3(0.,kx.y,kx.x)*tw.x+vec3(ky.x,0.,ky.y)*tw.y+vec3(kz.x,kz.y,0.)*tw.z)*near;
            float klost=max(kx.z-dot(kx.xy,kx.xy),0.)*.6;
            vec4 fo=texture(uNoise,vec2((p.x+p.z)*1.1,p.y*3.4)); vec3 fold=vec3(fo.x*.25,fo.y,fo.x*.25)*(.10+.42*vSuit.y);
            float seam=1.-smoothstep(.0012,.0034+aa,abs(vSuit.z)), panel=smoothstep(-aa,aa,vSuit.z);
            vec3 cloth=mix(vec3(.016,.018,.021),vec3(.012,.125,.150),panel); cloth=mix(cloth,vec3(.055,.060,.065),seam*.8);
            cloth=mix(cloth,vec3(.03),(1.-smoothstep(.010,.012,vSuit.x))); // rubber cuff
            base=mix(base,cloth,suit);
            float dry=hair?.50:mix(.50,.72,suit);
            vec4 hs=texture(uNoise,vec2((p.x+p.z)*5.,p.y*.7)); vec3 grad=mix(hair?vec3(hs.x,hs.y*.2,hs.x)*.55:vec3(0.),knit*mix(1.,.25,wet)+fold+vec3(seam*.12),suit);
            // Beads and trickles standing in the film.
            vec4 bd=texture(uLace,p.xy*2.3+p.z*1.9); float bead=smoothstep(.30,.10,bd.b)*wet*near; 
            base*=mix(1.,hair?.6:mix(.88,.55,suit),wet);
            vec3 n=bump(N,grad); float a2=widen(dry,klost*suit*(1.-wet),n);
            float ao=mix(1.,.75,vSuit.y*suit);
            col=diffuse(base,n,sh,ao)+lobe(vec3(.04),a2,n,V,sh,ao)*(1.-wet*.6);
            // Clear water coat over the top, smoother than the cloth it covers.
            vec3 wn=bump(N,fold*.55+knit*.12+vec3(run-.5,patchy-.5,run-patchy)*.16+(hair?grad:vec3(0.)));
            col+=lobe(vec3(.022),widen(mix(.42,hair?.34:.13,wet),0.,wn),wn,V,sh,1.)*wet*(hair?.45:1.+bead*.8);
            col+=rimLight(N,V,sh);
        } else if(uMat==3){
            vec3 ln=normalize(vLN); vec2 uv=vec2(vL.x/1.9+.5,vL.z/.5+.5); bool deck=ln.y>0.; if(!deck) uv.y=1.-uv.y;
            bool dark=lum(vC)<.15, pad=dark&&ln.y>.35&&vL.x<-.5&&vL.y>.0;
            vec4 b=texture(uBoard,uv), m=texture(uWear,uv); float wax=deck&&!dark?b.a*(1.-.55*smoothstep(.25,.8,m.g)):0., lost=max(b.z-dot(b.xy,b.xy),0.);
            vec3 g, ax=normalize(uModel[0].xyz), az=normalize(uModel[2].xyz);
            float keep=deck?1.:.35; if(dark) keep=0.; g=(ax*b.x+az*b.y*(deck?1.:-1.))*keep*(1.-smoothstep(14.,40.,dist));
            float rough=.10, coat=1.;
            base*=dark?1.:mix(.90,.76,m.b); base=mix(base,base*vec3(.74,.66,.50),m.g*.55*(deck?1.:.25)); // glass yellows in the dents
            base=mix(base,vec3(.27,.25,.22),m.r*.75*(dark?0.:1.)); rough=mix(rough,.55,m.r*.8);
            base=mix(base,vec3(.74,.72,.61)*mix(.62,1.10,m.a),wax*.85); rough=mix(rough,.52,wax);
            if(!dark) base*=1.-(deck?.21:.08)*smoothstep(.10,.75,m.g); // dents sit in their own shade
            if(pad){ // moulded EVA grip
                vec2 c=vec2(vL.x+vL.z,vL.x-vL.z)/.011; vec2 fw=fwidth(c), s=abs(fract(c)-.5)*2.; float gr=max(smoothstep(.72,.90,s.x),smoothstep(.72,.90,s.y)); gr=mix(gr,.28,sat(max(fw.x,fw.y)*1.4));
                base=vec3(.050,.053,.060)*mix(1.,.35,gr); rough=.88; g=vec3(0.);
            } else if(dark){ base=vec3(.022,.025,.030); rough=.16; }
            vec3 n=bump(N,g); float a2=widen(rough,lost*keep,N);
            col=diffuse(base,n,sh,1.)+lobe(vec3(.043),a2,n,V,sh,1.);
        } else {
            col=diffuse(base,N,sh,1.)+base*SUN*.25*sat(dot(-V,uSun)); col+=lobe(vec3(.03),widen(.6,0.,N),N,V,sh,.6);
        }
        o=vec4(haze(col,vP),1.);
    }
    """;
}
