// Les réglages : repris de la V1 une seule fois, jamais modifiés chez elle, gardés ensuite ; port et clé donnés par la version précédente. Sans navigateur.
// APPLI=<programme> node essais/reglages.js <dossier contenant save5.hg et mf_save5.hg>
const fs=require('fs'),path=require('path'),os=require('os'),net=require('net'),{spawn}=require('child_process');(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'reg-')),D=path.join(T,'st_1'),V1=path.join(T,'v1'),R=path.join(T,'d');fs.mkdirSync(D);fs.mkdirSync(V1);for(const f of['save5.hg','mf_save5.hg'])fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':x??'')};
const A={'langue.txt':'de-DE','theme.txt':'sombre','jeu-ouvert.txt':'oui','apercus.json':'{"0x12":["_COCK_A"]}','raccourcis.json':'[["page","vaisseaux"]]','favoris.json':'["FUEL1"]','conseils.json':'["abc"]','bilan.json':'{"depuis":"2026-12-26","n":{"x":3}}'};
for(const[f,t]of Object.entries(A))fs.writeFileSync(path.join(V1,f),t);fs.mkdirSync(path.join(V1,'Copies de sécurité'));fs.writeFileSync(path.join(V1,'autre.txt'),'x');
const lancer=async(plus={},...a)=>{const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(R,'copies'),'--sans-fenetre','--rester',...a],{env:{...process.env,EDITEUR_ESSAI_V1:V1,EDITEUR_ESSAI_DOSSIER:path.join(T,'coin'),EDITEUR_ESSAI_LIAISON:path.join(T,'commun'),...plus}}),[base,cle]=(await new Promise((r,n)=>{s.stdout.on('data',d=>r(String(d).trim()));s.on('exit',c=>n(Error('arrêté, '+c)))})).split('/#');
  return{base,cle,fin:()=>new Promise(r=>{s.on('exit',r);s.kill()}),api:(u,c)=>fetch(base+'/api/'+u,{method:c?'POST':'GET',headers:{'X-Cle':cle},...(c?{body:JSON.stringify(c)}:{})}).then(async r=>[r.status,await r.json().catch(()=>null)])}};
const lire=f=>fs.existsSync(path.join(R,f))?fs.readFileSync(path.join(R,f),'utf8'):null;let x;
try{
// Un choix déjà fait ici passe avant celui de la V1
fs.mkdirSync(R);fs.writeFileSync(path.join(R,'theme.txt'),'clair');x=await lancer();
ok('les huit réglages repris, sauf celui déjà choisi ici',Object.keys(A).every(f=>lire(f)===(f==='theme.txt'?'clair':A[f])),fs.readdirSync(R).join());ok('rien d’autre',lire('autre.txt')===null);
ok('la page les reçoit',(await x.api('langue'))[1].langue==='de-DE'&&(await x.api('memoire/favoris'))[1].valeur[0]==='FUEL1'&&(await x.api('memoire/bilan'))[1].valeur.n.x===3&&(await x.api('apercus'))[1]['0x12'][0]==='_COCK_A'&&(await x.api('parties'))[1].libre===true,JSON.stringify((await x.api('parties'))[1]).slice(0,200));
// Changés ici, ils le restent ; la V1 garde les siens
await x.api('memoire/favoris',{valeur:[]});await x.api('jeu-ouvert',{libre:false});await x.api('langue',{langue:'it-IT'});let r=await x.api('memoire/raccourcis',{valeur:'x'.repeat(70000)});ok('réglage trop long refusé',r[0]===409&&/trop long/.test(r[1].erreur)&&lire('raccourcis.json')===A['raccourcis.json'],JSON.stringify(r));r=await x.api('memoire/inconnu',{valeur:1});ok('réglage inconnu refusé',r[0]===409);await x.fin();
fs.writeFileSync(path.join(R,'conseils.json'),'{abîmé');x=await lancer();ok('gardés à la réouverture, sans reprise',lire('favoris.json')==='[]'&&lire('jeu-ouvert.txt')===null&&(await x.api('langue'))[1].langue==='it-IT');r=await x.api('memoire/conseils');ok('réglage abîmé ignoré',r[0]===200&&r[1].valeur===null,JSON.stringify(r));await x.fin();
ok('réglages de la V1 intacts',Object.entries(A).every(([f,t])=>fs.readFileSync(path.join(V1,f),'utf8')===t)&&fs.readdirSync(V1).length===10);
// Relancée par une version précédente, la V1 comprise : même port, même clé
const port=await new Promise(r=>{const s=net.createServer().listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>r(p))})}),cle='Az09'.repeat(6);x=await lancer({EDITEUR_CLE:cle,EDITEUR_ATTENDRE:'999999'},'--port',String(port));ok('port et clé repris',x.base.endsWith(':'+port)&&x.cle===cle&&(await x.api('ici'))[0]===200);await x.fin();
x=await lancer({EDITEUR_CLE:'court'});ok('clé trop courte : une neuve est tirée',/^[0-9A-F]{48}$/.test(x.cle),x.cle);await x.fin();
}catch(e){ko++;console.log('ARRÊT',e.message.slice(0,500));await x?.fin()}
console.log('échecs',ko);process.exit(ko?1:0)})();
