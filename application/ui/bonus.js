/* Les bonus des modules numérotés. La sauvegarde ne garde que « UP_LASER4#12345 » : le numéro, de 0 à 99 999, décide de tout.
   Les tables viennent de outils/modules.py. Elles sont lues au premier besoin, un fichier par tirage. */
/* BON.bonus = [caractéristique du jeu, unité (0 nombre, 1 pour cent, 2 années-lumière, 3 oui), baisse].
   BON.modules[id] = [[rang du bonus, borne basse, borne haute, décimales, 1 valeur variable, 0 toujours la même, -1 non connue, puis le tirage et la table à lire]]. */
let BON=null,bonLu=null;const NUMEROS=100000,TAB=new Map;
const lireBonus=()=>bonLu??=Promise.all(['modules.json','langues/bonus-'+LG+'.json'].map(f=>fetch(f).then(r=>{if(!r.ok)throw Error(f);return r.json()}))).then(([b,noms])=>{BON={...b,noms}}).catch(e=>{bonLu=null;throw e});
/* Une colonne par bonus variable. 0 = ce numéro ne donne pas ce bonus, 1 = la borne basse, puis de pas en pas.
   Un tirage sert à plusieurs modules : le résultat de chaque numéro, et une table par module qui en donne la valeur (voir reunir() dans modules.py). */
const TIR=new Map,lireTirage=n=>{if(!TIR.has(n))TIR.set(n,(async()=>{
  const r=await fetch('tirages/'+n+'.bin');if(!r.ok)throw Error(n);
  const o=await new Response(r.body.pipeThrough(new DecompressionStream('gzip'))).arrayBuffer(),[nb,m]=new Uint32Array(o,0,2),t=8+nb*m*2;
  return{nb,tables:new Uint16Array(o,8,nb*m),bas:new Uint8Array(o,t,NUMEROS),haut:nb>256?new Uint8Array(o,t+NUMEROS,NUMEROS):null}})().catch(e=>{TIR.delete(n);throw e}));return TIR.get(n)};
async function lireTable(id){
  if(TAB.has(id)||!BON.modules[id]?.some(b=>b[4]>0))return;
  TAB.set(id,await Promise.all(BON.modules[id].map(async([,,,,o,n,k])=>{if(o<1)return null;
    const {nb,tables,bas,haut}=await lireTirage(n),c=new Uint16Array(NUMEROS);for(let i=0;i<NUMEROS;i++)c[i]=tables[k*nb+bas[i]+(haut?haut[i]*256:0)];return c})));
}
const lireModules=ids=>lireBonus().then(()=>Promise.all([...new Set(ids)].map(lireTable)));
const aBonus=id=>!!BON?.modules[id],tableLue=id=>!!BON&&(!aBonus(id)||TAB.has(id)||!BON.modules[id].some(b=>b[4]>0));
/* Les bonus d'un module : [{k rang du bonus, v valeur ou null si on ne connaît que les bornes, a, b bornes, d décimales}]. Un bonus absent n'y est pas. */
function bonusDe(id,num){
  const n=num==null||num===''?NaN:+num,connu=n>=0&&n<NUMEROS,T=TAB.get(id);
  return(BON.modules[id]||[]).flatMap(([k,a,b,d,o],i)=>{const e=10**d,x={k,a:a/e,b:b/e,d,v:null};
    if(o===0)x.v=x.b;else if(connu&&o>0&&T){const r=T[i][n];if(!r)return[];x.v=(a+r-1)/e}
    return[x]});
}
/* Le meilleur numéro : d'abord avoir le plus de bonus, puis les plus grandes valeurs. prio = rang du bonus à favoriser, null pour l'équilibre.
   pris = numéros déjà portés par un module identique : deux copies exactes ne sont jamais proposées. */
function meilleurNumero(id,prio,pris=new Set){
  const T=TAB.get(id);if(!T)return null;
  const C=T.flatMap((c,i)=>{if(!c)return[];const [k,a,b]=BON.modules[id][i];return[[c,Math.max(1,b-a),k===prio?1000:1]]});let top=-1,nu=null;
  for(let n=1;n<NUMEROS;n++){let s=0;for(const [c,e,w] of C){const r=c[n];if(r)s+=w*(1+(r-1)/e)}if(s>top+1e-9&&!pris.has(n)){top=s;nu=n}}
  return nu;
}
/* La valeur telle que le jeu l'écrit : un « − » quand le bonus est une baisse. */
function ditBonus(k,v,d){const [,u,moins]=BON.bonus[k];return u===3?$t`Oui`:(moins?'−':'+')+v.toLocaleString(LG,{maximumFractionDigits:d})+(u===1?' %':u===2?' '+$t`al`:'')}
const bornesBonus=x=>x.a===x.b?'':$t`de ${x.a.toLocaleString(LG)} à ${x.b.toLocaleString(LG)}`;
/* Somme par bonus. Sans numéro ou sans table, rien n'est inventé : le module n'est pas compté et partiel vaut vrai. */
function sommeBonus(l){
  const m=new Map;let partiel=false;
  for(const s of l)for(const x of bonusDe(s.id,s.num)){if(x.v==null){partiel=true;continue}if(BON.bonus[x.k][1]===3)continue;const y=m.get(x.k)||{k:x.k,v:0,d:0,n:0};y.v+=x.v;y.d=Math.max(y.d,x.d);y.n++;m.set(x.k,y)}
  return{l:[...m.values()],partiel};
}
