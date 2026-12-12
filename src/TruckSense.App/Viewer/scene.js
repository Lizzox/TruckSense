import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';

const canvas = document.querySelector('#scene');
const send = data => window.chrome?.webview?.postMessage(data);
function fail(error) { const message=String(error?.message||error); const el=document.querySelector('#error');el.textContent='3D-Modell konnte nicht geladen werden.';el.style.display='block';send({type:'error',message}); }
window.addEventListener('error', e=>fail(e.error||e.message));
window.addEventListener('unhandledrejection', e=>fail(e.reason));

try {
const renderer = new THREE.WebGLRenderer({canvas,antialias:true,alpha:false,powerPreference:'high-performance'});
renderer.setPixelRatio(Math.min(window.devicePixelRatio,2));
renderer.setClearColor(0x101010,1);
renderer.toneMapping=THREE.ACESFilmicToneMapping; renderer.toneMappingExposure=.88;
renderer.outputColorSpace=THREE.SRGBColorSpace;
const scene=new THREE.Scene();
const camera=new THREE.PerspectiveCamera(33,1,.05,60);camera.position.set(0,0,9.3);
const model=new THREE.Group();scene.add(model);
scene.add(new THREE.HemisphereLight(0xffffff,0x444444,1.05));
for(const [color,power,x,y,z] of [[0xfffaf2,2.5,-4,6,6],[0xffffff,1.1,5,1,5],[0xffffff,2,2,5,-4]]){
 const lamp=new THREE.DirectionalLight(color,power);lamp.position.set(x,y,z);scene.add(lamp);
}
const room=new RoomEnvironment();const pmrem=new THREE.PMREMGenerator(renderer);
const environment=pmrem.fromScene(room,.05);scene.environment=environment.texture;scene.environmentIntensity=.65;room.dispose();pmrem.dispose();
const controls=new Map(),lightMaterials=[],playerLights=[];
let state={connected:false,input:null,output:null},visible=true,frame=0,last=0,ready=false;
let yaw=-.32,pitch=.22,targetYaw=-.32,targetPitch=.22,zoom=1.12,targetZoom=1.12;
const follow=(a,b,dt,speed=15)=>a+(b-a)*(1-Math.exp(-speed*dt));
const finite=(value,fallback=0)=>Number.isFinite(value)?value:fallback;
const neutralColor=new THREE.Color('#303030'),liveColor=new THREE.Color();
const playerOn=new THREE.Color('#ffffff'),playerOff=new THREE.Color('#202020');

const gltf=await new GLTFLoader().loadAsync('./dualsense.glb');
gltf.scene.updateMatrixWorld(true);
let meshCount=0,triangleCount=0;
gltf.scene.traverse(object=>{
 if(!object.isMesh)return;
 meshCount++;triangleCount+=(object.geometry.index?.count||object.geometry.attributes.position.count)/3;
 const geometry=object.geometry.clone();geometry.applyMatrix4(object.matrixWorld);
 let material=object.material.clone();const name=material.name;
 const part=object.userData.control;
 if(['front_body','VRayMtl55'].includes(name)&&!/^(ps-mount|mute-mount|white-shell-detail)/.test(object.name)){
  material.color.set('#d6d6d0');material.metalness=.02;material.roughness=.48;
 }else if(['front_body.001','front_body.002','VRayMtl33','VRayMtl37'].includes(name)){
  material.color.set(name==='VRayMtl33'?'#252525':'#141414');material.metalness=.02;material.roughness=.6;
 }
 if(/^(ps-mount|mute-mount|white-shell-detail)/.test(object.name)){material.color.set('#161616');material.metalness=0;}
 if(name==='Material.002'){material=new THREE.MeshPhysicalMaterial({color:'#9b9e98',metalness:0,roughness:.31,clearcoat:.5,clearcoatRoughness:.2});}
 if(name==='Material.008'){material.color.set('#303030');material.emissive.set('#000000');material.emissiveIntensity=.9;lightMaterials.push(material);}
 if(name==='Material.010'){material.color.set('#242424');material.emissive.set('#000000');material.emissiveIntensity=0;}
 if(material.map) material.map.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());
 if(material.transparent){material.depthWrite=false;material.polygonOffset=true;material.polygonOffsetFactor=-1;}
 const mesh=new THREE.Mesh(geometry,material);mesh.name=object.name;
 if(object.name.includes('lights__player-indicator')){
  geometry.computeBoundingBox();const box=geometry.boundingBox,center=box.getCenter(new THREE.Vector3());
  for(let i=0;i<5;i++){
   const ledMaterial=new THREE.MeshBasicMaterial({color:'#202020',toneMapped:false});
   const led=new THREE.Mesh(new THREE.BoxGeometry(.075,.027,.014),ledMaterial);
   led.position.set(center.x+(i-2)*.13,center.y,box.max.z+.014);model.add(led);playerLights.push(ledMaterial);
  }
  geometry.dispose();material.dispose();return;
 }
 if(part&&part!=='lights'){
  if(!controls.has(part)){const group=new THREE.Group();controls.set(part,group);model.add(group);}
  controls.get(part).add(mesh);
 }else model.add(mesh);
});

