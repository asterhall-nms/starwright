//! Relit une sauvegarde avec le paquet `nms-save`, écrit par d'autres, pour contrôler le moteur.
//! Utilisation : lecteur-independant <saveN.hg> <rang : 2 pour save.hg, 3 pour save2.hg...>
//! Le contenu décompressé est écrit sur la sortie standard, le constat sur la sortie d'erreur.

use std::io::Write;
use std::path::Path;

use nms_save::{StorageSlot, decompress_save, read_metadata};

fn main() -> Result<(), Box<dyn std::error::Error>> {
    let args: Vec<String> = std::env::args().collect();
    let [_, chemin, rang] = args.as_slice() else {
        return Err("arguments attendus : <saveN.hg> <rang>".into());
    };
    let chemin = Path::new(chemin);
    let nom = chemin.file_name().ok_or("nom de fichier absent")?;
    let mut nom_mf = std::ffi::OsString::from("mf_");
    nom_mf.push(nom);
    let emplacement = *StorageSlot::ALL
        .get(rang.parse::<usize>()?)
        .ok_or("rang inconnu")?;

    let brut = std::fs::read(chemin)?;
    let contenu = decompress_save(&brut)?;
    let infos = read_metadata(&std::fs::read(chemin.with_file_name(nom_mf))?, emplacement)?;

    // `read_metadata` essaie d'autres rangs en cas d'échec : on exige ici le bon.
    if infos.decrypted_with_slot != emplacement {
        return Err("accompagnement chiffré pour un autre rang".into());
    }
    if infos.decompressed_size as usize != contenu.len() || infos.compressed_size as usize != brut.len() {
        return Err("tailles annoncées différentes des tailles réelles".into());
    }
    eprintln!(
        "nms-save : format {}, {} octets compressés, {} octets de contenu, tailles exactes",
        infos.format_version, brut.len(), contenu.len()
    );
    std::io::stdout().write_all(&contenu)?;
    Ok(())
}
