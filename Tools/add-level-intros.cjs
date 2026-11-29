const fs=require('fs'),crypto=require('crypto');
const read=p=>fs.readFileSync(p,'utf8').replaceAll('\r\n','\n');
if (read('Assets/Scenes/Floor100.unity').includes('  levelIntro:')) throw Error('Intro screens already authored; edit them in Unity instead of rerunning this migration.');
const guid=crypto.randomUUID().replaceAll('-','');fs.writeFileSync('Assets/Scripts/LevelIntro.cs.meta',`fileFormatVersion: 2\nguid: ${guid}\n`);
function walk(dir){for(const e of fs.readdirSync(dir,{withFileTypes:true})){let p=dir+'/'+e.name;if(e.isDirectory())walk(p);else if(p.endsWith('.unity'))edit(p);}}
function edit(p){let s=read(p);const blocks=new Map([...s.matchAll(/--- !u!(\d+) &(\d+)\n[\s\S]*?(?=--- !u!|$)/g)].map(m=>[m[2],{type:+m[1],text:m[0]}]));
 const session=[...blocks].find(([id,b])=>b.text.includes('  resultTitle:'));if(!session)return;
 const ref=k=>session[1].text.match(new RegExp('  '+k+': \\{fileID: (\\d+)'))[1];
 const root=ref('result');const goComponents=id=>[...blocks.get(id).text.matchAll(/component: \{fileID: (\d+)\}/g)].map(m=>m[1]);
 const children=new Set();function visit(go){children.add(go);for(const c of goComponents(go)){children.add(c);let b=blocks.get(c);if(b.type===224){const childText=b.text.match(/  m_Children:([\s\S]*?)  m_Father:/)[1];for(const m of childText.matchAll(/fileID: (\d+)/g)){let cg=blocks.get(m[1]).text.match(/m_GameObject: \{fileID: (\d+)\}/)[1];visit(cg);}}}}visit(root);
 const map=new Map();let next=9100000;for(const id of children){while(blocks.has(String(next)))next++;map.set(id,String(next++));}
 const rootRect=goComponents(root).find(id=>blocks.get(id).type===224);const parent=blocks.get(rootRect).text.match(/m_Father: \{fileID: (\d+)\}/)[1];
 const controller=String(next++),imageGO=String(next++),imageRect=String(next++),imageCanvas=String(next++),image=String(next++);
 const remap=text=>text.replace(/(&|fileID: )(\d+)/g,(m,prefix,id)=>prefix+(map.get(id)||id));
 const cloned=new Map([...children].map(id=>[id,remap(blocks.get(id).text)]));
 cloned.set(root,cloned.get(root).replace('m_Name: Result and Pause','m_Name: Level Intro').replace('  m_Layer:',`  - component: {fileID: ${controller}}\n  m_Layer:`));
 cloned.set(rootRect,cloned.get(rootRect).replace('  m_Father:',`  - {fileID: ${imageRect}}\n  m_Father:`));
 function componentGO(id){return blocks.get(id).text.match(/m_GameObject: \{fileID: (\d+)\}/)[1];}
 function rectFor(id){return goComponents(componentGO(id)).find(i=>blocks.get(i).type===224);}
 function layout(id,x,y,w,h){let b=cloned.get(id);b=b.replace(/m_AnchoredPosition: \{[^\n]+\}/,`m_AnchoredPosition: {x: ${x}, y: ${y}}`).replace(/m_SizeDelta: \{[^\n]+\}/,`m_SizeDelta: {x: ${w}, y: ${h}}`);cloned.set(id,b);}
 layout(rectFor(ref('resultTitle')),0,350,1600,110);layout(rectFor(ref('resultBody')),-390,-10,780,480);
 layout(rectFor(ref('resultButton')),-250,-390,440,90);layout(rectFor(ref('homeButton')),250,-390,440,90);
 let body=cloned.get(ref('resultBody')).replace(/  m_text:.*\n/,'  m_text: Find the stairs. Keep moving. Stay alive.\n').replace(/m_fontSize: [\d.]+/,'m_fontSize: 28').replace(/m_fontSizeBase: [\d.]+/,'m_fontSizeBase: 28').replace(/m_HorizontalAlignment: \d+/,'m_HorizontalAlignment: 1').replace(/m_VerticalAlignment: \d+/,'m_VerticalAlignment: 256').replace(/m_enableAutoSizing: \d/,'m_enableAutoSizing: 1').replace(/m_fontSizeMin: [\d.]+/,'m_fontSizeMin: 20').replace(/m_fontSizeMax: [\d.]+/,'m_fontSizeMax: 28');cloned.set(ref('resultBody'),body);
 for(const [id,b] of cloned){if(b.includes('m_Name: Result eyebrow')){let textId=goComponents(id).find(c=>blocks.get(c).text.includes('  m_text:'));if(textId){cloned.set(textId,cloned.get(textId).replace(/  m_text:.*\n/,'  m_text: LEVEL BRIEFING\n'));layout(rectFor(textId),0,450,1600,50);}}}
 cloned.set(ref('resultButtonLabel'),cloned.get(ref('resultButtonLabel')).replace(/  m_text:.*\n/,'  m_text: SHOW TEXT\n'));
 const imageTemplate=[...children].find(id=>blocks.get(id).text.includes('guid: fe87c0e1cc204ed48ad3b37840f39efc'));
 let imageBlock=blocks.get(imageTemplate).text.replace(/&\d+/,`&${image}`).replace(/m_GameObject: \{fileID: \d+\}/,`m_GameObject: {fileID: ${imageGO}}`).replace(/m_Color: \{[^\n]+\}/,'m_Color: {r: 1, g: 1, b: 1, a: 1}').replace('m_RaycastTarget: 1','m_RaycastTarget: 0').replace('m_PreserveAspect: 0','m_PreserveAspect: 1');
 let imageTransform=cloned.get(rectFor(ref('resultBody'))).replace(/&\d+/,`&${imageRect}`).replace(/m_GameObject: \{fileID: \d+\}/,`m_GameObject: {fileID: ${imageGO}}`).replace(/m_AnchoredPosition: \{[^\n]+\}/,'m_AnchoredPosition: {x: 440, y: -10}').replace(/m_SizeDelta: \{[^\n]+\}/,'m_SizeDelta: {x: 640, y: 480}');
 const extra=`--- !u!1 &${imageGO}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  serializedVersion: 6
  m_Component:
  - component: {fileID: ${imageRect}}
  - component: {fileID: ${imageCanvas}}
  - component: {fileID: ${image}}
  m_Layer: 5
  m_Name: Illustration
  m_TagString: Untagged
  m_Icon: {fileID: 0}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
${imageTransform}--- !u!222 &${imageCanvas}
CanvasRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: ${imageGO}}
  m_CullTransparentMesh: 1
${imageBlock}--- !u!114 &${controller}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: ${map.get(root)}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: ${guid}, type: 3}
  m_Name:
  m_EditorClassIdentifier:
  message: Find the stairs. Keep moving. Stay alive.
  charactersPerSecond: 30
  title: {fileID: ${map.get(ref('resultTitle'))}}
  body: {fileID: ${map.get(ref('resultBody'))}}
  buttonLabel: {fileID: ${map.get(ref('resultButtonLabel'))}}
  illustration: {fileID: ${image}}
  continueButton: {fileID: ${map.get(ref('resultButton'))}}
  backButton: {fileID: ${map.get(ref('homeButton'))}}
  session: {fileID: ${session[0]}}
`;
 s=s.replace(blocks.get(parent).text,blocks.get(parent).text.replace('  m_Father:',`  - {fileID: ${map.get(rootRect)}}\n  m_Father:`));
 s=s.replace(session[1].text,session[1].text.replace('  home:',`  levelIntro: {fileID: ${controller}}\n  home:`));
 s+='\n'+[...cloned.values()].join('')+extra;
 const ids=[...s.matchAll(/^--- !u!\d+ &(\d+)/gm)].map(m=>m[1]);if(ids.length!==new Set(ids).size)throw Error('Duplicate IDs');
 fs.writeFileSync(p,s.replaceAll('\n','\r\n'));console.log('Authored intro: '+p);
}
walk('Assets/Scenes');
