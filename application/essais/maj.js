// La mise à jour, avec un faux GitHub sur ce PC : réponses possibles, refus sans rien changer, retour arrière, installation et redémarrage.
// SUIVANTE=<dossier publié avec un numéro plus grand> APPLI=<programme publié en un seul fichier> node essais/maj.js <dossier contenant save5.hg et mf_save5.hg>
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),http=require('http'),crypto=require('crypto'),{spawn,execFileSync}=require('child_process'),{zipper,contenu}=require('../outils/paquet'),WIN=process.platform==='win32';(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'maj-')),D=path.join(T,'st_1'),A=path.join(T,'appli'),R=path.join(T,'d');fs.mkdirSync(D);for(const f of['save5.hg','mf_save5.hg'])fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':x??'')},pause=t=>new Promise(r=>setTimeout(r,t)),attend=async(f,t=30000)=>{for(const fin=Date.now()+t;Date.now()<fin;await pause(150))if(await Promise.resolve().then(f).catch(()=>0))return true;return false};
// L'application, installée comme chez un joueur, avec un programme renommé par lui
fs.cpSync(path.dirname(process.env.APPLI),A,{recursive:true});const exe=path.join(A,WIN?'Mon éditeur.exe':'Mon éditeur');fs.renameSync(path.join(A,path.basename(process.env.APPLI)),exe);
fs.writeFileSync(path.join(A,'LISEZMOI.md'),'ancien');fs.writeFileSync(path.join(A,'notes du joueur.txt'),'à moi');fs.writeFileSync(path.join(A,'donnees','ancienne.zip'),'archive d’une autre époque');
const somme=f=>crypto.createHash('sha256').update(fs.readFileSync(f)).digest('hex'),etat=()=>JSON.stringify(fs.readdirSync(A,{recursive:true}).map(String).sort().filter(f=>fs.statSync(path.join(A,f)).isFile()).map(f=>[f,somme(path.join(A,f))])),partie=()=>['save5.hg','mf_save5.hg'].map(f=>somme(path.join(D,f))).join();
// Le faux GitHub
const depot=/Depot = "(.*)"/.exec(fs.readFileSync(path.join(__dirname,'..','src','Identite.cs'),'utf8'))[1],bon=contenu(process.env.SUIVANTE),archive=zipper({...bon,'intrus.dll':'non','../dehors.txt':'non','donnees/../piege.txt':'non','donnees/sous/autre.zip':'non'}),sha=b=>'sha256:'+crypto.createHash('sha256').update(b).digest('hex');
let mode={},demandes=[];const G=http.createServer((q,r)=>{demandes.push(q.url);const m=mode,b=m.archive??archive,ici='http://127.0.0.1:'+G.address().port;
  if(q.url.endsWith('.zip')){if(m.coupe){r.writeHead(200,{'Content-Length':b.length});r.write(b.subarray(0,1000));return setTimeout(()=>q.socket.destroy(),200)}r.writeHead(200,{'Content-Length':b.length});return r.end(b)}
  if(m.muet)return q.socket.destroy();r.writeHead(m.code??200,{'Content-Type':'application/json'});
  r.end(m.brut??JSON.stringify({tag_name:m.tag??'v9.9.9',body:'## Nouveautés\n- **Un essai** <b>brut</b>',assets:m.sans?[]:[{name:'x.zip',size:m.taille??b.length,digest:'digest'in m?m.digest:sha(b),browser_download_url:(m.url??ici)+'/'+depot+'/releases/download/v9.9.9/StarwrightV2.zip'}]}))});
