// Le rayon tracteur des corvettes : où il se pose, sa limite, son module. node essais/rayon.js <dossier d'une sauvegarde qui contient une corvette>
// PHOTOS=<dossier> garde une image de chaque étape.
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process');
(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'rt-')),D=path.join(T,'st_1');fs.mkdirSync(D);
for(const f of fs.readdirSync(process.argv[2]).filter(f=>/^(mf_)?save\d*\.hg$/.test(f))){fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));fs.chmodSync(path.join(D,f),0o644)}
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(T,'copies'),'--sans-fenetre','--rester']),url=await new Promise(r=>s.stdout.on('data',d=>r(String(d).trim())));
const b=await chromium.launch({args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage({locale:'fr-FR',reducedMotion:'reduce',viewport:{width:1440,height:900}}),err=[];await require('./menu')(p);p.on('pageerror',e=>err.push(e.message));p.setDefaultTimeout(20000);
let ko=0;const ok=(n,v)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n)};
const cle=()=>new URL(url).hash.slice(1),id=()=>p.evaluate(async k=>(await(await fetch('/api/parties',{headers:{'X-Cle':k}})).json()).dossiers,cle());
// la partie telle que l'éditeur la relit sur le disque
const relire=()=>p.evaluate(async k=>{const h={headers:{'X-Cle':k}},l=JSON.stringify(await(await fetch('/api/parties',h)).json()),i=l.match(/"id":"([^"]+)"/)[1],j=await(await fetch('/api/partie/'+encodeURIComponent(i),h)).json();
 const d=j.partie||j.donnees||j,P=(d.ActiveContext==='Season'?d.ExpeditionContext:d.BaseContext).PlayerStateData,b=P.PersistentPlayerBases.find(b=>b.BaseType.PersistentBaseTypes==='PlayerShipBase'),n=+b.UserData,s=P.ShipOwnership[n];
 return{n,objets:b.Objects,tech:s.Inventory_TechOnly.Slots.map(x=>[x.Id,x.AddedAutomatically]),pieces:lireCorvette(P,n)}},cle());
