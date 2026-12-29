// Fabrique l'archive à publier, celle que la mise à jour sait installer : le programme, ses données, le mode d'emploi et les licences. Rien d'autre.
// node outils/paquet.js <dossier publié> <sortie.zip>
const fs=require('fs'),path=require('path'),zlib=require('zlib'),RACINE=path.join(__dirname,'..','..');
/** Écrit une archive zip. entrees : { nom : contenu }. */
function zipper(entrees){
  const corps=[],table=[];let ou=0;
  for(const[nom,contenu]of Object.entries(entrees)){
    const n=Buffer.from(nom),b=Buffer.from(contenu),petit=zlib.deflateRawSync(b,{level:6}),serre=petit.length<b.length*.98,d=serre?petit:b,m=Buffer.alloc(26);
    m.writeUInt16LE(20,0);m.writeUInt16LE(0x800,2);m.writeUInt16LE(serre?8:0,4);m.writeUInt32LE(0x5b210000,6);/* 1er janvier 2025 : même contenu, même archive */m.writeUInt32LE(zlib.crc32(b),10);m.writeUInt32LE(d.length,14);m.writeUInt32LE(b.length,18);m.writeUInt16LE(n.length,22);
    const tete=Buffer.concat([Buffer.from('PK\x03\x04'),m,n]),fin=Buffer.alloc(14);fin.writeUInt32LE(ou,10);
    corps.push(tete,d);table.push(Buffer.from('PK\x01\x02'),Buffer.from([20,0]),m,fin,n);ou+=tete.length+d.length;
  }
  const t=Buffer.concat(table),z=Buffer.alloc(22),nb=Object.keys(entrees).length;z.write('PK\x05\x06',0,'latin1');z.writeUInt16LE(nb,8);z.writeUInt16LE(nb,10);z.writeUInt32LE(t.length,12);z.writeUInt32LE(ou,16);
  return Buffer.concat([...corps,t,z]);
}
/** Le contenu du paquet, depuis le dossier où l'application a été publiée. */
function contenu(dossier){
  const exe=['StarwrightV2.exe','StarwrightV2'].find(f=>fs.existsSync(path.join(dossier,f)));if(!exe)throw Error('Programme introuvable dans '+dossier);
  // La V1 et Asterhall n'acceptent que ce nom (ou celui de la V1) : avec un autre, ils jugent l'archive incomplète.
  const o={'Starwright.exe':fs.readFileSync(path.join(dossier,exe))};
  for(const f of fs.readdirSync(path.join(dossier,'donnees')).sort()){if(!/^[a-z-]+\.zip$/.test(f))throw Error('Fichier inattendu : donnees/'+f);o['donnees/'+f]=fs.readFileSync(path.join(dossier,'donnees',f))}
  // outils/verifier-sortie.js exige la licence avant une publication.
  for(const f of['LISEZMOI.md','LICENCES-TIERS.md','LICENSE'])if(fs.existsSync(path.join(RACINE,f)))o[f]=fs.readFileSync(path.join(RACINE,f));else if(f!=='LICENSE')throw Error(f+' manque');
  return o;
}
module.exports={zipper,contenu};
if(require.main===module){const[d,s]=process.argv.slice(2),o=contenu(d),z=zipper(o);fs.writeFileSync(s,z);console.log(path.basename(s)+' : '+(z.length/1e6).toFixed(1)+' Mo, '+Object.keys(o).join(', '))}
