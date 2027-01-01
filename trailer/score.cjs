// Original 80 bpm score, with a 5-bar phrase for each chapter.
const fs=require('node:fs'), path=require('node:path');
const base=path.join(__dirname,'../logs'),R=44100,N=150*R;
const l=new Float32Array(N),r=new Float32Array(N),voice=new Float32Array(N);
const {sin,cos,PI,exp,tanh}=Math, TAU=PI*2;
let seed=98231;
function rand(){return (seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296}
function note(start,n,amp,pan,len,kind){
  let j=Math.floor(start*R),freq=440*2**((n-69)/12),w=freq*TAU/R,p=Math.sqrt(pan),q=Math.sqrt(1-pan);
  for(let k=0;k<len*R&&j<N;k++,j++){
    const t=k/R,x=k*w;
    let a;
    if(kind===0) a=(sin(x)+.42*sin(x*1.003)+.23*sin(x*2+.24*sin(4*t)))*sin(PI*t/len)**2;
    if(kind===1) a=(sin(x+.85*exp(-t*6)*sin(3*x))+.15*sin(x*2.01))*exp(-2*t)*(1-exp(-t*130))*Math.min(1,(len-t)*4);
    if(kind===2) a=sin(x*(1+.05*t))*sin(PI*t/len)**3;
    l[j]+=amp*a*q;r[j]+=amp*a*p;
  }
}
const chords=[[38,45,53,60,64],[34,41,53,57,62],[41,48,55,57,64],[36,43,52,55,62],[38,45,53,57,65],
 [43,50,58,62,69],[34,41,53,60,65],[36,43,55,60,64],[41,48,57,64,67],[41,48,57,60,65]];
const seq=[0,1,2,3,4, 1,2,3,5,4, 5,1,0,3,4, 1,6,2,7,8, 0,2,6,3,4, 1,5,2,3,4, 5,6,2,3,7, 2,6,8,7,9, 0,1,5,6,3, 2,6,3,7,9];
for(let i=0;i<50;i++){
 let c=chords[seq[i]],baseTime=3*i,bright=i>=15&&i<40;
 c.forEach((n,j)=>note(baseTime+j*.046,n,j===0?.088:.048,.2+.16*j,5.8,0));
 const pat=bright?[2,3,4,3,2,4]:[3,4,2];
 if(i<49)pat.forEach((j,k)=>{
   const t=baseTime+(bright?[0,.375,.75,1.5,2.25,2.625]:[0,.75,2.25])[k],n=c[j]+(k%3===0?12:0);
   note(t,n,.065+rand()*.034,.25+rand()*.5,2.7,1);
   note(t+.5625,n,.021,.36,2.1,1);
 });
 if(i%5===0||i===49)note(baseTime,c[4]+12,.108,.46,4,1);
 if(i>=5&&i<46)for(let j=0;j<3;j++)note(baseTime+rand()*2.8,76+rand()*19,.011,rand(),.15+rand()*.4,2);
}
const cues=require(path.join(base,'cues.json'));
for(let i=0;i<cues.length;i++){
 const [start,rate,duration]=cues[i], pcm=fs.readFileSync(path.join(base,'line-'+(i+1)+'.pcm'));
 let peak=100;
 for(let j=0;j<pcm.length;j+=2)peak=Math.max(peak,Math.abs(pcm.readInt16LE(j)));
 for(let j=0;j<duration*R-3;j++){
   let p=j*rate/R,k=Math.floor(p),f=p-k;
   voice[Math.floor(start*R)+j]=(.74/peak)*((1-f)*pcm.readInt16LE(k*2)+f*pcm.readInt16LE(k*2+2));
 }
}
const result=Buffer.alloc(4*N);
let brown=0,swirl=0;
for(let i=0;i<N;i++){
 let t=i/R;
 brown=brown*.993+(rand()-.5)*.007;
 swirl=swirl*.94+(rand()-.5)*.06;
 let wave=(.25+.75*cos(PI*t/15)**28)*(brown+.32*swirl);
 const fade=Math.min(1,t*1.6,(150-t)*.42);
 for(let k=0;k<2;k++)result.writeInt16LE(Math.round(32100*fade*tanh(voice[i]*1.35+wave+(k?l[i]:r[i])*.76)),i*4+2*k);
}
fs.writeFileSync(path.join(base,'music.pcm'),result);
