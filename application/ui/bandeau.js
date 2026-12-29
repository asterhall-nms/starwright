/* Bandeau de navigation rétractable, commun à nos logiciels : le chevron, l'animation, les infobulles et le volet de verre.
   © 2026 Clément Gagnot. PolyForm Noncommercial 1.0.0. Mode d'emploi : charte-graphique/bandeau/LISEZMOI.md

   creerBandeau({
     boite,              l'élément .bandeau, qui contient le <nav>
     decrire(bouton),    { titre, texte, contenu } pour une icône, ou rien. contenu = le HTML du volet, s'il y en a un
     textes(),           { reduire, agrandir } : le nom du bouton, dans la langue en cours
     change(mince),      après un clic sur le chevron : à garder dans les réglages
     fini(mince),        à la fin de l'animation
     verre(element),     pose la lentille. Sans elle, le volet garde son flou et sa teinte
     etroit,             requête média où le menu passe en haut de la page : le bandeau y reste ouvert
     attente,            temps de survol avant le volet, en millisecondes
   }) */
function creerBandeau({boite,decrire,textes,change,fini,verre,etroit='(max-width:820px)',attente=1500}){
  const nav=boite.querySelector('nav'),petit=matchMedia(etroit),ICONES='button,a',BULLE=150,GRACE=220;
  const faire=(balise,classe)=>{const e=document.createElement(balise);e.className=classe;e.hidden=true;return e};
  const bouton=faire('button','b-bouton'),bulle=faire('div','b-bulle'),volet=faire('div','b-volet');
  bouton.type='button';bouton.innerHTML='<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m14.5 6-6 6 6 6"/></svg>';
  nav.id||='b-nav';bouton.setAttribute('aria-controls',nav.id);
  bulle.id='b-bulle';bulle.setAttribute('role','tooltip');volet.setAttribute('role','group');
  bulle.style.setProperty('--b-attente',attente-BULLE+'ms');
  boite.prepend(bouton);document.body.append(bulle,volet);

  let voulu=false,tour=0;                         // voulu = le choix du joueur, même si la fenêtre est trop étroite pour l'appliquer
  const mince=()=>voulu&&!petit.matches;

  /* ---- Réduire et agrandir ---- */
  function nommer(){const t=textes(),n=voulu?t.agrandir:t.reduire;if(!n)return;bouton.setAttribute('aria-label',n);bouton.title=n+' (Ctrl B)';bouton.setAttribute('aria-expanded',!voulu)}
  async function regler(oui,anime=true){
    voulu=!!oui;fermer();oublier();nommer();bouton.hidden=petit.matches;const n=++tour;
    if(anime){boite.classList.add('bouge');boite.offsetWidth}
    boite.classList.toggle('mince',mince());
    await Promise.allSettled(boite.getAnimations().map(a=>a.finished));
    if(n!==tour)return;                           // un autre clic est arrivé entre-temps : c'est lui qui finira
    boite.classList.remove('bouge');fini?.(mince());
  }
  const basculer=()=>{regler(!voulu);change?.(voulu)};
  bouton.addEventListener('click',basculer);
  petit.addEventListener('change',()=>regler(voulu,false));

  /* ---- Survol : l'infobulle d'abord, puis le volet ---- */
  let ici=null,ancre=null,auClavier=false,repos=null,t1=0,t2=0,grace=0,suivant=null,vueA=0,px=-1,py=-1;
  const icone=x=>{const b=x?.closest?.(ICONES);return b&&nav.contains(b)&&!b.closest('.b-pli')?b:null};
  const dedans=(r,e)=>r&&e.clientX>=r.left&&e.clientX<=r.right&&e.clientY>=r.top&&e.clientY<=r.bottom;
  /* Le menu a pu être redessiné pendant l'attente : on reprend alors l'icône qui est sous la souris. */
  const vivante=b=>b.isConnected?b:icone(document.elementFromPoint(px,py));
  function oublier(){
    clearTimeout(t1);clearTimeout(t2);if(!bulle.hidden)vueA=performance.now();bulle.hidden=true;
    if(ici){ici.removeAttribute('aria-describedby');if(ici.dataset.bTitle!=null){ici.title=ici.dataset.bTitle;delete ici.dataset.bTitle}}
    ici=null}
  /* À droite de l'icône, sans jamais sortir de la fenêtre. */
  function placer(e,b,decalage){
    const r=b.getBoundingClientRect(),x=boite.getBoundingClientRect().right+decalage,h=e.offsetHeight;
    e.style.left=x+'px';e.style.top=Math.max(8,Math.min(e===bulle?r.top+r.height/2-Math.min(h/2,26):r.top-8,innerHeight-h-8))+'px'}
  function survoler(b,vite){
    if(b===ici)return;oublier();if(!b||!mince())return;
    const d=decrire(b);if(!d)return;ici=b;
    if(b.title){b.dataset.bTitle=b.title;b.removeAttribute('title')}   // sinon Windows ajoute sa propre infobulle
    t1=setTimeout(()=>{
      bulle.replaceChildren(Object.assign(document.createElement('b'),{textContent:d.titre}));
      if(d.texte)bulle.append(Object.assign(document.createElement('p'),{textContent:d.texte}));
      bulle.classList.toggle('suite',!!d.contenu&&!vite);const v=vivante(b);if(!v)return;bulle.hidden=false;placer(bulle,v,10);v.setAttribute('aria-describedby',bulle.id)
    },vite||performance.now()-vueA<300?0:BULLE);
    if(d.contenu&&!vite)t2=setTimeout(()=>{const v=vivante(b);if(v)montrer(v)},attente)}
  document.addEventListener('pointerover',e=>{
    if(e.pointerType==='touch')return;px=e.clientX;py=e.clientY;const b=icone(e.target);
    if(!volet.hidden){
      if(auClavier)return;
      if(volet.contains(e.target)||b&&(b===ancre||!ancre.isConnected&&dedans(repos,e))){clearTimeout(grace);grace=0;return}
      suivant=b;grace||=setTimeout(()=>{fermer();survoler(suivant)},GRACE);return}
    if(repos){if(dedans(repos,e))return;repos=null}   // on vient de cliquer ici : rien ne s'ouvre avant d'en être sorti
    survoler(b)});
  document.documentElement.addEventListener('pointerleave',()=>{if(volet.hidden)survoler(null);else if(!auClavier){suivant=null;grace||=setTimeout(fermer,GRACE)}});
  nav.addEventListener('focusin',e=>{if(e.target.matches(':focus-visible'))survoler(icone(e.target),true)});
  nav.addEventListener('focusout',()=>{if(volet.hidden)oublier()});
  nav.addEventListener('scroll',()=>{oublier();fermer()});
  nav.addEventListener('click',e=>{
    const b=icone(e.target);if(!b||!mince())return;
    if(b.hasAttribute('data-b-ouvre'))return montrer(b,e.detail===0);
    fermer();oublier();repos=b.getBoundingClientRect()},true);

  /* ---- Le volet ---- */
  function montrer(b,clavier=false){
    const d=mince()&&decrire(b);if(!d?.contenu)return false;
    fermer();oublier();ancre=b;auClavier=clavier;repos=b.getBoundingClientRect();
    volet.innerHTML='<b></b><div class="b-liste"></div>';volet.firstChild.textContent=d.titre;volet.lastChild.innerHTML=d.contenu;volet.setAttribute('aria-label',d.titre);
    volet.hidden=false;placer(volet,b,10);verre?.(volet);b.setAttribute('aria-expanded',true);
    if(clavier)volet.querySelector(ICONES)?.focus();
    return true}
  function fermer(rendre){
    clearTimeout(grace);grace=0;if(volet.hidden)return false;
    volet.hidden=true;auClavier=false;if(ancre?.hasAttribute('aria-expanded'))ancre.setAttribute('aria-expanded',false);
    if(rendre)ancre?.focus();ancre=repos=null;return true}
  volet.addEventListener('click',e=>{if(e.target.closest(ICONES)){repos=null;fermer()}});
  volet.addEventListener('focusout',e=>{if(auClavier&&e.relatedTarget&&!volet.contains(e.relatedTarget))fermer()});
  volet.addEventListener('pointermove',e=>{
    if(matchMedia('(prefers-reduced-motion:reduce)').matches)return;const r=volet.getBoundingClientRect();
    volet.style.setProperty('--lum',Math.round(135+50*((e.clientX-r.left)/r.width-.5)-30*((e.clientY-r.top)/r.height-.5))+'deg')},{passive:true});
  document.addEventListener('pointerdown',e=>{if(!volet.hidden&&!volet.contains(e.target)&&!nav.contains(e.target))fermer()});
  addEventListener('resize',()=>{oublier();fermer()});

  /* ---- Clavier : Ctrl B, flèche droite pour ouvrir le volet, haut et bas dedans, gauche ou Échap pour revenir ---- */
  document.addEventListener('keydown',e=>{
    const pris=()=>{e.preventDefault();e.stopPropagation()};
    if(e.key.toLowerCase()==='b'&&(e.ctrlKey||e.metaKey)&&!e.altKey&&!e.shiftKey&&!document.querySelector('dialog[open]')&&boite.offsetParent&&!petit.matches){pris();return basculer()}
    if(!volet.hidden&&(e.key==='Escape'||e.key==='ArrowLeft'&&volet.contains(e.target))){pris();return fermer(auClavier||volet.contains(document.activeElement))}
    if(e.key==='Escape'&&!bulle.hidden)return oublier();
    if(volet.contains(e.target)&&/^Arrow(Up|Down)$/.test(e.key)){pris();const l=[...volet.querySelectorAll(ICONES)],n=l.indexOf(document.activeElement)+(e.key==='ArrowDown'?1:-1);return l[(n+l.length)%l.length].focus()}
    if(e.key==='ArrowRight'&&icone(e.target)&&montrer(icone(e.target),true))pris();
  },true);

  regler(false,false);
  return{volet,montrer,regler,nommer,fermer:()=>{oublier();return fermer()},get mince(){return mince()}}}
