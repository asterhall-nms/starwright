// Dessine nos images des pièces de corvette dont le jeu n'a qu'une image provisoire, à partir de leurs modèles 3D.
// APPLI=<programme> node application/outils/dessiner-icones.js <dossier d'une sauvegarde> [dossier de sortie] ; puis relancer convertir.py.
const{chromium}=require('playwright'),fs=require('fs'),path=require('path'),os=require('os'),{spawn}=require('child_process');
// image du jeu (sans « buildable_biggs_big_ ») : pièce à dessiner, quarts de tour, et 1 pour une simple silhouette (aucun modèle de cette pièce : celle d'un habitacle ordinaire)
const PIECES={hab1x2_e:['B_HAB_A',0,1],hab1x2_f:['B_HAB_A',0,1],hab1x1_e:['B_HAB1_A',0,1],hab1x1_f:['B_HAB1_A',0,1],lnd1x1_d:['B_LND_D',0],lan1x2_b:['B_LAN_B',1],wng1x2_y:['B_WNG_Y',0],
  tur1x1_f:['B_TUR_F',0],tru1x1_i:['B_TRU_I',0],alk1x1_d:['B_ALK_D',2],str1x1_y_k_ne:['B_STR_K_Y_NE',2],str1x1_y_l_ne:['B_STR_L_Y_NE',2],str1x1_y_m_ne:['B_STR_M_Y_NE',2],str1x1_y_n_ne:['B_STR_N_Y_NE',3],
  str1x1_ah_netb:['B_STR_AH_NETB',1],str1x1_ai_netb:['B_STR_AI_NETB',1],str1x1_am_ne:['B_STR_AM_NE',1],str1x1_an_ne:['B_STR_AN_NE',1],gen1x1_5:['B_GEN_5',2],con1x1_4:['B_CON_4',0],deco1x1_u:['B_DECO_U',0]};
const TOUR=[[0,0,1],[1,0,0],[0,0,-1],[-1,0,0]];
(async()=>{
const T=fs.mkdtempSync(path.join(os.tmpdir(),'ic-')),D=path.join(T,'st_1'),S=process.argv[3]||path.join(__dirname,'nos-icones');fs.mkdirSync(D);fs.mkdirSync(S,{recursive:true});
for(const f of fs.readdirSync(process.argv[2]).filter(f=>/^(mf_)?save\d*\.hg$/.test(f)))fs.copyFileSync(path.join(process.argv[2],f),path.join(D,f));
const s=spawn(process.env.APPLI,['--dossier',D,'--copies',path.join(T,'copies'),'--sans-fenetre','--rester']),url=await new Promise(r=>s.stdout.on('data',d=>r(String(d).trim())));
const b=await chromium.launch({args:['--use-gl=swiftshader','--enable-unsafe-swiftshader']}),p=await b.newPage();await p.goto(url);await p.waitForSelector('body.ouvert');
const I=await p.evaluate(async L=>{const v=creerVue(),R={};
 for(const[n,id,a,ombre]of L){const i=new Image;i.src=await v.vignette('Corvette',[{id,p:[0,0,0],u:[0,1,0],a,c:0}],null,384,384);await i.decode();
  // recadrée sur la pièce, comme les images du jeu
  const c=document.createElement('canvas'),x=c.getContext('2d',{willReadFrequently:true});c.width=c.height=384;x.drawImage(i,0,0);const d=x.getImageData(0,0,384,384).data;let g=384,h=384,e=0,b=0;
  for(let k=3;k<d.length;k+=4)if(d[k]>20){const X=(k>>2)%384,Y=(k>>2)/384|0;g=Math.min(g,X);e=Math.max(e,X);h=Math.min(h,Y);b=Math.max(b,Y)}
  const l=e-g+1,t=b-h+1,z=236/Math.max(l,t);c.width=c.height=256;if(ombre)x.filter='brightness(0) invert(.55)';x.drawImage(i,g,h,l,t,(256-l*z)/2,(256-t*z)/2,l*z,t*z);R[n]=c.toDataURL('image/webp',.9)}
 v.fermer();return R},Object.entries(PIECES).map(([n,[id,q,o]])=>[n,id,TOUR[q],o]));
for(const[n,u]of Object.entries(I))fs.writeFileSync(path.join(S,'buildable_biggs_big_'+n+'.webp'),Buffer.from(u.split(',')[1],'base64'));
await b.close();s.kill();fs.rmSync(T,{recursive:true,force:true});console.log(Object.keys(I).length+' images dans '+S)})().catch(e=>{console.log(e.message);process.exit(1)});
