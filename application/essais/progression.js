// Progression, compagnons, colonies et voyages (lot 7), de la page au fichier : chaque geste, le résumé, l'enregistrement, la relecture.
// node essais/progression.js <dossier contenant save5.hg et mf_save5.hg>, avec la partie inventée. Marche sous Windows et sous Linux.
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process');(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'pr-')),D=path.join(T,'st_1');fs.mkdirSync(D);for(const f of['save5.hg','mf_save5.hg'])fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':x??'')};
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(T,'d','copies'),'--sans-fenetre','--rester'],{env:{...process.env,EDITEUR_ESSAI_DOSSIER:path.join(T,'coin'),LOCALAPPDATA:path.join(T,'local'),EDITEUR_ESSAI_V1:path.join(T,'v1'),...(process.platform==='win32'?{}:{EDITEUR_ESSAI_LIAISON:path.join(T,'commun')})}});
const url=await new Promise((r,n)=>{s.stdout.on('data',d=>r(String(d).trim()));s.on('exit',c=>n(Error('programme arrêté, code '+c)));setTimeout(()=>n(Error('pas d’adresse')),30000)}).catch(e=>{console.log('ARRÊT',e.message);process.exit(1)});
const[base,cle]=url.split('/#'),lire=async()=>{const h={headers:{'X-Cle':cle}},l=await(await fetch(base+'/api/parties',h)).json();return(await(await fetch(base+'/api/partie/'+l.parties[0].id,h)).json()).donnees.BaseContext};
const b=await chromium.launch(process.env.NAVIGATEUR?{channel:process.env.NAVIGATEUR}:{args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage({reducedMotion:'reduce',locale:'fr-FR',viewport:{width:1400,height:900}});p.setDefaultTimeout(15000);p.on('pageerror',e=>ok('erreur de page',false,e.message));await require('./menu')(p);
const aller=q=>p.click(`#nav [data-p=${q}]`),poser=async(q,v)=>{await p.fill(q,String(v));await p.press(q,'Tab')},egal=(a,b)=>JSON.stringify(a)===JSON.stringify(b);
const stat=(P,k)=>P.Stats[0].Stats.find(x=>x.Id==='^'+k).Value;
try{
const A0=await lire(),A=A0.PlayerStateData;await p.goto(url);await p.waitForSelector('body.ouvert');
// Connaissances : une technologie oubliée, une apprise, des mots, un glyphe
await aller('savoirs');await p.waitForSelector('.sav button');
await p.locator('.sav button[aria-pressed=true]').first().click();await p.locator('.sav button[aria-pressed=false]').last().click();
await p.click('[data-sk=m]');await p.locator('.sav button[aria-pressed=false]').first().click();await p.click('[data-sk=g]');await p.locator('[data-gl]').nth(3).click();
// Missions
await aller('missions');await p.locator('#mi_l .shp',{hasText:'Seul parmi les étoiles'}).locator('[data-a=mpasser]').click();
// Étapes : un compteur entier, un décimal
await aller('etapes');await poser('[data-ej=ALIENS_MET]',45);await poser('[data-ej=DIST_WALKED]',123456);
// Récompenses
await aller('recompenses');await p.waitForSelector('[data-gain]');await p.check('#rcm');await p.locator('[data-gain]').first().click();
// Apparence et titre
await aller('apparence');await p.waitForSelector('#apr');await p.selectOption('#apr','VYKEEN_BASE');await p.selectOption('[data-az=BACKPACK2]','CAPE_PIRATE');await p.selectOption('#apt','T_DEATH10');await poser('#apb',50);
// Compagnons
await aller('compagnons');await p.locator('[data-a=cplace]').click();await p.locator('[data-co2]').first().click();await poser('#cnom','Essai');await poser('#c_conf',80);await poser('#c_tr1',-200);await p.click('[data-a=ccouleur]');await p.locator('[data-a=ceclore]').first().click();
await p.locator('[data-co2]').nth(1).click();await p.click('[data-a=crelacher]');
// Colonie
await aller('colonies');await p.waitForSelector('#onom');await poser('#onom','Haute-Rive');await p.selectOption('#oplus','POSITIVE_EXTRA1');await p.click('[data-a=omieux]');
// Voyage
await aller('voyages');for(const x of'10AB0C1D2E3F')await p.click(`[data-vg="${x}"]`);await p.selectOption('#vgal','9');await p.click('[data-a=valler]');
ok('rien n’est encore écrit',egal(await lire(),A0));
await p.click('[data-a=revoir]');await p.waitForSelector('[data-a=ecrire]');const t=await p.innerText('dialog');
for(const m of['Connaissances','Glyphes : 16 → 15','Seul parmi les étoiles','Étapes du voyage','Récompenses','Apparence','Titre','Emplacements : 4 → 5','au lieu de « Biscuit »','Relâché','Prêt à éclore','Haute-Rive','00AB0C1D2E3F'])ok('résumé : '+m,t.includes(m),t);
await p.click('[data-a=ecrire]');await p.waitForFunction(()=>!document.getElementById('dlg').open||/Rien/.test(document.getElementById('dt').textContent));ok('enregistré',!await p.locator('dialog').isVisible(),await p.innerText('#dlg'));
// Le fichier
const F=await lire(),P=F.PlayerStateData,plus=(k,f=x=>x)=>P[k].filter(x=>!A[k].some(y=>f(y)===f(x))).length,moins=(k,f=x=>x)=>A[k].filter(x=>!P[k].some(y=>f(y)===f(x))).length;
ok('technologies : une de moins, une de plus',plus('KnownTech')===1&&moins('KnownTech')===1);ok('un mot appris',plus('KnownWordGroups',x=>x.Group+x.Races)===1);ok('glyphe retiré',P.KnownPortalRunes===65535-8);
ok('mission avancée, les autres en place',P.MissionProgress[0].Progress===14&&egal(P.MissionProgress.slice(1),A.MissionProgress.slice(1)));
ok('compteur entier',stat(P,'ALIENS_MET').IntValue===45&&stat(P,'ALIENS_MET').FloatValue===0);ok('compteur décimal',stat(P,'DIST_WALKED').FloatValue===123456&&stat(P,'DIST_WALKED').IntValue===stat(A,'DIST_WALKED').IntValue);
ok('les autres compteurs en place',egal(P.Stats[0].Stats.filter(x=>!/ALIENS_MET|DIST_WALKED/.test(x.Id)),A.Stats[0].Stats.filter(x=>!/ALIENS_MET|DIST_WALKED/.test(x.Id)))&&egal(P.Stats.slice(1),A.Stats.slice(1)));
ok('récompense reçue',plus('RedeemedSeasonRewards')===1&&plus('KnownSpecials')>=1);
const c=P.CharacterCustomisationData[0].CustomData;ok('apparence',c.DescriptorGroups.includes('^CAPE_PIRATE')&&c.DescriptorGroups.some(x=>/VYK/.test(x))&&P.CharacterCustomisationData[0].SelectedPreset==='^',JSON.stringify(c.DescriptorGroups));ok('les autres personnages en place',egal(P.CharacterCustomisationData.slice(1),A.CharacterCustomisationData.slice(1)));ok('titre',P.BannerTitleId==='^T_DEATH10');
const e=P.Pets[0],d=1e-6;ok('compagnon',e.CustomName==='Essai'&&Math.abs(e.Trust-.8)<d&&e.Traits[1]===-1&&Math.abs(e.Traits[0]-.2)<d&&e.ColourBaseSeed[1]!==A.Pets[0].ColourBaseSeed[1]);
ok('compagnon relâché, avec ses accessoires et sa place au combat',egal(P.Pets[1],A.Pets[2])&&egal(P.PetAccessoryCustomisation[1],A.PetAccessoryCustomisation[2])&&P.PetBattleTeam.TeamMembers.map(x=>x.PetIndex).join()==='-1,0,-1');
ok('place ouverte',P.UnlockedPetSlots.filter(Boolean).length===5);ok('œuf prêt',P.Eggs[0].BirthTime<=Date.now()/1000-86400);
const o=P.SettlementStatesV2[0];ok('colonie',o.Name==='Haute-Rive'&&o.Population===175&&o.Stats.slice(0,2).join()==='175,180'&&o.Perks.includes('^POSITIVE_EXTRA1'));ok('colonie d’un autre en place',egal(P.SettlementStatesV2[1],A.SettlementStatesV2[1]));
const g=P.UniverseAddress;ok('adresse',g.RealityIndex===9&&g.GalacticAddress.SolarSystemIndex===0xAB&&F.SpawnStateData.LastKnownPlayerState==='InShip');
const TOUCHES=['KnownTech','KnownWordGroups','KnownPortalRunes','KnownProducts','KnownSpecials','MissionProgress','Stats','RedeemedSeasonRewards','CharacterCustomisationData','BannerTitleId','Pets','Eggs','PetAccessoryCustomisation','PetBattleTeam','UnlockedPetSlots','SettlementStatesV2','UniverseAddress'];
const autres=Object.keys(A).filter(k=>!TOUCHES.includes(k)&&!egal(A[k],P[k]));ok('rien d’autre n’a bougé',!autres.length,autres.join());
await aller('etapes');ok('page à jour, plus rien à enregistrer',await p.isHidden('#foot')&&await p.inputValue('[data-ej=ALIENS_MET]')==='45');
}catch(e){ko++;console.log('ARRÊT',e.message.slice(0,600));await p.screenshot({path:'arret.png'}).catch(()=>{})}
console.log('échecs',ko);s.kill();await b.close();process.exit(ko?1:0)})();