for(const [id,group]of controls){
 const box=new THREE.Box3().setFromObject(group);const pivot=box.getCenter(new THREE.Vector3());
 if(id.endsWith('-stick'))pivot.z=.74;
 if(id==='l2'||id==='r2'){pivot.y=box.max.y-.1;pivot.z=box.max.z-.1;}
 for(const mesh of group.children){mesh.geometry.translate(-pivot.x,-pivot.y,-pivot.z);mesh.userData.emissive=mesh.material.emissive?.clone();}
 group.position.copy(pivot);group.userData.rest=pivot.clone();group.userData.depth=0;
}
const required=['left-stick','right-stick','l2','r2','cross','circle','square','triangle'];
if(required.some(id=>!controls.has(id)))throw Error('Modell enthält nicht alle beweglichen Teile.');

// Dark, geometric legends on the real cap surfaces; these move with their 3D groups.
for(const id of ['triangle','square','circle','cross','up','down','left','right']){
 const group=controls.get(id);if(!group)continue;
 const box=new THREE.Box3();for(const mesh of group.children){mesh.geometry.computeBoundingBox();box.union(mesh.geometry.boundingBox);}
 const center=box.getCenter(new THREE.Vector3()),radius=['triangle','square','circle','cross'].includes(id)?.105:.075;
 let points=[],closed=false;
 if(id==='circle'){points=Array.from({length:48},(_,i)=>[Math.cos(i/48*Math.PI*2)*radius,Math.sin(i/48*Math.PI*2)*radius]);closed=true;}
 else if(id==='triangle'){points=[[0,radius],[-radius,-radius*.8],[radius,-radius*.8]];closed=true;}
 else if(id==='square'){points=[[-radius,radius],[radius,radius],[radius,-radius],[-radius,-radius]];closed=true;}
 else if(id==='cross'){points=[[-radius,-radius],[radius,radius],[-radius,radius],[radius,-radius]];}
 else {points=[[-radius,-radius*.4],[0,radius*.7],[radius,-radius*.4]];const angle={up:0,right:-Math.PI/2,down:Math.PI,left:Math.PI/2}[id];points=points.map(([x,y])=>[x*Math.cos(angle)-y*Math.sin(angle),x*Math.sin(angle)+y*Math.cos(angle)]);}
 const geometry=new THREE.BufferGeometry().setFromPoints(points.map(([x,y])=>new THREE.Vector3(center.x+x,center.y+y,box.max.z+.009)));
 const ink=new THREE.LineBasicMaterial({color:'#454943',transparent:true,opacity:.95,depthTest:true,toneMapped:false});
 const legend=id==='cross'?new THREE.LineSegments(geometry,ink):closed?new THREE.LineLoop(geometry,ink):new THREE.Line(geometry,ink);
 group.add(legend);
}

// The imported mesh is real geometry; a procedural floor shadow grounds it without an image dependency.
const shadowCanvas=document.createElement('canvas');shadowCanvas.width=128;shadowCanvas.height=128;
const context=shadowCanvas.getContext('2d');const radial=context.createRadialGradient(64,64,5,64,64,64);radial.addColorStop(0,'rgba(0,0,0,.65)');radial.addColorStop(1,'rgba(0,0,0,0)');context.fillStyle=radial;context.fillRect(0,0,128,128);
const shadow=new THREE.Mesh(new THREE.PlaneGeometry(6.6,2.1),new THREE.MeshBasicMaterial({map:new THREE.CanvasTexture(shadowCanvas),transparent:true,depthWrite:false}));shadow.position.set(0,-1.62,-1.5);scene.add(shadow);

