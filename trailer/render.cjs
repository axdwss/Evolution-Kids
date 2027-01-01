// Offline renderer. Dependencies are installed in .tools/trailer, never needed by the game.
const fs = require('node:fs'), path = require('node:path'), {spawn} = require('node:child_process');
const {once} = require('node:events');
const { chromium } = require('../.tools/trailer/node_modules/playwright-core');
const story = require('./story.json');
const work = path.resolve(__dirname,'../logs');
const ffmpeg = path.resolve(__dirname, '../.tools/trailer/node_modules/@ffmpeg-installer/win32-x64/ffmpeg.exe');
const fps = 24;
async function main() {
  const browser = await chromium.launch({executablePath:process.env.PROGRAMFILES+'\\Google\\Chrome\\Application\\chrome.exe',
    headless:true, args:['--allow-file-access-from-files','--enable-webgl','--ignore-gpu-blocklist','--enable-unsafe-swiftshader']});
  try {
    const page=await browser.newPage({viewport:{width:1280,height:720}});
    page.on('pageerror', e=>console.error(e)); page.on('console', m=>console.log(m.text().slice(0,650)));
    await page.goto(require('node:url').pathToFileURL(path.join(__dirname,'index.html')).href+'?render');
    await page.waitForFunction(()=>window.frameAt!==undefined,null,{timeout:15000});
    const frame=async t=>Buffer.from((await page.evaluate(t=>window.frameAt(t),t)).split(',')[1],'base64');
    for(let i=0;i<story.length;i++) fs.writeFileSync(path.join(work,'shot-'+i+'.jpg'),await frame(15*i+6));
    if(process.argv.includes('--stills')) return;
    const job=spawn(ffmpeg,['-hide_banner','-loglevel','error','-y','-f','image2pipe','-framerate',String(fps),
      '-vcodec','mjpeg','-i','pipe:0','-an','-pix_fmt','yuv420p','-c:v','libx264','-crf','14',
      '-preset','veryfast','-threads','4',path.join(work,'life-master.mp4')],{stdio:['pipe','ignore','inherit']});
    const start=Date.now();
    try {
      for(let i=0;i<150*fps;i++){
        if(!job.stdin.write(await frame(i/fps)))await once(job.stdin,'drain');
        if(i%120===0)console.log('FILM',i/fps,Math.round((Date.now()-start)/1000)+'s');
      }
    } finally { job.stdin.end(); }
    if((await once(job,'close'))[0])throw Error('video encoder failed');
  } finally {await browser.close()}
}
main().catch(e=>{console.error(e);process.exitCode=1});
