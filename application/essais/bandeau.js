// Bandeau rétractable : animation, infobulles, volet de verre, clavier, choix gardé : node essais/bandeau.js <dossier contenant une sauvegarde> [dossier des images]
const{chromium}=require('playwright'),fs=require('fs'),os=require('os'),path=require('path'),{spawn}=require('child_process');(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'bandeau-')),D=path.join(T,'st_1'),IMG=process.argv[3];fs.mkdirSync(D);if(IMG)fs.mkdirSync(IMG,{recursive:true});
for(const f of fs.readdirSync(process.argv[2]).filter(f=>/^(mf_)?save\d*\.hg$/.test(f))){fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));fs.chmodSync(path.join(D,f),0o644)}
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(T,'copies'),'--sans-fenetre','--rester']),url=await new Promise(r=>s.stdout.on('data',d=>r(String(d).trim())));
const b=await chromium.launch({channel:process.env.NAVIGATEUR,args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']});
let ko=0;const ok=(n,v,x)=>{if(!v)ko++;console.log((v?'ok ':'KO ')+n,v?'':JSON.stringify(x)??'')};
const ouvrir=async o=>{const p=await b.newPage({locale:'fr-FR',viewport:{width:1366,height:768},...o});p.setDefaultTimeout(45000);p.on('pageerror',e=>ok('erreur de page',false,e.message));await p.goto(url);await p.waitForSelector('body.ouvert');return p};
let p=await ouvrir();
// Loin de l'accueil : ses vues 3D tournent sans arrêt, et sans carte graphique elles bloquent la page plusieurs secondes
await p.click('[data-p=cherche]');
const L=()=>p.$eval('#bandeau',e=>Math.round(e.getBoundingClientRect().width)),vu=q=>p.locator(q).isVisible(),fini=()=>p.waitForFunction(()=>!document.querySelector('.bouge')),photo=async n=>{if(IMG)await p.screenshot({path:path.join(IMG,n+'.png')})},loin=()=>p.mouse.move(900,740),attendre=n=>p.waitForTimeout(n);
const icones=()=>p.$$eval('#nav>button:not(.b-seul,.outm) .i:first-child,.grp>button .i:first-child',l=>l.map(e=>{const r=e.getBoundingClientRect();return[Math.round(r.left*10)/10,Math.round(r.top)]}).filter(x=>x[0]));
ok('ouvert au départ',await L()===252);ok('aucune infobulle quand il est ouvert',await(async()=>{await p.hover('[data-groupe=outils]');await attendre(300);return!await vu('.b-bulle')})());await photo('ouvert');
// L'animation, image par image
const suivre=()=>p.evaluate(()=>new Promise(fin=>{const B=document.getElementById('bandeau'),M=document.getElementById('main'),R=[];document.querySelector('.b-bouton').click();let n=0;(function f(){const r=B.getBoundingClientRect(),m=M.getBoundingClientRect(),i=document.querySelector('[data-groupe=outils] .i').getBoundingClientRect();R.push({l:r.width,trou:Math.abs(m.left-r.right),droite:Math.abs(m.right-innerWidth),x:i.left,y:i.top,t:performance.now()});if(!B.classList.contains('bouge')&&n++>2)return fin(R);requestAnimationFrame(f)})()}));
const avant=await icones();let R=await suivre();
const entre=R.filter(x=>x.l>63&&x.l<251).length,mono=(R,s)=>R.every((x,i)=>!i||(x.l-R[i-1].l)*s>=-.01);
ok('il se réduit par étapes, sans revenir en arrière',entre>=3&&mono(R,-1)&&await L()===62,[entre,await L()]);
ok('la page suit le bord à chaque image',R.every(x=>x.trou<1.1&&x.droite<1.1),R.find(x=>x.trou>=1.1));
ok('les icônes ne bougent pas',JSON.stringify(await icones())===JSON.stringify(avant),[avant,await icones()]);
ok('le menu ne défile pas',await p.$eval('#nav',e=>e.scrollHeight<=e.clientHeight&&e.scrollWidth<=e.clientWidth),await p.$eval('#nav',e=>[e.scrollHeight,e.clientHeight,e.scrollWidth,e.clientWidth]));
await loin();await attendre(250);await photo('reduit');
// Infobulle
await p.hover('[data-groupe=personnage]');await attendre(500);ok('infobulle au survol',await vu('.b-bulle')&&/Personnage/.test(await p.innerText('.b-bulle'))&&/missions/.test(await p.innerText('.b-bulle')));ok('pas encore de volet',!await vu('.b-volet'));await photo('infobulle');
await attendre(1200);ok('volet après 1,5 seconde',await vu('.b-volet')&&!await vu('.b-bulle')&&await p.locator('.b-volet button').count()===6);await attendre(250);ok('lentille posée',/url/.test(await p.$eval('.b-volet',e=>getComputedStyle(e).backdropFilter)));await photo('volet');
// Passer de l'icône au volet, puis en sortir
const v=await p.locator('.b-volet').boundingBox();await p.mouse.move(v.x+60,v.y+80,{steps:12});await attendre(400);ok('il reste quand la souris y entre',await vu('.b-volet'));
await p.mouse.move(900,740,{steps:4});await attendre(450);ok('il se ferme quand elle en sort',!await vu('.b-volet'));
await p.hover('[data-groupe=personnage]');await p.waitForSelector('.b-volet');await p.click('.b-volet [data-p=missions]');ok('une ligne du volet ouvre sa page',await vu('#p_missions')&&!await vu('.b-volet'));
ok('l’icône du groupe reste marquée',await p.$eval('[data-groupe=personnage]',e=>getComputedStyle(e).backgroundColor!=='rgba(0, 0, 0, 0)'));
// Clic : la page d'accueil de la section, même quand on y est déjà
for(const[g,q]of[['personnage','avoir'],['personnage','avoir'],['vaisseaux','vaisseaux'],['outils','outils'],['monde','voyages'],['coffres','lieu']]){await p.click(`[data-groupe=${g}]`);ok('clic sur '+g,await vu('#p_'+q)&&await L()===62)}
await p.click('[data-groupe=vaisseaux]');await attendre(1900);ok('rien ne s’ouvre là où l’on vient de cliquer',!await vu('.b-volet')&&!await vu('.b-bulle'));
await p.locator('#l_ship [data-l]').first().click();await p.click('[data-groupe=vaisseaux]');ok('depuis un vaisseau, retour à la liste',await vu('#p_vaisseaux'));
// Liens utiles
await p.click('.lienm');ok('liens utiles au clic',await vu('.b-volet')&&await p.locator('.b-volet [data-a=lien]').count()===6);await p.keyboard.press('Escape');ok('Échap referme le volet',!await vu('.b-volet'));
// Clavier
await loin();await p.focus('[data-groupe=personnage]');await p.keyboard.press('ArrowRight');ok('flèche droite ouvre le volet',await vu('.b-volet')&&await p.evaluate(()=>document.activeElement.closest('.b-volet')&&document.activeElement.dataset.p==='avoir'));
await p.keyboard.press('ArrowDown');ok('flèche bas',await p.evaluate(()=>document.activeElement.dataset.p==='apparence'));await p.keyboard.press('Escape');ok('Échap rend l’icône',!await vu('.b-volet')&&await p.evaluate(()=>document.activeElement.dataset.groupe==='personnage'));
await p.keyboard.press('Tab');ok('les sous-menus cachés ne prennent pas le clavier',await p.evaluate(()=>!document.activeElement.closest('.b-pli')));
// Point des changements en attente
await p.click('[data-groupe=personnage]');await p.fill('#m_unites','123');await p.press('#m_unites','Tab');ok('changement signalé sur l’icône',await p.$eval('[data-grp=personnage]',e=>!!e.querySelector('.pt')));await loin();await attendre(200);await photo('modifie');await p.click('#foot [data-a=annuler]');
// Déplacer un objet vers un lieu du volet
await p.locator('#nav>[data-l]').first().click();await p.locator('#tabs button').first().click();const src=p.locator('.slot:not(.vide)').first();
if(await src.count()){const n=await p.locator('.slot:not(.vide)').count(),a=await src.boundingBox(),g=await p.locator('[data-groupe=coffres]').boundingBox();
 await p.mouse.move(a.x+20,a.y+20);await p.mouse.down();await p.mouse.move(a.x+40,a.y+30,{steps:3});await p.mouse.move(g.x+20,g.y+15,{steps:5});await p.mouse.move(g.x+24,g.y+15,{steps:3});await attendre(600);await p.mouse.move(g.x+22,g.y+16);ok('le volet s’ouvre pendant le déplacement',await vu('.b-volet'));
 if(await vu('.b-volet')){const z=await p.locator('.b-volet [data-l]').nth(1).boundingBox();await p.mouse.move(z.x+40,z.y+12,{steps:4});await p.mouse.up();await attendre(300);ok('objet parti dans le coffre',await p.locator('.slot:not(.vide)').count()===n-1&&!await vu('.b-volet'));await p.click('#foot [data-a=annuler]')}else await p.mouse.up()}
// Fluidité sur les pages les plus chargées
if(process.env.CI)console.log('   accueil : pas mesuré ici, faute de carte graphique');
for(const[n,q]of[...process.env.CI?[]:[['accueil','[data-p=accueil]']],['soute','#nav>[data-l]'],['vaisseaux','[data-groupe=vaisseaux]']]){await p.click(q);await attendre(700);for(const sens of[1,-1]){R=await suivre();const d=R.slice(1).map((x,i)=>x.t-R[i].t).sort((a,b)=>a-b);console.log(`   ${n} : ${R.length} images, médiane ${d[d.length>>1].toFixed(0)} ms, pire ${d.at(-1).toFixed(0)} ms`);ok('allure régulière, '+n,mono(R,sens)&&R.every(x=>x.trou<1.1))}}
await p.click('[data-groupe=personnage]');const pas=(await icones()).slice(2,-1).map((x,i,l)=>i?x[1]-l[i-1][1]:40);ok('groupe ouvert : icônes à intervalle égal',pas.every(x=>x===40),pas);
// Deux clics rapprochés, puis le raccourci
await p.click('.b-bouton');await attendre(90);await p.click('.b-bouton');await fini();ok('deux clics : retour au départ',await L()===62);
await p.keyboard.press('Control+b');await fini();ok('Ctrl B agrandit',await L()===252);await loin();await attendre(150);await photo('rouvert');ok('groupe ouvert retrouvé',await p.locator('.grp.ouv').count()===1);
await p.keyboard.press('Control+b');await fini();await attendre(200);
// Atelier : la vue 3D prend la place gagnée
await p.click('[data-groupe=vaisseaux]');if(await p.locator('#l_ship [data-a=corvetteNeuve]').isEnabled()){await p.click('#l_ship [data-a=corvetteNeuve]');await p.waitForSelector('#atk button');await p.click('.b-bouton');await fini();await attendre(300);const t=()=>p.$eval('#atv canvas',c=>[c.width,Math.round(c.parentNode.clientWidth*devicePixelRatio)]);let x=await t();ok('atelier, bandeau ouvert',Math.abs(x[0]-x[1])<3,x);await p.click('.b-bouton');await fini();await attendre(300);x=await t();ok('atelier, bandeau réduit',Math.abs(x[0]-x[1])<3,x);await p.hover('[data-groupe=vaisseaux]');await p.waitForSelector('.b-volet');await attendre(400);await photo('atelier')}
await p.close();
// Choix gardé, fenêtre étroite, animations réduites, thème clair et anglais
p=await ouvrir({reducedMotion:'reduce',colorScheme:'dark'});ok('choix gardé à la réouverture',await L()===62);await p.click('.b-bouton');await fini();ok('sans animation si Windows le demande',await L()===252);await p.click('.b-bouton');await fini();
await p.hover('[data-groupe=vaisseaux]');await p.waitForSelector('.b-volet');await photo('volet-sombre');await loin();
await p.setViewportSize({width:760,height:768});await attendre(200);ok('fenêtre étroite : menu en haut, ouvert, sans chevron',await L()===760&&!await vu('.b-bouton')&&await p.locator('[data-groupe=outils] .b-texte').evaluate(e=>getComputedStyle(e).opacity)==='1',await L());await photo('etroit');
await p.setViewportSize({width:1366,height:768});await attendre(200);ok('élargie : le choix revient',await L()===62);
await b.close();s.kill();console.log('échecs',ko);process.exit(ko?1:0)})().catch(e=>{console.log('ARRÊT',e.message);process.exit(1)});
