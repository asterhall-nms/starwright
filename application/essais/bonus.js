// Les caractéristiques au-delà des limites du jeu, et les bonus des modules : de la page au fichier, puis relecture.
// node essais/bonus.js <dossier contenant save5.hg et mf_save5.hg>. Marche sous Windows et sous Linux. IMAGES=<dossier> garde deux captures.
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process');(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'bo-')),D=path.join(T,'st_1');fs.mkdirSync(D);for(const f of['save5.hg','mf_save5.hg'])fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':x??'')};
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(T,'d','copies'),'--sans-fenetre','--rester'],{env:{...process.env,EDITEUR_ESSAI_DOSSIER:path.join(T,'coin'),LOCALAPPDATA:path.join(T,'local'),EDITEUR_ESSAI_V1:path.join(T,'v1'),...(process.platform==='win32'?{}:{EDITEUR_ESSAI_LIAISON:path.join(T,'commun')})}});
const url=await new Promise((r,n)=>{s.stdout.on('data',d=>r(String(d).trim()));s.on('exit',c=>n(Error('programme arrêté, code '+c)));setTimeout(()=>n(Error('pas d’adresse')),30000)}).catch(e=>{console.log('ARRÊT',e.message);process.exit(1)});
const[base,cle]=url.split('/#'),lire=async()=>{const h={headers:{'X-Cle':cle}},l=await(await fetch(base+'/api/parties',h)).json();return(await(await fetch(base+'/api/partie/'+l.parties[0].id,h)).json()).donnees.BaseContext.PlayerStateData};
const b=await chromium.launch(process.env.NAVIGATEUR?{channel:process.env.NAVIGATEUR}:{args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage({reducedMotion:'reduce',locale:'fr-FR',viewport:{width:1400,height:900}});p.setDefaultTimeout(15000);p.on('pageerror',e=>ok('erreur de page',false,e.message));await require('./menu')(p);
const poser=async(q,v)=>{await p.fill(q,String(v));await p.press(q,'Tab')},stats=i=>Object.fromEntries(i.BaseStatValues.map(x=>[x.BaseStatID.slice(1),x.Value])),val=(g,k)=>g.Stats.find(x=>x.Id==='^'+k).Value.IntValue;
try{
const A=await lire();await p.goto(url);await p.waitForSelector('body.ouvert');
// Valeurs lues dans la base Pi elle-même, sans passer par outils/modules.py.
const ATTENDUS=[["UP_LASER1","11111",[["Weapon_Laser_HeatTime",14],["Weapon_Laser_ReloadTime",5]]],["UP_LASER4","0",[["Weapon_Laser_Mining_Speed",16.2],["Weapon_Laser_HeatTime",41],["Weapon_Laser_ReloadTime",15.2]]],["UP_SCAN1","33333",[["Weapon_Scan_Discovery_Mineral",1940]]],["UP_HYP4","54321",[["Ship_Hyperdrive_JumpDistance",220]]],["UP_LAUN4","99999",[["Ship_Boost",8.8]]]];
p.on('pageerror',e=>{ko++;console.log('KO erreur de la page',e.message)});
const photo=async n=>{if(process.env.IMAGES)await p.locator('#stats').screenshot({path:path.join(process.env.IMAGES,n+'.png')})};
const glisser=async(q,v)=>{await p.$eval(q,(e,v)=>{e.value=v;e.dispatchEvent(new Event('input',{bubbles:true}))},v)},lacher=q=>p.$eval(q,e=>e.dispatchEvent(new Event('change',{bubbles:true})));
await p.click('#nav [data-groupe=outils]');await p.locator('#l_tool [data-l]').first().click();await p.locator('#tabs button').last().click();await p.waitForSelector('#bonus .mod');
// La glissière
const g='#stats [type=range][data-st=WEAPON_SCAN]',st=p.locator('.st',{has:p.locator('[type=range][data-st=WEAPON_SCAN]')}),coul=()=>st.evaluate(e=>e.style.getPropertyValue('--c')),teinte=async()=>+(await coul()).match(/hsl\((\d+)/)?.[1];
const bout=+await p.getAttribute(g,'max'),part=await st.locator('.gliss').evaluate(e=>+e.style.getPropertyValue('--l')),lim=Math.round(bout*part);
await glisser(g,lim);const b=+await p.inputValue('#n_WEAPON_SCAN');ok('à la limite : pas d’alerte',await coul()==='var(--on)'&&!await st.locator('.trop').count(),await coul());
await glisser(g,lim+1);const t1=await teinte();ok('juste au-delà : vert, et c’est dit',t1>100&&await st.locator('.trop').count()===1,t1);
await glisser(g,Math.round((lim+bout)/2));const t2=await teinte();await glisser(g,bout);const t3=await teinte();ok('puis du vert au rouge',t1>t2&&t2>t3&&t3===0,[t1,t2,t3]);ok('le bout vaut 500 %',await p.inputValue('#n_WEAPON_SCAN')==='500');
await lacher(g);ok('500 % gardés, glissière au bout',await p.inputValue('#n_WEAPON_SCAN')==='500'&&+await p.inputValue(g)===bout&&await teinte()===0);await photo('glissiere');
await poser('#n_WEAPON_DAMAGE',1);await p.click('[data-a=statsmax]');ok('« Mettre au max » ne baisse rien et ne dépasse pas ailleurs',await p.inputValue('#n_WEAPON_SCAN')==='500'&&await p.inputValue('#n_WEAPON_DAMAGE')==='10');
// Les flèches du clavier avancent d'un cran, même dans la partie normale
await p.$eval(g,(e,l)=>{e.value=Math.max(0,l-2);for(const n of['input','change'])e.dispatchEvent(new Event(n,{bubbles:true}))},lim);const v0=+await p.inputValue('#n_WEAPON_SCAN');await p.focus(g);await p.keyboard.press('ArrowRight');ok('une flèche : 1 % de plus',+await p.inputValue('#n_WEAPON_SCAN')===v0+1,v0);
await poser('#n_WEAPON_SCAN',420);
// Les bonus : ceux du numéro, comparés à la base Pi (UP_LASER1#11111)
ok('les modules sont montrés',await p.locator('#bonus .mh').count()===A.Multitools[0].Store.Slots.filter(s=>/#/.test(s.Id)).length);
await p.evaluate(()=>lireModules(['UP_LASER4','UP_SCAN1','UP_HYP4','UP_LAUN4']));const lire1=(id,n)=>p.evaluate(([id,n])=>bonusDe(id,n).map(x=>[BON.bonus[x.k][0],x.v,x.a,x.b]),[id,n]);
for(const [id,n,att] of ATTENDUS)ok('bonus de '+id+' #'+n,JSON.stringify((await lire1(id,n)).filter(x=>x[2]!==x[3]).map(x=>[x[0],x[1]]))===JSON.stringify(att),JSON.stringify(await lire1(id,n)));
// Le meilleur numéro, vérifié sans la fonction de la page
const m=await p.evaluate(()=>{const id='UP_LASER4',k=BON.modules[id].find(b=>BON.bonus[b[0]][0]==='Weapon_Laser_Mining_Speed')[0],n=meilleurNumero(id,k),max=x=>bonusDe(id,x).find(y=>y.k===k)?.v||0;let top=0;for(let i=0;i<1e5;i+=1)top=Math.max(top,max(i));const e=meilleurNumero(id,null);return[max(n),top,bonusDe(id,e).length,meilleurNumero(id,null,new Set([e]))!==e]}).catch(e=>[e.message]);
ok('priorité : la plus grande valeur qui existe',m[0]===m[1]&&m[0]>0,m);ok('équilibre : tous les bonus, et jamais deux fois le même numéro',m[2]===4&&m[3],m);
const num=()=>p.locator('#bonus .mh').evaluateAll(l=>l.map(e=>e.dataset.mod)),n0=await num();await p.locator('#bonus select').first().selectOption('e');const n1=await num();ok('un seul module change',n1[0]!==n0[0]&&n1.slice(1)+''===n0.slice(1)+'',n1);
await p.evaluate(()=>document.activeElement.blur());await p.keyboard.press('Control+z');ok('annulé',await num()+''===n0+'');
await p.click('[data-a=bonusTous]');const n2=await num();ok('tous réglés, à la même place',n2.every((x,i)=>x!==n0[i]&&x.split('#')[0]===n0[i].split('#')[0]),n2);await photo('bonus');
// Exocombinaison : l'onglet existe aussi, sans caractéristiques de base
await p.locator('#nav [data-l="0"]').first().click();await p.locator('#tabs button').last().click();await p.waitForSelector('#bonus .mod');ok('exocombinaison : les bonus, sans les caractéristiques',!await p.locator('#stats .st').count()&&await p.locator('#bonus .mh').count()>=2);
// Enregistrer
await p.click('[data-a=revoir]');await p.waitForSelector('[data-a=ecrire]');const t=await p.innerText('dialog');ok('le résumé parle de bonus choisis, pas de retrait',/bonus choisis/.test(t)&&!/retrait de|ajout de/.test(t),t);
await p.click('[data-a=ecrire]');await p.waitForFunction(()=>!document.getElementById('dlg').open||/Rien/.test(document.getElementById('dt').textContent));ok('enregistré',!await p.locator('dialog').isVisible(),await p.innerText('#dlg'));
const P=await lire(),q=P.Multitools[0].Store,cles=s=>s.Slots.map(x=>[x.Index.X,x.Index.Y,x.Id]).sort()+'';ok('le fichier : 420 %',stats(q).WEAPON_SCAN===420,stats(q));
ok('le fichier : les nouveaux numéros, et rien d’autre',n2.every(x=>q.Slots.some(s=>s.Id==='^'+x))&&q.Slots.length===A.Multitools[0].Store.Slots.length);
// La charge n'est pas comparée : le moteur pose un module neuf, plein.
const sans=s=>s.Slots.map(x=>({...x,Id:x.Id.split('#')[0],Amount:0})).sort((a,b)=>a.Index.Y-b.Index.Y||a.Index.X-b.Index.X);ok('mêmes places, mêmes états',JSON.stringify(sans(q))===JSON.stringify(sans(A.Multitools[0].Store)),JSON.stringify([sans(q)[4],sans(A.Multitools[0].Store)[4]]));
}catch(e){ko++;console.log('ARRÊT',e.message.slice(0,600));await p.screenshot({path:'arret.png'}).catch(()=>{})}
console.log('échecs',ko);s.kill();await b.close();process.exit(ko?1:0)})();