await new Promise(r=>G.listen(0,'127.0.0.1',r));
const env={...process.env,EDITEUR_ESSAI_MAJ:'http://127.0.0.1:'+G.address().port,EDITEUR_ESSAI_DOSSIER:path.join(T,'coin'),LOCALAPPDATA:path.join(T,'local'),EDITEUR_ESSAI_V1:path.join(T,'rien'),...(WIN?{}:{EDITEUR_ESSAI_LIAISON:path.join(T,'commun')})};delete env.EDITEUR_CLE;
const s=spawn(exe,['--dossier',D,'--copies',path.join(R,'copies'),'--sans-fenetre','--rester'],{env});let sorti=false;s.on('exit',()=>sorti=true);s.stderr.on('data',d=>console.log('programme : '+d));
const url=await new Promise((r,n)=>{s.stdout.on('data',d=>r(String(d).trim()));setTimeout(()=>n(Error('pas d’adresse')),30000)}).catch(e=>{console.log('ARRÊT',e.message);process.exit(1)}),[base,cle]=url.split('/#');
const api=(u,c)=>fetch(base+'/api/'+u,{method:c?'POST':'GET',headers:{'X-Cle':cle},...(c?{body:JSON.stringify(c)}:{})}).then(async r=>[r.status,await r.json().catch(()=>null)]);
const b=await chromium.launch(process.env.NAVIGATEUR?{channel:process.env.NAVIGATEUR}:{args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage({reducedMotion:'reduce',locale:'fr-FR',viewport:{width:1400,height:900}});p.setDefaultTimeout(20000);p.on('pageerror',e=>ok('erreur de page',false,e.message));
try{
const actuelle=(await api('ici'))[1].actuelle,jour=m=>{mode=m;return api('version')};
// Ce que GitHub peut répondre
let r=await jour({tag:'v'+actuelle});ok('même version : à jour',r[0]===200&&r[1].nouvelle===false,JSON.stringify(r));r=await jour({tag:'v0.0.1'});ok('version plus ancienne : à jour',r[0]===200&&!r[1].nouvelle);r=await jour({});ok('version plus récente : annoncée',r[1].nouvelle===true&&r[1].derniere==='9.9.9'&&r[1].taille===archive.length);
for(const[n,m]of Object.entries({'404':{code:404},'403, trop de demandes':{code:403},'500':{code:500},'connexion coupée':{muet:true},'réponse illisible':{brut:'<html>'},'réponse d’une autre forme':{brut:'[]'},'numéro illisible':{tag:'dernière'},'version sans archive':{sans:true}})){r=await jour(m);ok('GitHub, '+n+' : jamais « à jour »',r[0]===409&&r[1].erreur.length>20&&r[1].erreur!=='Demande inconnue.',JSON.stringify(r))}
r=await jour({url:'http://127.0.0.1:1'});ok('archive d’une autre adresse : refusée',r[0]===409,JSON.stringify(r));
// Refus : le dossier de l'application ne change pas d'un octet
const avant=etat(),refus=async(n,m,re)=>{mode=m;const r=await api('version',{});ok(n,r[0]===409&&re.test(r[1]?.erreur)&&etat()===avant,JSON.stringify(r)+(etat()===avant?'':' LE DOSSIER A CHANGÉ'))};
await refus('sans empreinte : refusé',{digest:null},/contrôlée/);await refus('mauvaise empreinte : refusé',{digest:sha('x')},/différent/);await refus('mauvaise taille : refusé',{taille:archive.length+1},/différent/);await refus('téléchargement coupé : refusé',{coupe:true},/interrompu/);
await refus('archive sans données : refusée',{archive:zipper({'Starwright.exe':'x'})},/incomplète/);await refus('archive sans programme : refusée',{archive:zipper({'donnees/page.zip':'x'})},/incomplète/);await refus('archive abîmée : refusée',{archive:Buffer.from('pas une archive')},/remplacer/);await refus('déjà à jour : refusé',{tag:'v'+actuelle},/dernière/);
// Un fichier impossible à remplacer, après d'autres déjà remplacés : tout revient
const mur=path.join(A,'LISEZMOI.md.ancien');fs.mkdirSync(mur);fs.writeFileSync(path.join(mur,'x'),'');const plein=etat();mode={};r=await api('version',{});ok('fichier bloqué : tout est remis en place',r[0]===409&&/Rien n'a changé/.test(r[1].erreur)&&etat()===plein,JSON.stringify(r));fs.rmSync(mur,{recursive:true});ok('dossier intact',etat()===avant);
// Dans la page
const version=async()=>{await p.click('#btreg');await p.click('#regm [data-p=version]')},texte=()=>p.innerText('#vers_c');
mode={code:404};await p.goto(url);await p.waitForSelector('body.ouvert');await version();ok('page : recherche impossible, sans dire « à jour »',await attend(async()=>/Recherche impossible/.test(await texte())),await texte());
mode={tag:'v'+actuelle};await p.click('#vers_c [data-a=chercherMaj]');ok('page : à jour',await attend(async()=>/est à jour/.test(await texte())),await texte());
mode={};await p.click('#vers_c [data-a=chercherMaj]');ok('page : version, taille et nouveautés, sans interpréter le texte reçu',await attend(async()=>{const t=await texte();return/La version 9\.9\.9 est disponible/.test(t)&&/• Un essai <b>brut<\/b>/.test(t)&&/Mo/.test(t)}),await texte());
await api('theme',{theme:'sombre'});await api('memoire/favoris',{valeur:['FUEL1']});const reglages=()=>JSON.stringify(fs.readdirSync(R).filter(f=>f!=='copies').map(f=>[f,fs.readFileSync(path.join(R,f),'utf8')])),rav=reglages(),pav=partie();
// Des changements en attente empêchent le redémarrage
await p.click('#info [data-mon=unites]');await p.fill('#m_unites','123');await p.keyboard.press('Tab');await version();const nd=demandes.length;await p.click('[data-a=installerMaj]');ok('changements en attente : pas de redémarrage',await attend(async()=>/Enregistre ou annule/.test(await p.textContent('#msg')))&&demandes.length===nd);await p.keyboard.press('Control+z');
// L'installation
await p.click('[data-a=installerMaj]');ok('la nouvelle version répond à la même adresse',await attend(async()=>(await api('ici'))[1].actuelle==='9.9.9',60000));ok('l’ancienne s’est arrêtée',await attend(()=>sorti));
ok('la page s’est rechargée seule',await attend(async()=>await p.isVisible('body.ouvert')&&!/Redémarrage/.test(await texte())));await version();mode={tag:'v9.9.9'};await p.click('#vers_c [data-a=chercherMaj]').catch(()=>{});ok('page : à jour en 9.9.9',await attend(async()=>/9\.9\.9/.test(await texte())&&/est à jour/.test(await texte())),await texte());
ok('programme remplacé, sous le nom choisi par le joueur',somme(exe)===crypto.createHash('sha256').update(bon['Starwright.exe']).digest('hex'));ok('paquet au format attendu par la V1',Object.keys(bon).filter(f=>f.endsWith('.exe')).join()==='Starwright.exe'&&Object.keys(bon).filter(f=>f.startsWith('donnees/')).every(f=>/^donnees\/[a-z-]+\.zip$/.test(f)));ok('données et mode d’emploi remplacés',Object.keys(bon).filter(f=>f!=='Starwright.exe').every(f=>fs.readFileSync(path.join(A,f)).equals(bon[f])));
ok('fichiers inconnus de l’archive ignorés',!['intrus.dll','piege.txt','../dehors.txt','../piege.txt','donnees/sous','nouvelle-version'].some(f=>fs.existsSync(path.join(A,f))));ok('fichiers du joueur gardés',fs.readFileSync(path.join(A,'notes du joueur.txt'),'utf8')==='à moi');
ok('anciens fichiers effacés',await attend(()=>!fs.readdirSync(A,{recursive:true}).some(f=>String(f).endsWith('.ancien')),15000),fs.readdirSync(A,{recursive:true}).join());ok('réglages gardés',reglages()===rav);ok('partie intacte',partie()===pav);
}catch(e){ko++;console.log('ARRÊT',e.message.slice(0,600));await p.screenshot({path:'arret.png'}).catch(()=>{})}
await b.close();s.kill();
// Le programme relancé n'est plus notre enfant : on l'arrête par son chemin.
if(WIN)execFileSync('powershell',['-NoProfile','-Command',`Get-Process | Where-Object { $_.Path -eq '${exe}' } | Stop-Process -Force`]);else for(const d of fs.readdirSync('/proc').filter(x=>/^\d+$/.test(x)))try{if(fs.readlinkSync(`/proc/${d}/exe`)===exe)process.kill(+d)}catch{}
G.closeAllConnections();G.close();console.log('échecs',ko);process.exit(ko?1:0)})();
