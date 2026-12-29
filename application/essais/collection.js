// Vaisseaux, multi-outils et flotte (lot 6), de la page au fichier : formes, pièces, créations, suppressions, choix de l'actuel, réparation, pilotes.
// node essais/collection.js <dossier contenant save5.hg et mf_save5.hg>. Marche sous Windows et sous Linux.
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process');(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'co-')),D=path.join(T,'st_1');fs.mkdirSync(D);for(const f of['save5.hg','mf_save5.hg'])fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':x??'')};
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(T,'d','copies'),'--sans-fenetre','--rester'],{env:{...process.env,EDITEUR_ESSAI_DOSSIER:path.join(T,'coin'),LOCALAPPDATA:path.join(T,'local'),EDITEUR_ESSAI_V1:path.join(T,'v1'),...(process.platform==='win32'?{}:{EDITEUR_ESSAI_LIAISON:path.join(T,'commun')})}});
const url=await new Promise((r,n)=>{s.stdout.on('data',d=>r(String(d).trim()));s.on('exit',c=>n(Error('programme arrêté, code '+c)));setTimeout(()=>n(Error('pas d’adresse')),30000)}).catch(e=>{console.log('ARRÊT',e.message);process.exit(1)});
const[base,cle]=url.split('/#'),lire=async()=>{const h={headers:{'X-Cle':cle}},l=await(await fetch(base+'/api/parties',h)).json();return(await(await fetch(base+'/api/partie/'+l.parties[0].id,h)).json()).donnees.BaseContext.PlayerStateData};
const b=await chromium.launch(process.env.NAVIGATEUR?{channel:process.env.NAVIGATEUR}:{args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage({reducedMotion:'reduce',locale:'fr-FR',viewport:{width:1400,height:900}});p.setDefaultTimeout(15000);p.on('pageerror',e=>ok('erreur de page',false,e.message));await require('./menu')(p);
const nav=k=>p.click(`#nav [data-${k==='vaisseaux'||k==='outils'?'groupe':'p'}=${k}]`),n=q=>p.locator(q).count(),poser=async(q,v)=>{await p.fill(q,String(v));await p.press(q,'Tab')};
const enregistrer=async(...mots)=>{await p.click('[data-a=revoir]');await p.waitForSelector('[data-a=ecrire]');const t=await p.innerText('dialog');for(const m of mots)ok('résumé : '+m,t.includes(m),t);await p.click('[data-a=ecrire]');await p.waitForFunction(()=>!document.getElementById('dlg').open||/Rien/.test(document.getElementById('dt').textContent),null,{timeout:30000});ok('enregistré',!await p.locator('dialog').isVisible(),await p.innerText('#dlg'))};
const ligne=(l,nom)=>p.locator(`#l_${l} .shp`,{hasText:nom}),dansMenu=async(x,q)=>{const m=x.locator('[data-plus]');if(await m.count())await m.click();await x.locator(q).click()};
const J=JSON.stringify,groupes=o=>o.CustomisationData.DescriptorGroups.map(x=>x.slice(1)),occupe=x=>x.Resource.Filename!=='',places=l=>l.flatMap((x,i)=>occupe(x)?[i]:[]),fiche=(P,i)=>P.CharacterCustomisationData[i<6?i+3:i+11].CustomData;
const autres=(A,P,permis)=>{const l=Object.keys(P).filter(k=>!permis.includes(k)&&J(A[k])!==J(P[k]));ok('rien d’autre n’a bougé',!l.length,l.join())};
try{
const A=await lire();await p.goto(url);await p.waitForSelector('body.ouvert');
// Aperçu seulement : la sauvegarde ne change pas, le choix reste sur le PC
await nav('vaisseaux');await p.locator('#l_ship [data-l]').first().click();await p.locator('[data-a=modifier]:visible').first().click();await p.waitForSelector('#stage canvas');
await p.click('#bvue');await p.waitForFunction(()=>/n’a pas changé/.test(document.body.innerText));ok('aperçu seulement : rien à enregistrer',await p.isHidden('#foot')&&J(await lire())===J(A));
const vues=await(await fetch(base+'/api/apercus',{headers:{'X-Cle':cle}})).json();ok('aperçu retenu sur le PC',!!vues[A.ShipOwnership[0].Resource.Seed[1]]||Object.keys(vues).length===1,J(vues));
// Pièces d'un chasseur
await p.locator('[data-pi="0"]').nth(2).click();await p.click('[data-a=reformer]');
// Vaisseau construit, puis type et numéro d'un autre, vaisseau actuel, suppression
await p.click('[data-bm=neuf]');await p.click('[data-ty=Dropship]');await p.waitForSelector('#stage canvas');await p.fill('#sname','Gros Porteur');await p.click('[data-a=creerVaisseau]');
await nav('vaisseaux');await ligne('ship','Grand Large').locator('[data-l]').first().click();await p.locator('#tabs button').last().click();await p.selectOption('#mtype','Navette');await poser('#mgr','0x12AB');
await nav('vaisseaux');await ligne('ship','Aile du soir').locator('[data-cu]').click();await dansMenu(ligne('ship','Racine'),'[data-a=supprimer]');
// Outils : bâton construit, modèle changé, outil actuel, suppression
await nav('outils');await p.click('#l_tool [data-p=buildo]');await p.click('[data-km=staff]');for(const i of[0,1,2])await p.locator(`[data-kp="${i}"]`).nth(i+1).click();const choisies=await p.evaluate(()=>[...document.querySelectorAll('[data-kp][aria-pressed=true]')].map(x=>x.dataset.j));
await p.fill('#tname','Sceptre');await p.click('[data-a=forger]');
await nav('outils');await ligne('tool','Pic à glace').locator('[data-l]').first().click();await p.locator('[data-a=modifier]:visible').first().click();await p.click('[data-km=sentinel]');await poser('#kgr','ABC123');await p.click('[data-a=forger]');
await nav('outils');await ligne('tool','Sceptre').locator('[data-cu]').click();await dansMenu(ligne('tool','Vieille Branche'),'[data-a=supprimer]');
ok('rien n’est encore écrit',J(await lire())===J(A));await enregistrer('Gros Porteur','Sceptre','Racine','Vieille Branche');
const P=await lire(),V=P.ShipOwnership,O=P.Multitools,F=k=>V[k].Resource.Filename;
ok('pièces du chasseur dans sa fiche',fiche(P,0).DescriptorGroups.length>1&&!fiche(A,0).DescriptorGroups.length&&V[0].Name==='Écume rousse',J(fiche(P,0)));
ok('navette, avec son numéro',/SHUTTLE/.test(F(1))&&V[1].Resource.Seed[1]==='0x12AB'&&J(V[1].Inventory.Slots)===J(A.ShipOwnership[1].Inventory.Slots)&&V[1].Name==='Grand Large',F(1)+J([V[1].Resource.Seed,V[1].Name]));console.log('   caractéristiques',J(A.ShipOwnership[1].Inventory.BaseStatValues),J(V[1].Inventory.BaseStatValues));
ok('vaisseau actuel',P.PrimaryShip===3);const neuf=V.findIndex(x=>x.Name==='Gros Porteur');
ok('vaisseau construit',neuf>=0&&!occupe(A.ShipOwnership[neuf])&&/DROPSHIP/.test(F(neuf))&&fiche(P,neuf).DescriptorGroups.length>1&&V[neuf].Inventory_Cargo.Class.InventoryClass==='S'&&V[neuf].Inventory_TechOnly.Slots.length>=4,neuf+' '+J(V[neuf]).slice(0,300));
ok('vaisseau supprimé',!occupe(V[5])&&V[5].Name===''&&!V[5].Inventory_TechOnly.Slots.length);
ok('les autres vaisseaux intacts',V.every((x,i)=>[0,1,5,neuf].includes(i)||J(x)===J(A.ShipOwnership[i])));
const s1=O.findIndex(x=>x.Name==='Sceptre');ok('bâton construit',s1>=0&&/STAFF/.test(O[s1].Resource.Filename)&&groupes(O[s1]).length===3&&O[s1].Seed[0]&&choisies.length===3,J(O[s1]).slice(0,300));
ok('outil sentinelle, avec son numéro',/SENTINEL/.test(O[0].Resource.Filename)&&O[0].Seed[1]==='0xABC123'&&O[0].Name==='Pic à glace',O[0].Resource.Filename);
ok('outil en main, et son double',P.ActiveMultioolIndex===s1&&J(P.WeaponInventory)===J(O[s1].Store)&&J(P.CurrentWeapon.GenerationSeed)===J(O[s1].Seed));
ok('outil supprimé',O[2].Name!=='Vieille Branche'&&!/STAFF/.test(s1===2?'':O[2].Resource.Filename));ok('autre outil intact',J(O[1])===J(A.Multitools[1]));
autres(A,P,['ShipOwnership','PrimaryShip','CharacterCustomisationData','Multitools','ActiveMultioolIndex','WeaponInventory','CurrentWeapon','ShipUsesLegacyColours']);
ok('page à jour',await p.isHidden('#foot'));
// Pièces reçues dans une soute, et retour à la forme du numéro
await nav('vaisseaux');await p.locator('#l_ship [data-l]').first().click();await p.locator('[data-a=modifier]:visible').first().click();await p.click('#borig');await p.click('[data-bm=pieces]');await p.click('[data-a=envoyer]');
// Flotte
await nav('fregates');const f0=await n('#l_fr .shp');ok('une frégate est abîmée',await n('#l_fr [data-a=reparer]')>0);await p.locator('#l_fr [data-a=reparer]').first().click();
await p.locator('#l_fr [data-fr]').first().click().catch(()=>{});if(!await n('#fnom'))await p.locator('#l_fr [data-fr]').first().click();
await p.fill('#fnom','Vent debout');await p.press('#fnom','Enter');await p.selectOption('#ftype','Mining');await p.selectOption('#frace','Explorers');await p.click('[data-a=fmax]');await p.click('[data-a=fallure]');
await p.selectOption('#ntype','DeepSpace');await p.click('[data-a=ajouterF]');await p.locator('#l_fr [data-fr]').nth(2).click();await p.click('[data-a=fsupprimer]');ok('une ajoutée, une retirée',await n('#l_fr .shp')===f0);
await nav('escadron');while(await n('[data-a=eouvrir]'))await p.locator('[data-a=eouvrir]').first().click();await p.locator('[data-a=erecruter]').first().click();await p.locator('[data-ek=race]').last().selectOption('Explorers');await p.locator('[data-ek=type]').last().selectOption('Exotique');await p.locator('[data-a=erenvoyer]').first().click();
await enregistrer('Vent debout');const Q=await lire(),f=Q.FleetFrigates;
ok('forme du numéro : fiche vide',!fiche(Q,0).DescriptorGroups.length);const plus=Q.ShipOwnership.reduce((t,x,i)=>t+x.Inventory.Slots.length+x.Inventory_Cargo.Slots.length-V[i].Inventory.Slots.length-V[i].Inventory_Cargo.Slots.length,0);ok('quatre pièces reçues',plus===4,plus);
ok('frégate modifiée',f[0].CustomName==='Vent debout'&&f[0].FrigateClass.FrigateClass==='Mining'&&f[0].Race.AlienRace==='Explorers'&&f[0].InventoryClass.InventoryClass==='S'&&J(f[0].ResourceSeed)!==J(P.FleetFrigates[0].ResourceSeed),J(f[0]));
ok('plus rien d’abîmé après réparation',f.filter(x=>x.DamageTaken>0).length<P.FleetFrigates.filter(x=>x.DamageTaken>0).length);
ok('frégate retirée, frégate organique ajoutée',f.length===3&&J({...f[1],DamageTaken:0,NumberOfTimesDamaged:0,RepairsMade:0})===J({...P.FleetFrigates[1],DamageTaken:0,NumberOfTimesDamaged:0,RepairsMade:0})&&f[2].FrigateClass.FrigateClass==='DeepSpace'&&!f.some(x=>x.CustomName==='Halle'),J([f[1],P.FleetFrigates[1]]));
const e=Q.SquadronPilots;ok('pilotes : renvoyé, recruté',!e[0].NPCResource.Filename&&/NPCKORVAX/.test(e[1].NPCResource.Filename)&&/S-CLASS/.test(e[1].ShipResource.Filename)&&Q.SquadronUnlockedPilotSlots.every(Boolean),J(e).slice(0,500));
autres(P,Q,['ShipOwnership','CharacterCustomisationData','FleetFrigates','SquadronPilots','SquadronUnlockedPilotSlots','ShipUsesLegacyColours']);
}catch(e){ko++;console.log('ARRÊT',e.stack.slice(0,900));await p.screenshot({path:'arret.png'}).catch(()=>{})}
console.log('échecs',ko);s.kill();await b.close();process.exit(ko?1:0)})();