try{
await p.goto(url);await p.waitForSelector('body.ouvert');
const L=p.locator('#nav [data-l]');for(let i=0;i<await L.count();i++){await L.nth(i).click();if(await p.locator('[data-a=atelier]').count())break}
await p.click('[data-a=atelier]');await p.waitForSelector('#atv canvas');await p.waitForSelector('#atk button');
const nombre=async()=>+(await p.innerText('#at_nb')).match(/\d+/)[0],genre=n=>p.selectOption('#atc',{label:n}),piece=id=>p.click(`[data-atp=${id}]`);
const photo=async n=>process.env.PHOTOS&&(await p.waitForTimeout(600),await p.screenshot({path:path.join(process.env.PHOTOS,n+'.jpg'),type:'jpeg',quality:80}));
// Promène la souris jusqu'à un point de pose, puis clique
const poser=async(nom,tours=0)=>{const bb=await p.locator('#atv').boundingBox();for(let y=.2;y<.85;y+=.1)for(let x=.3;x<.78;x+=.08){await p.mouse.move(bb.x+bb.width*x,bb.y+bb.height*y);if(!/Approche/.test(await p.innerText('#at_n'))){for(let i=0;i<tours;i++)await p.keyboard.press('r');if(nom)await photo(nom);await p.mouse.down();await p.mouse.up();await p.waitForTimeout(150);return true}}return false};
const av=await relire(),deja=av.pieces.filter(x=>x.id==='B_MAG_1X1').length,compter=l=>l.filter(o=>o.ObjectID==='^B_MAG_1X1').length,module=t=>t.some(([id])=>id.includes('CV_TRACT1'));
const R=await p.evaluate(P=>{const d={u:[0,1,0],a:[0,0,1],c:0},h=(id,y,z=0,x=0)=>({id,p:[x,y,z],...d}),T=[[{id:'B_MAG_1X1',p:[0,0,0],...d}]],l=P=>places(P,T),un=[h('B_HAB1_A',3)],L=l(un),pose=q=>[...un,q.N[0]],toit=L.find(q=>q.n[1]===1),sol=L.find(q=>q.n[1]===-1),mur=L.find(q=>q.n[0]);
 const M=MESH.Corvette,boite=q=>{const b=[1/0,1/0,1/0,-1/0,-1/0,-1/0];for(const [n,m,,i] of assemblerCorvette(M,pose(q)))if(i===1)for(const [,g,...k] of M.m[n]){const v=new Int16Array(Uint8Array.from(atob(M.g[g][0]),c=>c.charCodeAt()).buffer),w=k.length?multiplier(m,k):m;for(let j=0;j<v.length;j+=3)[0,4,8].forEach((r,a)=>{const x=(w[r]*v[j]+w[r+1]*v[j+1]+w[r+2]*v[j+2])/1000+w[r+3];b[a]=Math.min(b[a],x);b[a+3]=Math.max(b[a+3],x)})}return b.map(x=>+x.toFixed(2))};
 const hab=[[{id:'B_HAB1_A',p:[0,0,0],...d}]];
 return{n:L.length,murs:L.filter(q=>!q.n[1]).length,versDedans:L.filter(q=>!q.n[1]).every(q=>q.n.every((v,k)=>k===1||v===-q.N[0].a[k])),toit:toit?.N[0].p,sol:sol?.N[0].p,boites:[toit,sol,mur].map(boite),
  empiles:l([h('B_HAB1_A',3),h('B_HAB1_A',6)]).length,cote:l([h('B_HAB1_A',3),h('B_HAB1_A',3,6)]).length,long:l([h('B_HAB_A',3)]).length,pris:l(pose(toit)).length,fenetre:l([...un,places(un,[[{id:'B_WALL_WIND0',p:[0,0,0],...d}]])[0].N[0]]).length,
  bouche:[toit,sol,mur].map(q=>places(un,hab).length-places(pose(q),hab).length),tourelle:l([...un,places(un,[[{id:'B_TUR_A',p:[0,0,0],...d}]]).find(q=>q.n[1]===1).N[0]]).filter(q=>q.n[1]===1).length,
  suit:[toit,sol,mur].map(q=>contenu(pose(q),[0])+''),seul:reliees([h('B_LND_A',0),...pose(toit)],reseau([h('B_LND_A',0),...pose(toit)])).size,tourne:l([{id:'B_HAB1_A',p:[0,3,0],u:[0,1,0],a:[1,0,0],c:0}]).length,
  ici:P.filter(x=>x.id==='B_MAG_1X1').every((x,_,T)=>libresI(P.filter(y=>y!==x))(x))}},av.pieces);console.log(JSON.stringify(R));
ok('quatre parois, le toit et le plancher',R.n===6&&R.murs===4&&R.versDedans);ok('au toit et sous le plancher, à la hauteur du jeu',R.toit+''==='0,4.5,0'&&R.sol+''==='0,1.5,0');
ok('le modèle est du bon côté',R.boites[0][4]>6.5&&R.boites[0][1]>5&&R.boites[1][1]<2.5&&R.boites[1][4]<4);
ok('jamais entre deux habitacles',R.empiles===10&&R.cote===10);ok('un habitacle long en porte dix',R.long===10);ok('une face ne sert qu’une fois',R.pris===5&&R.fenetre===5&&R.tourelle===0);ok('rien ne se pose devant',R.bouche.every(n=>n>0));
ok('il suit son habitacle',R.suit.every(x=>x==='1')&&R.seul===3);ok('habitacle tourné aussi',R.tourne===6);ok('ceux de la corvette sont à leur place',R.ici);
// Dans l'atelier
if(await p.getAttribute('[data-a=at_sym]','aria-pressed')!=='false'&&await p.getAttribute('[data-a=at_sym]','aria-checked')!=='false')await p.click('[data-a=at_sym]');await genre('Accès');ok('son nom du jeu',/^Rayon tracteur/.test(await p.innerText('[data-atp=B_MAG_1X1]')));await piece('B_MAG_1X1');await p.waitForTimeout(100);let n=await nombre();
for(let i=deja;i<4;i++){ok('posé '+(i+1),await poser(i===deja?'fantome':'')&&await nombre()===++n)}
ok('quatre : la pose s’arrête',!await p.locator('[data-a=at_stop]').count());await photo('quatre');ok('il est grisé',await p.locator('[data-atp=B_MAG_1X1].lim').count()===1);await piece('B_MAG_1X1');ok('et refusé',!await p.locator('[data-a=at_stop]').count()&&/quatre rayons tracteurs/.test(await p.innerText('#msg')));
await p.hover('[data-atp=B_MAG_1X1]');const inf=await p.innerText('#atinfo');ok('son infobulle : usage, pose, limite, module',/collecte/.test(inf)&&/sous le plancher/.test(inf)&&/quatre/.test(inf)&&/Module apporté/.test(inf));
await p.click('[data-a=revoir]');await p.waitForSelector('dialog[open]');await p.click('[data-a=ecrire]');await p.waitForFunction(()=>!document.getElementById('dlg').open||/Rien/.test(document.getElementById('dt').textContent),null,{timeout:30000});ok('enregistrée',!await p.locator('dialog[open]').count());
const ap=await relire();ok('les quatre sont écrits, avec leur module',compter(ap.objets)===4&&module(ap.tech));ok('même forme que les pièces du jeu',ap.objets.every(o=>Object.keys(o)+''===Object.keys(av.objets[0])+''));ok('les pièces d’avant n’ont pas bougé',av.objets.every(o=>ap.objets.some(q=>JSON.stringify(q)===JSON.stringify(o))));
ok('chacun à sa place après relecture',await p.evaluate(P=>P.every((x,i)=>genreI(x.id)!=='T'||libresI(P.filter((_,j)=>j!==i))(x)),ap.pieces));
}catch(e){ko++;console.log('ARRÊT',e.message.slice(0,500));await p.screenshot({path:'/tmp/rt-arret.png'})}
console.log('erreurs page',err);console.log('échecs',ko+err.length);await b.close();s.kill();process.exit(ko+err.length?1:0)})();
