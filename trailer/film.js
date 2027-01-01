import * as T from './three/three.module.js';
const script=await (await fetch('./story.json')).json();
const out=document.querySelector('canvas'), g=out.getContext('2d');
const gl=new T.WebGLRenderer({alpha:true,antialias:true,preserveDrawingBuffer:true});
gl.setSize(1280,720);
const cx=gl.getContext(), dbg=cx.getExtension('WEBGL_debug_renderer_info');
console.log(dbg?cx.getParameter(dbg.UNMASKED_RENDERER_WEBGL):'WebGL');
const {sin,cos,PI,abs,pow,sqrt}=Math, tau=PI*2;
const V=(...a)=>new T.Vector3(...a),clamp=x=>Math.max(0,Math.min(1,x)),smooth=x=>(x=clamp(x),x*x*(3-2*x));
let seed=4876;
const rnd=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
const scene=new T.Scene(),camera=new T.PerspectiveCamera(39,16/9,.05,90);
const key=new T.DirectionalLight(0xfff4db,2.6),rim=new T.DirectionalLight(0x48dfff,3.8);
key.position.set(3,6,5);rim.position.set(-4,3,-4);
scene.add(key,rim,new T.HemisphereLight(0xccefff,0x113875,1.18));
const geo=new T.SphereGeometry(1,28,18), small=new T.SphereGeometry(1,12,8);
const group=(parent,x=0,y=0,z=0)=>{let o=new T.Group();parent.add(o);o.position.set(x,y,z);return o};
const material=(color,props)=>new T.MeshPhongMaterial({color,shininess:48,...props});
function mesh(p,geometry,m,x=0,y=0,z=0){
 const a=new T.Mesh(geometry,m.isMaterial?m:material(m));p.add(a);a.position.set(x,y,z);return a;
}
function oval(p,col,x,y,z,w,h=w,d=w){
 const a=mesh(p,w<.16?small:geo,col,x,y,z);a.scale.set(w,h,d);return a;
}
function strand(parent,pts,width,col){
 return mesh(parent,new T.TubeGeometry(new T.CatmullRomCurve3(pts),26,width,6,false),col);
}
const glow=(c,a=1)=>new T.MeshBasicMaterial({color:c,transparent:a<1,opacity:a,depthWrite:a===1});
function shell(p,r,color,alpha){
 let a=mesh(p,geo,new T.ShaderMaterial({uniforms:{tint:{value:new T.Color(color)},power:{value:alpha}},
 transparent:true,depthWrite:false,blending:T.AdditiveBlending,
 vertexShader:'varying vec3 n,v;void main(){vec4 q=modelViewMatrix*vec4(position,1.); v=-q.xyz;n=normalMatrix*normal;gl_Position=projectionMatrix*q;}',
 fragmentShader:'varying vec3 n,v;uniform vec3 tint;uniform float power;void main(){float f=1.-abs(dot(normalize(n),normalize(v)));gl_FragColor=vec4(tint,power*(.08+.97*pow(f,2.2)));}'}));
 a.scale.setScalar(r);return a;
}
const shots=script.map(()=>group(scene));
const anim=shots.map(()=>[]);
function add(i,f){anim[i].push(f)}
function dust(i,colour,n){
 const points=[];
 for(let k=0;k<n;k++)points.push((rnd()-.5)*28,(rnd()-.5)*19,rnd()*18-13);
 const geo=new T.BufferGeometry();geo.setAttribute('position',new T.Float32BufferAttribute(points,3));
 const a=new T.Points(geo,new T.PointsMaterial({size:.024,color:colour,transparent:true,opacity:.62,depthWrite:false}));
 shots[i].add(a);add(i,(t)=>{a.rotation.z=t*.016;a.position.y=t*.044-1;a.position.z=t*.08});
}
shots.forEach((a,i)=>dust(i,i<2?0xffe8ca:0x8eece7,i<2?1500:620));
// Rocky crust with fractal coastlines and incandescent fault lines.
function planetTexture(hot){
 let c=document.createElement('canvas');c.width=1536;c.height=768;
 let ctx=c.getContext('2d'),im=ctx.createImageData(c.width,c.height);
 let table=Float32Array.from({length:65536},rnd);
 function noise(x,y){
   let a=Math.floor(x),b=Math.floor(y),u=smooth(x-a),v=smooth(y-b);
   const f=(i,j)=>table[((i&255)+256*(j&255))];
   return (1-v)*(f(a,b)*(1-u)+f(a+1,b)*u)+v*(f(a,b+1)*(1-u)+f(a+1,b+1)*u);
 }
 for(let y=0,k=0;y<c.height;y++)for(let x=0;x<c.width;x++){
   let a=x/96,b=y/103,n=0,m=0;
   for(let j=0,f=1;j<8;j++,f*=2){n+=(noise(a*f,b*f)-.5)/pow(f,.61);m+=(noise(70+a*f,12+b*f)-.5)/pow(f,.48)}
   const lava=clamp((.094-abs(n+.17*m))*14),white=clamp((m-.18)*2.6);
   const rgb=hot?[56+56*m+245*lava,21+18*m+142*lava*lava,23+9*m+26*lava]:
      [11+white*213,58+42*n+white*169,101+63*n+white*133];
   for(let q of rgb)im.data[k++]=q;im.data[k++]=255;
 }
 ctx.putImageData(im,0,0);let tex=new T.CanvasTexture(c);tex.colorSpace=T.SRGBColorSpace;return tex;
}
for(let i of [0,1]){
 const root=group(shots[i]),tex=planetTexture(i===0),planet=mesh(root,new T.SphereGeometry(2.65,100,64),
 material(0xffffff,{map:tex,emissiveMap:tex,emissive:i?0x102435:0xff882a,bumpMap:tex,bumpScale:.065,shininess:9}));
 shell(root,2.73,i?0x5aaeff:0xff7735,.94);
 for(let j=0;j<55;j++){
  const rock=mesh(root,new T.DodecahedronGeometry(.03+rnd()*.1),0x694d42);
  const k=j*2.4,l=3.7+rnd()*3.4;
  add(i,(t)=>{let a=k+t*.12;rock.position.set(l*cos(a),l*.25*sin(a)+cos(k),l*.72*sin(a));rock.rotation.set(a,t*.36,k)});
 }
 add(i,(t,u)=>{planet.rotation.set(.13,.18+t*.086,-.32);root.position.set(i?-.55+u*1.7:1.3-u*1.7,.18,0);
  root.scale.setScalar(i?.9+u*u*1.18:.43+smooth(u*.98)*.66);});
}
// A hydrothermal chimney field with rising mineral particles.
{
 const reef=group(shots[2],0,-2.9);
 for(let j=0;j<95;j++){
  let s=.4+rnd()*1.7;
  let rock=mesh(reef,new T.DodecahedronGeometry(s),j%2?0x183e52:0x275865,rnd()*24-12,-.68,rnd()*9-6);
  rock.rotation.set(rnd(),rnd(),rnd());rock.scale.y=.62;
 }
 for(let [x,z,h] of [[-3,-2,3.3],[.6,0,3.4],[1.7,-.3,2.15],[-.4,.5,1.8],[4,-3,4.25]]){
  const a=group(reef,x,0,z);
  for(let j=0;j<11;j++){
    const b=mesh(a,new T.CylinderGeometry(.25,.4+rnd()*.23,h/7,10),j%3?0x355765:0x6c675a,.06*sin(j),h*j/11,0);
    b.scale.x=b.scale.z=1.42-j*.063;b.rotation.z=.13*cos(j);
  }
  mesh(a,new T.TorusGeometry(.23,.046,8,26),glow(0xffb667),0,h,0).rotation.x=PI/2;
  for(let k=0;k<26;k++){
    let bubble=oval(a,glow(k%3?0x8aafbf:0xffdfa3,.19),0,0,0,.1);
    add(2,(t)=>{let q=(t*.23+k/26)%1;bubble.position.set(.49*q*sin(k+t),h+q*5,.4*q*cos(k*2+t));
     bubble.scale.setScalar(.04+q*.31);bubble.material.opacity=(1-q)*.36});
  }
 }
 add(2,(t,u)=>{reef.rotation.y=-.64+u*1.3;reef.position.y=-2.1-u*1.9;reef.position.z=-1+u*2.6});
}
function cell(i,scale,colour,flag=true){
 const a=group(shots[i]),b=group(a);b.scale.set(1.18,.87,.88);
 shell(b,1,colour,1);shell(b,.92,0x77bbff,.6);
 const dna=group(b);
 for(let k=0;k<2;k++){
   let arr=[];for(let j=0;j<45;j++){let s=j/44;arr.push(V(s*1.16-.58,.23*sin(s*15+k*PI)+.12*cos(6*s),.23*cos(s*15+k*PI)))}
   strand(dna,arr,.04,k?0xf9ab5e:0xffde9d);
 }
 for(let j=0;j<36;j++){
   let p=V(rnd()-.5,rnd()-.5,rnd()-.5).normalize().multiplyScalar(.44+rnd()*.4);
   oval(b,j%4?0x46b89f:0xe3c978,p.x,p.y,p.z,.035+rnd()*.065);
 }
 if(flag){
  let pts=[];for(let k=0;k<72;k++)pts.push(V(-1.06-k*.04,.19*sin(k*.26),.19*cos(k*.26)));
  const tail=strand(a,pts,.035,colour);add(i,t=>tail.rotation.x=-t*5);
 }
 a.scale.setScalar(scale);
 add(i,t=>{dna.rotation.x=.66*t; b.rotation.x=.24*sin(t*1.3);b.rotation.z=.08*cos(t)});
 return a;
}
let c3=cell(3,1.65,0x7fffea,false);
add(3,(t,u)=>{c3.rotation.y=-.85+t*.12;c3.scale.setScalar(.22+1.67*smooth(u*1.45));c3.position.x=1.6-1.9*u});
let c4=cell(4,1,0x68ecff);
add(4,(t,u)=>{c4.position.set(-2.8+4.9*u,.32+.54*sin(t*.72),0);c4.rotation.z=.2*cos(t*.72)});
for(let k=0;k<48;k++){
 const col=k%2?0xfdb84e:0xffe781,x=2.45+rnd()*5,y=rnd()*4-1.6,z=rnd()*3-2;
 const bit=mesh(shots[4],new T.IcosahedronGeometry(.08+rnd()*.06),glow(col));
 add(4,(t,u)=>{let d=(x-7.3*u+2.8),v=1-smooth((d-.2)/2.6);bit.position.set(x-2.4*u,y*(1-v)+v*c4.position.y,z*(1-v));
 bit.scale.setScalar(smooth((d-.1)/.85));bit.rotation.y=t});
}
const twins=[cell(5,1,0x7afbcc,false),cell(5,1,0x7afbcc,false)];
add(5,(t,u)=>twins.forEach((c,j)=>{let side=j?1:-1,q=smooth((u-.18)/.76);
 c.position.set(side*(.07+q*2.45),side*.49*q+.25,0);c.scale.setScalar(1.39-.33*q);c.rotation.z=side*q*.7;
 c.visible=j===0||u>.18;}));
{
 const cluster=group(shots[6]);
 for(let k=0;k<22;k++){
   const ball=cell(6,.49,k%4?0x54d5ff:0xffbe83,k%6===1);
   cluster.add(ball);
   const v=(k+.5)/22*2-1,a=k*2.4,p=V(cos(a)*sqrt(1-v*v),v,sin(a)*sqrt(1-v*v));
   ball.quaternion.setFromUnitVectors(V(-1,0,0),p);
   add(6,(t,u)=>{ball.position.copy(p).multiplyScalar(1.55+(1-smooth(u*1.65))*(k%3+1)*1.5+.05*sin(t+k));});
 }
 add(6,t=>{cluster.rotation.set(.3*sin(t*.3),t*.31,.4);cluster.position.y=.24});
}
// Tapered swimming bodies. Each ring follows its own phase of the travelling wave.
function fish(i,scale,bodyColour,finColour){
 const root=group(shots[i]),body=group(root),finMat=material(finColour,{side:T.DoubleSide});
 root.scale.setScalar(scale);
 const geom=new T.SphereGeometry(1,44,26),pos=geom.attributes.position,src=pos.array.slice();
 mesh(body,geom,bodyColour);
 const tail=group(body,-1.29);
 for(let side of [-1,1]){
   oval(tail,finMat,-.36,side*.21,0,.51,.19,.064).rotation.z=-side*.61;
   for(let r=0;r<3;r++)oval(body,finMat,-.47+r*.23,.47-r*.02,0,.28,.22-r*.02,.05).rotation.z=-.54;
   const eye=group(body,.8,.136,.297*side);
   oval(eye,0xffdeb0,0,0,0,.168);
   oval(eye,0x092435,.04,0,.082*side,.124);
   oval(eye,glow(0xffffff),.066,.055,.19*side,.032);
   const fin=group(body,.25,-.1,.35*side);
   oval(fin,finMat,-.2,-.12,.2*side,.46,.064,.18).rotation.y=.55*side;
   add(i,t=>fin.rotation.x=side*(.34*sin(6*t)+.24));
   for(let j=0;j<5;j++)oval(body,0x96f5da,.42-j*.183,.16+sin(j)*.06,side*(.411-.02*j),.048);
 }
 add(i,t=>{
   let phase=t*5+scale*6;
   for(let j=0;j<pos.count;j++){
     let x=src[j*3],q=(1-x)*.5,w=.78+.35*x;
     pos.setXYZ(j,x*1.35,src[j*3+1]*.76*w,src[j*3+2]*.55*w+q*q*.31*sin(phase-4*q));
   }
   pos.needsUpdate=true;geom.computeVertexNormals();
   tail.position.z=.31*sin(phase-4);tail.rotation.y=.36*sin(phase-4.9);body.rotation.z=.055*cos(phase*.47);
 });
 return root;
}
for(let i of [7,9]){
 for(let k=0;k<12;k++){
   let f=fish(i,k===0?1.12:.27+rnd()*.35,k%3?0x267d9b:0x0fa698,k%2?0xf9dc82:0xff9543);
   const y=rnd()*5-2.5,z=-3-rnd()*3;
   add(i,(t,u)=>{
     if(k===0){
       f.position.set(i===7?-4.7+8.4*u:-4.9+10*u,.25+.54*sin(.63*t),.55+sin(.37*t));
       f.rotation.y=-.49*cos(t*.42);
     }else f.position.set(((k*4.1+t*.87)%20)-10,y+.39*sin(k+t*.7),z);
   });
 }
}
{
 const jelly=group(shots[8]);
 const bell=group(jelly),lavender=material(0xa38eff,{transparent:true,opacity:.59,side:T.DoubleSide});
 mesh(bell,new T.SphereGeometry(1.65,48,25,0,tau,0,PI*.55),lavender);
 for(let n=0;n<18;n++){
   let a=n*tau/18,pts=[];
   for(let k=0;k<18;k++){let q=k/17*PI*.55;pts.push(V(1.66*sin(q)*cos(a),1.66*cos(q),1.66*sin(q)*sin(a)))}
   strand(bell,pts,.016,glow(0xffcee1,.73));
   const tentacle=group(jelly,cos(a)*1.26,-.19,sin(a)*1.26),p=[];
   for(let k=0;k<40;k++)p.push(V(sin(k*.24)*.16,-k*(.055+.017*cos(n*4)),.2*cos(k*.26)));
   strand(tentacle,p,n%3?.019:.048,glow(n%3?0xffbed3:0xb387ff,.82));
   add(8,t=>{tentacle.rotation.set(.16*sin(t*2+a),t*.83+a,.19*cos(t*2+a));
    tentacle.position.x=cos(a)*1.33*bell.scale.x;tentacle.position.z=sin(a)*1.33*bell.scale.x});
 }
 for(let k=0;k<13;k++)oval(bell,glow(0xffadce,.72),cos(k*2.4)*1.39,-.11,sin(k*2.4)*1.39,.21,.28,.21);
 add(8,(t,u)=>{let pulse=sin(2.4*t);bell.scale.set(1+.13*pulse,.86-.11*pulse,1+.13*pulse);
   jelly.position.set(-1.65+3.1*u,-.2+1.7*u-.14*pulse,0);jelly.rotation.set(.17,t*.24,-.24)});
}
const end=cell(9,.54,0x6affc9);
add(9,(t,u)=>{end.position.set(3*u-1,.88+.18*sin(t),.1);end.rotation.z=.87;end.visible=u<.5});
const specks=Array.from({length:115},()=>[rnd()*1280,rnd()*720,.2+rnd()*1.8,rnd()*6]);
function backdrop(i,t){
 let space=i<2,deep=i===2||i===8;
 const bg=g.createLinearGradient(0,0,0,720);
 bg.addColorStop(0,space?'#110e23':deep?'#123c60':'#197e95');bg.addColorStop(.52,space?'#0b1428':'#052839');bg.addColorStop(1,'#02091b');
 g.fillStyle=bg;g.fillRect(0,0,1280,720);
 g.globalCompositeOperation='lighter';
 let ax=space?1020:560+190*sin(t*.22),ay=space?150:-80;
 let halo=g.createRadialGradient(ax,ay,0,ax,ay,550);
 halo.addColorStop(0,space?'#ffe9bb':'#a2ffeeaf');halo.addColorStop(.23,space?'#ff703330':'#41cacf36');halo.addColorStop(1,'#012d4900');
 g.fillStyle=halo;g.fillRect(0,0,1280,720);
 if(!space)for(let j=0;j<21;j++){
   g.fillStyle='rgba(115,220,240,'+(.012+.012*cos(t+j))+')';
   let x=90*j-250+80*sin(t*.29+j);
   g.beginPath();g.moveTo(ax,ay);g.lineTo(x+162,720);g.lineTo(x,720);g.fill();
 }
 for(let [x,y,r,s] of specks){
   let a=x+12*sin(t*.5+s),b=(y+720-t*6*r)%720;
   g.fillStyle='rgba(207,250,255,'+(.26+.2*sin(s+t))+')';g.beginPath();g.arc(a,b,r,0,tau);g.fill();
 }
 g.globalCompositeOperation='source-over';
}
function write(text,x,y,size,align='left',colour='#f6ffff',weight=600){
 g.font=weight+' '+size+'px "Microsoft YaHei UI","Microsoft YaHei",sans-serif';g.textAlign=align;
 g.fillStyle=colour;g.fillText(text,x,y);
}
function draw(time){
 let i=Math.min(9,Math.floor(time/15)),t=time-i*15,u=t/15;
 shots.forEach((a,k)=>a.visible=i===k);
 camera.position.set(.5*sin(u*PI),.33*sin(u*tau),9.9-1.8*u);
 camera.lookAt(0,0,0);anim[i].forEach(f=>f(t,u));
 backdrop(i,t);gl.render(scene,camera);g.drawImage(gl.domElement,0,0);
 const shade=g.createLinearGradient(0,450,0,720);shade.addColorStop(0,'#01091b00');shade.addColorStop(1,'#01091be8');
 g.fillStyle=shade;g.fillRect(0,450,1280,270);
 g.save();g.shadowColor='#03111e';g.shadowBlur=10;
 const final=i===9;
 if(!final){
   g.globalAlpha=smooth(t/.95)*smooth((13.5-t)/2);
   write('0'+(i+1),64,72,22,'left','#87f4da',700);
   g.fillStyle='#7de4d4';g.fillRect(106,52,2,22);
   write(script[i][0],129,73,24,'left','#eeffff');
 }else{
   g.globalAlpha=smooth((t-5.2)/2.4);
   g.fillStyle='#020e20ae';g.fillRect(0,0,1280,720);
   write(script[i][0],640,366,82,'center','#f3fffc',700);
   write('从一颗细胞，游向一个世界',640,438,28,'center','#9decd8');
 }
 g.restore();
 const second=t>=7.7,local=t-(second?7.7:.9);
 g.save();g.globalAlpha=smooth(local/.4)*smooth((6.55-local)/.55);
 g.shadowColor='#03111e';g.shadowBlur=8;
 write(script[i][second?2:1],640,643,29,'center','#ffffff',500);g.restore();
 const fade=1-smooth(t/.73)*smooth((15-t)/.83);
 g.fillStyle='rgba(0,5,15,'+fade+')';g.fillRect(0,0,1280,720);
}
window.frameAt=t=>{draw(t);return out.toDataURL('image/jpeg',.93)};
if(!location.search.includes('render')){
 let start=performance.now();function tick(){draw((performance.now()-start)/1000%150);requestAnimationFrame(tick)}
 tick();
}
