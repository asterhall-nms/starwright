// Avant une publication : ce qui doit être prêt, vérifié d'un coup. Ne publie rien. node outils/verifier-sortie.js
const fs=require('fs'),path=require('path'),R=path.join(__dirname,'..','..'),lire=f=>{try{return fs.readFileSync(path.join(R,f),'utf8')}catch{return''}},manque=[],il=(v,t)=>{if(!v)manque.push(t)};
const version=/<Version>(.*)<\/Version>/.exec(lire('application/src/StarwrightV2.csproj'))[1],[a]=version.split('.').map(Number);
il(a>=2,`Numéro de version : ${version}. Il doit être plus grand que celui de la V1 (2.0.0 pour la première sortie).`);
il(lire('LICENSE').length>500,'LICENSE : la licence n’est pas encore choisie.');
il(lire('NOUVEAUTES.md').split(/\r?\n/).includes('## '+version),`NOUVEAUTES.md : pas de texte pour la ${version}.`);
for(const f of['README.md','README.fr.md'])il(/\/releases\/latest/.test(lire(f)),f+' : le mode d’emploi pour les joueurs manque.');
const identite=lire('application/src/Identite.cs'),depot=/Depot = "(.*)"/.exec(identite)[1],ici=process.env.GITHUB_REPOSITORY;
il(!ici||ici===depot||/Depots = \[(.*)\]/.exec(identite)[1].includes(`"${ici}"`),`Identite.cs : l’application cherche ses versions dans ${depot}, pas dans ${ici}.`);
for(const f of['README.md','README.fr.md'])il(lire(f).includes(`github.com/${depot}/releases/latest`)&&lire(f).includes(`--repo ${depot}`),`${f} : ses liens ne mènent pas à ${depot}.`);
il(/Liaison = "save-editor\.txt"/.test(identite),'Identite.cs : Asterhall lit save-editor.txt, la version publiée doit écrire ce nom.');
il(!fs.existsSync(path.join(R,'application/ui/pret.js')),'pret.js est encore là : le grisage des versions d’essai doit partir une fois tous les ordres prêts.');
il(!/Version d’essai\. Tu peux/.test(lire('application/ui/app.js')+lire('application/ui/index.html')),'L’avertissement de version d’essai est encore affiché.');
if(manque.length){console.log('Pas prêt à publier :\n- '+manque.join('\n- '));process.exit(1)}console.log('Prêt : '+version);
