const fs=require('fs'),cp=require('child_process'),crypto=require('crypto');
const guid=()=>crypto.randomUUID().replaceAll('-','');
const read=p=>fs.readFileSync(p,'utf8').replaceAll('\r\n','\n');
const write=(p,s)=>fs.writeFileSync(p,s.replaceAll('\n','\r\n'));
const meta=(p,extra='')=>{const g=fs.existsSync(p+'.meta')?read(p+'.meta').match(/guid: (\w+)/)[1]:guid();write(p+'.meta',`fileFormatVersion: 2\nguid: ${g}\n${extra}`);return g;};
fs.mkdirSync('Assets/Audio/Heartbeat',{recursive:true});meta('Assets/Audio/Heartbeat','folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n');
const src='Otti/Suoni/heartbeat/heart-beats.wav';
const analysis=cp.spawnSync('ffmpeg',['-hide_banner','-i',src,'-af','silencedetect=noise=-32dB:d=0.12','-f','null','-'],{encoding:'utf8'});if(analysis.status!==0)throw Error(analysis.stderr);
const ends=[...analysis.stderr.matchAll(/silence_end: ([\d.]+)/g)].map(m=>+m[1]);
const beats=[];
for(let n=0;n<27;n++){
 const onset=ends.find(t=>t>=n+.1&&t<n+.35) ?? n+.2;
 const path=`Assets/Audio/Heartbeat/Beat${String(n+1).padStart(2,'0')}.wav`;
 const r=cp.spawnSync('ffmpeg',['-v','error','-y','-ss',String(onset-.035),'-t','0.65','-i',src,'-af','volume=0.7,atempo=1.5,apad=whole_dur=0.45,atrim=duration=0.45,afade=t=in:d=0.005,afade=t=out:st=0.43:d=0.02','-ar','44100','-ac','2','-c:a','pcm_s16le',path],{encoding:'utf8'});if(r.status!==0)throw Error(r.stderr);
 const g=meta(path);let m=read('Assets/Audio/CreatureStep.wav.meta').replace(/guid: \w+/,`guid: ${g}`).replace('forceToMono: 1','forceToMono: 0').replace('normalize: 1','normalize: 0');write(path+'.meta',m);beats.push(g);
}

console.log('Extracted 27 heartbeat variants, 0.45 seconds each.');
