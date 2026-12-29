// Le parcours propre à la V2 : lire, changer une monnaie, refuser, copier, restaurer, détecter le jeu.
// node essais/v2.js <dossier contenant save5.hg et mf_save5.hg>. Marche sous Windows et sous Linux.
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process'),WIN=process.platform==='win32';(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'v2-')),D=path.join(T,'st_1'),C=path.join(T,'d','copies');fs.mkdirSync(D);for(const f of['save5.hg','mf_save5.hg'])fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
// Les réglages d'une V1 inventée, repris au premier lancement
const V1=path.join(T,'v1');fs.mkdirSync(V1);fs.writeFileSync(path.join(V1,'theme.txt'),'sombre');fs.writeFileSync(path.join(V1,'favoris.json'),'["FUEL1"]');
const lire=()=>['save5.hg','mf_save5.hg'].map(f=>fs.readFileSync(path.join(D,f)).toString('base64')).join(),env={...process.env,EDITEUR_ESSAI_DOSSIER:path.join(T,'coin'),LOCALAPPDATA:path.join(T,'local'),EDITEUR_ESSAI_V1:V1,...(WIN?{}:{EDITEUR_ESSAI_LIAISON:path.join(T,'commun')})};
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':x??'')};
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',C,'--sans-fenetre','--rester'],{env});s.stderr.on('data',d=>console.log('programme : '+d));
const url=await new Promise((r,n)=>{s.stdout.on('data',d=>r(String(d).trim()));s.on('exit',c=>n(Error('programme arrêté, code '+c)));setTimeout(()=>n(Error('pas d’adresse')),30000)}).catch(e=>{console.log('ARRÊT',e.message);process.exit(1)});
const[base,cle]=url.split('/#'),api=(u,c,k=cle)=>fetch(base+'/api/'+u,{method:c?'POST':'GET',headers:{'X-Cle':k},...(c?{body:JSON.stringify(c)}:{})}).then(async r=>[r.status,await r.json().catch(()=>null)]);
const b=await chromium.launch(process.env.NAVIGATEUR?{channel:process.env.NAVIGATEUR}:{args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage({reducedMotion:'reduce',locale:'fr-FR',viewport:{width:1400,height:900}});p.setDefaultTimeout(20000);p.on('pageerror',e=>ok('erreur de page',false,e.message));
const msg=async t=>{await p.waitForFunction(t=>document.getElementById('msg').textContent.includes(t),t,{timeout:5000}).catch(()=>{});return(await p.textContent('#msg')).includes(t)};
const ecrire=async()=>{await p.click('[data-a=revoir]');await p.click('[data-a=ecrire]');await p.waitForFunction(()=>!document.getElementById('dlg').open||/Rien|relue/.test(document.getElementById('dt').textContent));return p.evaluate(()=>document.getElementById('dlg').open?document.getElementById('dlg').innerText:'')};
let jeu=null;
try{
const lang=f=>JSON.parse(fs.readFileSync(path.join(__dirname,'..',f),'utf8')).ui,LG=fs.readdirSync(path.join(__dirname,'../ui/langues')).filter(f=>/^[a-z]{2}-\w+\.json$/.test(f));ok('traductions à jour dans genere',LG.length===15&&LG.every(f=>JSON.stringify(lang('ui/langues/'+f))===JSON.stringify(lang('genere/langues/'+f))),'relancer outils/convertir.py');
const R=path.join(T,'d');ok('réglages de la V1 repris, les siens intacts',['theme.txt','favoris.json'].every(f=>fs.readFileSync(path.join(R,f),'utf8')===fs.readFileSync(path.join(V1,f),'utf8'))&&fs.readdirSync(V1).length===2&&(await api('theme'))[1].theme==='sombre');
ok('clé exigée',(await api('parties',null,'x'))[0]===403);
await p.goto(url);await p.waitForSelector('body.ouvert');ok('rien de grisé, aucun avertissement d’essai',!await p.$('#essai,.attend')&&!/version d’essai/i.test(await p.innerText('body')));ok('rien à enregistrer',await p.isHidden('#foot'));const depart=lire();
// Une monnaie, de bout en bout
await p.click('#nav [data-groupe=vaisseaux]');await p.click('#info [data-mon=unites]');await p.fill('#m_unites','4000000000');await p.keyboard.press('Tab');ok('monnaie enregistrée',await ecrire()==='');ok('valeur relue',await p.inputValue('#m_unites')==='4000000000');
const[,l]=await api('parties'),id=l.parties[0].id,lu=(await api('partie/'+id))[1];ok('fichier changé',lire()!==depart);ok('écrite comme le jeu, en négatif',lu.donnees.BaseContext.PlayerStateData.Units===4000000000-2**32,lu.donnees.BaseContext.PlayerStateData.Units);
const copies=fs.readdirSync(C);ok('une copie de sécurité, identique à l’original',copies.length===1&&['save5.hg','mf_save5.hg'].map(f=>fs.readFileSync(path.join(C,copies[0],f)).toString('base64')).join()===depart);
// Refus : rien ne doit bouger
const av=lire(),refus=async(n,c,re)=>{const r=await api('partie/'+id,c);ok(n,r[0]===409&&re.test(r[1]?.erreur)&&lire()===av,JSON.stringify(r))};
await refus('ordre inconnu refusé',{empreinte:lu.empreinte,changements:[{quoi:'ordreInconnu',i:0}]},/inconnu/);await refus('un ordre bon puis un mauvais : rien d’écrit',{empreinte:lu.empreinte,changements:[{quoi:'monnaies',unites:1},{quoi:'ordreInconnu',id:'x'}]},/inconnu/);await refus('partie changée depuis l’ouverture',{empreinte:'00',changements:[{quoi:'monnaies',unites:1}]},/modifié/);
// Fichier tenu par un autre programme : Windows seul sait l'interdire
if(WIN){const v=spawn('powershell',['-NoProfile','-Command',`$f=[IO.File]::Open('${path.join(D,'mf_save5.hg')}','Open','Read','Read');'pris';Start-Sleep 60`]);await new Promise(r=>v.stdout.once('data',r));const r=await api('partie/'+id,{empreinte:lu.empreinte,changements:[{quoi:'monnaies',unites:5}]});ok('compagnon verrouillé : refus, et les deux fichiers intacts',r[0]===409&&lire()===av,JSON.stringify(r));console.log('   ',r[1]?.erreur);v.kill();await new Promise(r=>setTimeout(r,800));ok('aucun fichier laissé en trop',fs.readdirSync(D).length===2,fs.readdirSync(D).join())}
// Le jeu ouvert : un programme quelconque qui porte son nom
const nms=path.join(T,WIN?'NMS.exe':'NMS');fs.copyFileSync(WIN?path.join(process.env.SystemRoot,'System32','PING.EXE'):'/bin/sleep',nms);if(!WIN)fs.chmodSync(nms,0o755);jeu=spawn(nms,WIN?['-n','600','127.0.0.1']:['600']);await new Promise(r=>setTimeout(r,1000));
ok('jeu ouvert : vu',(await api('parties'))[1].jeu===true);await refus('jeu ouvert : refusé',{empreinte:lu.empreinte,changements:[{quoi:'monnaies',unites:1}]},/ouvert/);
await new Promise(r=>{jeu.on('exit',r);jeu.kill()});jeu=null;await new Promise(r=>setTimeout(r,500));ok('jeu fermé : vu',(await api('parties'))[1].jeu===false);
// Restaurer
// La plus ancienne copie est l'original ; une écriture empêchée en laisse une de plus.
const nb=fs.readdirSync(C).length;await p.reload();await p.waitForSelector('body.ouvert');await p.click('#btcop');await p.locator('[data-cop]').last().click();await p.click('dialog [data-ok]');await p.waitForFunction(()=>!document.getElementById('dlg').open);ok('copie restaurée à l’identique',lire()===depart);ok('partie remplacée gardée aussi',fs.readdirSync(C).length===nb+1,fs.readdirSync(C).length);
ok('réglages à part de la V1',fs.readdirSync(path.join(T,'d')).every(f=>f==='copies'||/\.(json|txt)$/.test(f)));
}catch(e){ko++;console.log('ARRÊT',e.message.slice(0,600));await p.screenshot({path:'arret.png'}).catch(()=>{})}
console.log('échecs',ko);jeu?.kill();s.kill();await b.close();process.exit(ko?1:0)})();
