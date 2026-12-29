// Atelier de corvettes (lot 8), de la page au fichier : créer une corvette, la repeindre, l'enregistrer, vérifier le reste de la partie.
// node essais/assemblage.js <dossier contenant save5.hg et mf_save5.hg>. Marche sous Windows et sous Linux.
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process');(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'as-')),D=path.join(T,'st_1');fs.mkdirSync(D);for(const f of['save5.hg','mf_save5.hg'])fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':x??'')};
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(T,'d','copies'),'--sans-fenetre','--rester'],{env:{...process.env,EDITEUR_ESSAI_DOSSIER:path.join(T,'coin'),LOCALAPPDATA:path.join(T,'local'),EDITEUR_ESSAI_V1:path.join(T,'v1'),...(process.platform==='win32'?{}:{EDITEUR_ESSAI_LIAISON:path.join(T,'commun')})}});
const url=await new Promise((r,n)=>{s.stdout.on('data',d=>r(String(d).trim()));s.on('exit',c=>n(Error('programme arrêté, code '+c)));setTimeout(()=>n(Error('pas d’adresse')),30000)}).catch(e=>{console.log('ARRÊT',e.message);process.exit(1)});
const[base,cle]=url.split('/#'),lire=async()=>{const h={headers:{'X-Cle':cle}},l=await(await fetch(base+'/api/parties',h)).json();return(await(await fetch(base+'/api/partie/'+l.parties[0].id,h)).json()).donnees.BaseContext.PlayerStateData};
const b=await chromium.launch(process.env.NAVIGATEUR?{channel:process.env.NAVIGATEUR}:{args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage({reducedMotion:'reduce',locale:'fr-FR',viewport:{width:1400,height:900}});p.setDefaultTimeout(45000);p.on('pageerror',e=>ok('erreur de page',false,e.message));await require('./menu')(p);
const J=JSON.stringify,corvettes=P=>P.PersistentPlayerBases.filter(x=>x.BaseType.PersistentBaseTypes==='PlayerShipBase'),autres=(A,P,permis)=>{const l=Object.keys(P).filter(k=>!permis.includes(k)&&J(A[k])!==J(P[k]));ok('rien d’autre n’a bougé',!l.length,l.join())};
const enregistrer=async()=>{await p.click('[data-a=revoir]');await p.waitForSelector('dialog [data-a=ecrire]');const t=await p.innerText('dialog');await p.click('dialog [data-a=ecrire]');await p.waitForFunction(()=>!document.getElementById('dlg').open||/Rien/.test(document.getElementById('dt').textContent),null,{timeout:30000});ok('enregistré',!await p.locator('dialog[open]').count(),t);return t};
const peindre=async(t,f)=>{if(!await p.locator('[data-att]').count())await p.click('[data-a=at_couleurs]');await p.click(`[data-att="${t}"]`);await p.click(`[data-atf="${f}"]`)};
const valable=P=>p.evaluate(l=>verifierCorvette(l).err.length,P.Objects.map(o=>({id:o.ObjectID.slice(1),p:o.Position,u:o.Up,a:o.At,c:o.UserData})));
try{
const A=await lire(),a0=corvettes(A)[0];await p.goto(url);await p.waitForSelector('body.ouvert');
// Une corvette toute neuve
await p.click('#nav [data-groupe=vaisseaux]');await p.click('#l_ship [data-a=corvetteNeuve]');await p.waitForSelector('#atk button');await p.waitForFunction(()=>/\b9 pi/.test(document.querySelector('#at_nb')?.textContent));ok('corvette neuve dans l’atelier',true);
ok('résumé de la création',/Nouvelle corvette/.test(await enregistrer()));
let P=await lire();const n=corvettes(P).at(-1),i=n.UserData,s=P.ShipOwnership[i];
ok('sa base, à la fin de la liste',corvettes(P).length===corvettes(A).length+1&&P.PersistentPlayerBases.at(-1).UserData===i&&n.Objects.length===10&&n.Objects[0].ObjectID==='^U_PARAGON');
ok('son vaisseau',/BIGGS\.SCENE/.test(s.Resource.Filename)&&s.Resource.Seed[0]===true&&A.ShipOwnership[i].Resource.Filename==='');ok('ses modules',s.Inventory_TechOnly.Slots.some(x=>/^\^CV_/.test(x.Id)));ok('elle respecte les règles',!await valable(n));
ok('la première corvette est intacte',J(corvettes(P)[0])===J(a0));ok('les autres vaisseaux aussi',P.ShipOwnership.every((x,k)=>k===i||J(x)===J(A.ShipOwnership[k])));
// Repeindre la première, en entier
const L=p.locator('#nav [data-l]');for(let k=0;k<await L.count();k++){await L.nth(k).click();if(await p.locator('[data-a=atelier]').count())break}
await p.click('[data-a=atelier]');await p.waitForSelector('#atk button');await peindre(130,2);ok('résumé de la peinture',/coul|repein/i.test(await enregistrer()));
const Q=await lire(),change=corvettes(Q).filter((x,k)=>J(x.Objects)!==J(corvettes(P)[k].Objects));ok('une seule corvette repeinte',change.length===1);
const c=change[0],d=corvettes(P).find(x=>x.UserData===c.UserData),teinte=130+2*16777216;ok('couleur et finition écrites',c.Objects.filter(o=>o.UserData===teinte).length>=5,c.Objects.map(o=>o.UserData).join());
ok('les pièces n’ont pas bougé, ni leurs dates',c.Objects.length===d.Objects.length&&c.Objects.every((o,k)=>J({...o,UserData:0})===J({...d.Objects[k],UserData:0})));ok('repère central intact',J(c.Objects[0])===J(d.Objects[0]));
autres(P,Q,['PersistentPlayerBases']);
}catch(e){ko++;console.log('ARRÊT',e.message.slice(0,600));await p.screenshot({path:'arret.png'}).catch(()=>{})}
console.log('échecs',ko);await b.close();s.kill();process.exit(ko?1:0)})();
