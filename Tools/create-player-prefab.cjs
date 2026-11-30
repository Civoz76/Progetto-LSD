const fs=require('fs'),crypto=require('crypto'),assert=require('assert/strict');
const target='Assets/Prefabs/Player.prefab';if(fs.existsSync(target))throw Error('Player prefab already exists; migration must not be repeated.');
const read=p=>fs.readFileSync(p,'utf8').replace(/\r/g,'');
const parse=s=>new Map([...s.matchAll(/--- !u!(\d+) &(-?\d+)[^\n]*\n[\s\S]*?(?=--- !u!|$)/g)].map(m=>[m[2],{type:+m[1],text:m[0]}]));
const base=parse(read('Assets/Scenes/Floor100.unity'));
const go='1081',transform='1082';const components=[...base.get(go).text.matchAll(/component: \{fileID: (\d+)/g)].map(m=>m[1]);const member=new Set([go,...components]);
assert(base.get(transform).text.includes('m_Children: []'),'Player has children; expand migration first.');
const guid=crypto.randomUUID().replaceAll('-','');
const prefab=new Map;for(const id of member){const b=base.get(id);let text=b.text.replace(/\{fileID: (\d+)\}/g,(ref,n)=>n==='0'||member.has(n)?ref:'{fileID: 0}');if(id===transform)text=text.replace(/m_LocalPosition: \{[^}]+\}/,'m_LocalPosition: {x: 0, y: 0, z: 0}').replace(/m_LocalRotation: \{[^}]+\}/,'m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}').replace(/m_LocalEulerAnglesHint: \{[^}]+\}/,'m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}');prefab.set(id,{type:b.type,text});}
// Only serialize property overrides that differ from the prefab; graphics remain inherited.
function properties(text){const result=new Map;let parent='',arrayIndex=0;function put(key,v){v=v.trim();if(v.startsWith('{')&&!v.includes('fileID:'))for(const m of v.matchAll(/(\w+): ([^,}]+)/g))result.set(key+'.'+m[1],m[2].trim());else result.set(key,v);}
for(const line of text.split('\n')){let m=line.match(/^  (\w+):\s*(.*)$/);if(m){parent=m[1];arrayIndex=0;if(m[2])put(parent,m[2]);continue;}m=line.match(/^  - (\{.*\})$/);if(m){put(parent+'.Array.data['+(arrayIndex++)+']',m[1]);result.set(parent+'.Array.size',String(arrayIndex));continue;}m=line.match(/^    (\w+):\s*(.+)$/);if(m)put(parent+'.'+m[1],m[2]);}return result;}
const excluded=/^(m_ObjectHideFlags|m_CorrespondingSourceObject|m_PrefabInstance|m_PrefabAsset|m_GameObject|m_Component|m_Children|m_Father|serializedVersion)(\.|$)/;
const plans=[];function walk(d){for(const e of fs.readdirSync(d,{withFileTypes:true})){const path=d+'/'+e.name;if(e.isDirectory())walk(path);else if(path.endsWith('.unity')){let source=read(path),blocks=parse(source);if(!blocks.get('1513')?.text.includes('guid: 0885529188c2313389b0cd2e1783459f'))continue;
assert(blocks.get(transform).text.includes('m_Children: []'),path+' has Player children');const ids=[...blocks.get(go).text.matchAll(/component: \{fileID: (\d+)/g)].map(m=>m[1]);assert.deepEqual([...ids].sort(),[...components].sort(),path+' has different components');
let instance=9500000;while(blocks.has(String(instance)))instance++;
let mods=[];for(const id of member){const values=properties(blocks.get(id).text),defaults=properties(prefab.get(id).text);for(const [key,value]of values){if(excluded.test(key))continue;const rootPlacement=id===transform&&/^(m_LocalPosition|m_LocalRotation|m_LocalEulerAnglesHint)\./.test(key);if(!rootPlacement&&defaults.get(key)===value)continue;mods.push({id,key,value});}
// Prove all authored properties resolve to their previous values after inheritance.
for(const [key,value]of values)if(!excluded.test(key)){const override=mods.find(m=>m.id===id&&m.key===key);assert.equal(override?.value??defaults.get(key),value,path+' changed '+id+'.'+key);}}
const parent=blocks.get(transform).text.match(/m_Father: \{fileID: (\d+)/)[1];const children=[...blocks.get(parent).text.match(/m_Children:([\s\S]*?)m_Father:/)[1].matchAll(/fileID: (\d+)/g)].map(m=>m[1]);mods.push({id:transform,key:'m_RootOrder',value:String(children.indexOf(transform))});
let instanceText=`--- !u!1001 &${instance}\nPrefabInstance:\n  m_ObjectHideFlags: 0\n  serializedVersion: 2\n  m_Modification:\n    serializedVersion: 3\n    m_TransformParent: {fileID: ${parent}}\n    m_Modifications:\n`;
for(const m of mods){const ref=m.value.startsWith('{fileID:');instanceText+=`    - target: {fileID: ${m.id}, guid: ${guid}, type: 3}\n      propertyPath: ${m.key}\n      value: ${ref?'':m.value}\n      objectReference: ${ref?m.value:'{fileID: 0}'}\n`;}
instanceText+=`    m_RemovedComponents: []\n    m_RemovedGameObjects: []\n    m_AddedGameObjects: []\n    m_AddedComponents: []\n  m_SourcePrefab: {fileID: 100100000, guid: ${guid}, type: 3}\n`;
for(const id of member){const b=blocks.get(id);const klass=b.text.split('\n')[1];let stripped=`--- !u!${b.type} &${id} stripped\n${klass}\n  m_CorrespondingSourceObject: {fileID: ${id}, guid: ${guid}, type: 3}\n  m_PrefabInstance: {fileID: ${instance}}\n  m_PrefabAsset: {fileID: 0}\n`;if(b.type===114)stripped+=`  m_GameObject: {fileID: ${go}}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n  m_Script: ${b.text.match(/m_Script: (.*)/)[1]}\n  m_Name:\n  m_EditorClassIdentifier:\n`;source=source.replace(b.text,stripped);}
source+='\n'+instanceText;
const after=parse(source);for(const [id,b]of blocks)if(!member.has(id))assert.equal(after.get(id).text.trimEnd(),b.text.trimEnd(),path+' changed non-player object '+id);plans.push({path,source,mods});}}}walk('Assets/Scenes');assert.equal(plans.length,14);
fs.writeFileSync(target,'%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'+[...prefab.values()].map(b=>b.text).join(''));
fs.writeFileSync(target+'.meta',`fileFormatVersion: 2\nguid: ${guid}\nPrefabImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n`);
for(const plan of plans)fs.writeFileSync(plan.path,plan.source);
console.log('Created Player prefab and 14 linked scene instances. Verified inherited properties and local bindings; all non-player scene objects unchanged.');console.log('Renderer overrides: '+plans.reduce((n,p)=>n+p.mods.filter(m=>m.id==='1084').length,0));