function resize(){const w=Math.max(1,canvas.clientWidth),h=Math.max(1,canvas.clientHeight);renderer.setSize(w,h,false);camera.aspect=w/h;camera.updateProjectionMatrix();camera.position.z=camera.aspect<1.45?9.6:7.9;}
new ResizeObserver(resize).observe(canvas);resize();
function pressed(id,input){const names={triangle:'△',square:'□',circle:'○',cross:'×',up:'↑',down:'↓',left:'←',right:'→',l1:'L1',r1:'R1',create:'Create',options:'Options',ps:'PS',mute:'Mic',touchpad:'Touchpad'};return(input?.Buttons||'').split('  ').includes(names[id]);}
function tick(time){
 frame=0;if(!visible||document.hidden)return;
 const dt=Math.min(.05,last?(time-last)/1000:1/60);last=time;
 yaw=follow(yaw,targetYaw,dt,10);pitch=follow(pitch,targetPitch,dt,10);zoom=follow(zoom,targetZoom,dt,10);
 model.rotation.set(pitch,yaw,0);model.scale.setScalar(zoom);
 const input=state.connected?state.input:null;
 for(const[id,group]of controls){
  if(id.endsWith('-stick')){const left=id==='left-stick';group.rotation.x=follow(group.rotation.x,finite(left?input?.Ly:input?.Ry)*.24,dt,22);group.rotation.y=follow(group.rotation.y,finite(left?input?.Lx:input?.Rx)*.24,dt,22);}
  else if(id==='l2'||id==='r2'){group.rotation.x=follow(group.rotation.x,-finite(id==='l2'?input?.L2:input?.R2)*.38,dt,20);}
  else {const on=pressed(id,input);group.userData.depth=follow(group.userData.depth,on?-.035:0,dt,24);group.position.z=group.userData.rest.z+group.userData.depth;
   for(const mesh of group.children)if(mesh.material?.emissive){mesh.material.emissive.copy(on?liveColor.set('#8eaf5a'):mesh.userData.emissive||neutralColor);mesh.material.emissiveIntensity=on ? .45 : 0;}
  }
 }
 if(state.output&&state.connected)liveColor.setRGB(state.output.Red/255,state.output.Green/255,state.output.Blue/255,THREE.SRGBColorSpace);else liveColor.copy(neutralColor);
 for(const material of lightMaterials){material.color.lerp(liveColor,1-Math.exp(-18*dt));material.emissive.copy(material.color);}
 const playerMask=state.connected?(state.output?.PlayerLeds||0)&31:0;
 for(let i=0;i<playerLights.length;i++)playerLights[i].color.lerp((playerMask&(1<<i))?playerOn:playerOff,1-Math.exp(-40*dt));
 renderer.render(scene,camera);frame=requestAnimationFrame(tick);
}
function resume(){if(!frame&&ready&&visible&&!document.hidden){last=0;frame=requestAnimationFrame(tick);}}
window.chrome?.webview?.addEventListener('message',e=>{const message=e.data;if(message.type==='state'){state=message;visible=message.visible!==false;}else if(message.type==='visibility')visible=!!message.visible;if(!visible&&frame){cancelAnimationFrame(frame);frame=0;}resume();});
document.addEventListener('visibilitychange',()=>{if(document.hidden&&frame){cancelAnimationFrame(frame);frame=0;}resume();});
let drag=null;
canvas.addEventListener('pointerdown',e=>{if(e.button!==0)return;drag={x:e.clientX,y:e.clientY,yaw:targetYaw,pitch:targetPitch};canvas.setPointerCapture(e.pointerId);});
canvas.addEventListener('pointermove',e=>{if(!drag)return;targetYaw=drag.yaw+(e.clientX-drag.x)*.009;targetPitch=THREE.MathUtils.clamp(drag.pitch+(e.clientY-drag.y)*.009,-1.25,1.25);});
canvas.addEventListener('pointerup',()=>drag=null);canvas.addEventListener('pointercancel',()=>drag=null);
canvas.addEventListener('wheel',e=>{e.preventDefault();targetZoom=THREE.MathUtils.clamp(targetZoom-e.deltaY*.0007,.7,1.35);},{passive:false});
function reset(){targetYaw=-.32;targetPitch=.22;targetZoom=1.12;}
canvas.addEventListener('dblclick',reset);document.querySelector('#reset').addEventListener('click',reset);
let angle=0;document.querySelector('#angle').addEventListener('click',()=>{angle=(angle+1)%3;targetYaw=[-.30,0,Math.PI][angle];targetPitch=[.19,0,-.15][angle];});
canvas.addEventListener('keydown',e=>{if(e.key==='Home')reset();else if(e.key==='ArrowLeft')targetYaw-=.15;else if(e.key==='ArrowRight')targetYaw+=.15;else if(e.key==='ArrowUp')targetPitch=Math.max(-1.25,targetPitch-.1);else if(e.key==='ArrowDown')targetPitch=Math.min(1.25,targetPitch+.1);else return;e.preventDefault();});
ready=true;resume();send({type:'ready',meshes:meshCount,triangles:Math.round(triangleCount)});
}catch(error){fail(error);}
