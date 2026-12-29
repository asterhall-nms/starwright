// Les modifications simples (lot 4), de la page au fichier : chaque geste, le résumé, annuler et rétablir, l'enregistrement, la relecture.
// node essais/simples.js <dossier contenant save5.hg et mf_save5.hg>. Marche sous Windows et sous Linux.
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process');(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'si-')),D=path.join(T,'st_1');fs.mkdirSync(D);for(const f of['save5.hg','mf_save5.hg'])fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':x??'')};
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(T,'d','copies'),'--sans-fenetre','--rester'],{env:{...process.env,EDITEUR_ESSAI_DOSSIER:path.join(T,'coin'),LOCALAPPDATA:path.join(T,'local'),EDITEUR_ESSAI_V1:path.join(T,'v1'),...(process.platform==='win32'?{}:{EDITEUR_ESSAI_LIAISON:path.join(T,'commun')})}});
const url=await new Promise((r,n)=>{s.stdout.on('data',d=>r(String(d).trim()));s.on('exit',c=>n(Error('programme arrêté, code '+c)));setTimeout(()=>n(Error('pas d’adresse')),30000)}).catch(e=>{console.log('ARRÊT',e.message);process.exit(1)});
const[base,cle]=url.split('/#'),lire=async()=>{const h={headers:{'X-Cle':cle}},l=await(await fetch(base+'/api/parties',h)).json();return(await(await fetch(base+'/api/partie/'+l.parties[0].id,h)).json()).donnees.BaseContext.PlayerStateData};
const b=await chromium.launch(process.env.NAVIGATEUR?{channel:process.env.NAVIGATEUR}:{args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage({reducedMotion:'reduce',locale:'fr-FR',viewport:{width:1400,height:900}});p.setDefaultTimeout(15000);p.on('pageerror',e=>ok('erreur de page',false,e.message));await require('./menu')(p);
const poser=async(q,v)=>{await p.fill(q,String(v));await p.press(q,'Tab')},stats=i=>Object.fromEntries(i.BaseStatValues.map(x=>[x.BaseStatID.slice(1),x.Value])),val=(g,k)=>g.Stats.find(x=>x.Id==='^'+k).Value.IntValue;
try{
const A=await lire();await p.goto(url);await p.waitForSelector('body.ouvert');
const renommer=async(liste,nom)=>{const l=p.locator(`${liste} .shp`).first();await l.locator('[data-plus]').click();await l.locator('[data-re]').click();await p.fill('#nam',nom);await p.press('#nam','Enter')};
// Vaisseau : nom, classe, caractéristique, puis annuler et rétablir
await p.click('#nav [data-groupe=vaisseaux]');await renommer('#l_ship','Pluie d’été');await p.locator('#l_ship .shp').first().locator('[data-cl=S]').click();
await p.locator('#l_ship [data-l]').first().click();await p.locator('#tabs button').last().click();const av=await p.inputValue('#n_SHIP_SHIELD');await poser('#n_SHIP_SHIELD',33);ok('nom, classe et bouclier à l’écran',/Pluie d’été/.test(await p.innerText('#titre'))&&await p.inputValue('#n_SHIP_SHIELD')==='33');
await p.evaluate(()=>document.activeElement.blur());await p.keyboard.press('Control+z');ok('annulé',await p.inputValue('#n_SHIP_SHIELD')===av&&av!=='33');await p.keyboard.press('Control+y');ok('rétabli',await p.inputValue('#n_SHIP_SHIELD')==='33');
// Outil en main
await p.click('#nav [data-groupe=outils]');await renommer('#l_tool','Burin');await p.locator('#l_tool .shp').first().locator('[data-cl=A]').click();await p.locator('#l_tool [data-l]').first().click();await p.locator('#tabs button').last().click();await poser('#n_WEAPON_SCAN',21);
// Cargo et véhicule
await p.locator('[data-grp=cargo] [data-l]').first().click();await p.locator('#titre [data-re]').click();await p.fill('#nam','Nef');await p.press('#nam','Enter');await p.locator('#titre [data-cl=S]').click();await p.locator('#tabs button').last().click();
await p.selectOption('#mtype','Pirate');await p.selectOption('#mrace','Explorers');await poser('#mgr','0x12AB');await poser('#n_FREI_FLEET',40);
await p.evaluate(()=>{for(const g of document.querySelectorAll('#nav [data-groupe][aria-expanded=false]'))g.click()});await p.locator('#nav [data-l]',{hasText:/Colosse|Exonef|Nomade/}).first().click();await p.locator('#titre [data-re]').click();await p.fill('#nam','Vieux Clou');await p.press('#nam','Enter');
// Réputation, bases, téléporteurs
await p.locator('#nav [data-p=avoir]').click();await poser('#r_TRA_STANDING',88);await poser('#r_PIRATE_STAND',0);await p.locator('[data-a=ydirecteur]').first().click();
await p.locator('#nav [data-p=voyages]').click();const nb=p.locator('#l_ba input').first();await nb.fill('Phare');await nb.press('Enter');await p.locator('[data-a=tfav]').first().click();await p.locator('[data-a=tretirer]').first().click();
ok('rien n’est encore écrit',JSON.stringify(await lire())===JSON.stringify(A));
await p.click('[data-a=revoir]');await p.waitForSelector('[data-a=ecrire]');const t=await p.innerText('dialog');for(const m of['Pluie d’été','Burin','Nef','Vieux Clou','Phare','Capitaine','Réputation locale','Destination retirée','Destination favorite','Classe A → S'])ok('résumé : '+m,t.includes(m),t);
await p.click('[data-a=ecrire]');await p.waitForFunction(()=>!document.getElementById('dlg').open||/Rien/.test(document.getElementById('dt').textContent));ok('enregistré',!await p.locator('dialog').isVisible(),await p.innerText('#dlg'));
// Le fichier
const P=await lire(),v=P.ShipOwnership[0],o=P.Multitools[0],I=['Inventory','Inventory_TechOnly','Inventory_Cargo'];
ok('vaisseau',v.Name==='Pluie d’été'&&I.every(k=>v[k].Class.InventoryClass==='S')&&I.slice(0,2).every(k=>stats(v[k]).SHIP_SHIELD===33));
ok('outil, et son double en main',o.Name==='Burin'&&o.Store.Class.InventoryClass==='A'&&stats(o.Store).WEAPON_SCAN===21&&JSON.stringify(P.WeaponInventory)===JSON.stringify(o.Store));
ok('cargo',P.PlayerFreighterName==='Nef'&&/\/PIRATEFREIGHTER\./.test(P.CurrentFreighter.Filename)&&P.CurrentFreighter.Seed[1]==='0x12AB'&&/NPCKORVAX/.test(P.CurrentFreighterNPC.Filename)&&P.FreighterInventory.Class.InventoryClass==='S'&&stats(P.FreighterInventory_TechOnly).FREI_FLEET===40);
ok('véhicule',P.VehicleOwnership.some(x=>x.Name==='Vieux Clou'));ok('réputation',val(P.Stats[0],'TRA_STANDING')===88&&val(P.Stats[0],'PIRATE_STAND')===0);ok('réputation d’un système',JSON.stringify(P.Stats.slice(1))!==JSON.stringify(A.Stats.slice(1)));
ok('base et son téléporteur',P.PersistentPlayerBases[0].Name==='Phare'&&P.TeleportEndpoints[0].Name==='Phare'&&P.TeleportEndpoints[0].IsFavourite);ok('station retirée',P.TeleportEndpoints.length===A.TeleportEndpoints.length-1&&!P.TeleportEndpoints.some(x=>x.TeleporterType==='Spacestation'));
const TOUCHES=['ShipOwnership','Multitools','WeaponInventory','PlayerFreighterName','CurrentFreighter','CurrentFreighterNPC','FreighterInventory','FreighterInventory_TechOnly','VehicleOwnership','Stats','PersistentPlayerBases','TeleportEndpoints'];
const autres=Object.keys(A).filter(k=>!TOUCHES.includes(k)&&JSON.stringify(A[k])!==JSON.stringify(P[k]));ok('rien d’autre n’a bougé',!autres.length,autres.join());ok('page à jour, plus rien à enregistrer',await p.isHidden('#foot')&&await p.locator('#l_ba input').first().inputValue()==='Phare');
}catch(e){ko++;console.log('ARRÊT',e.message.slice(0,600));await p.screenshot({path:'arret.png'}).catch(()=>{})}
console.log('échecs',ko);s.kill();await b.close();process.exit(ko?1:0)})();
