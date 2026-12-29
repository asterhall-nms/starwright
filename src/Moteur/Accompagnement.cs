using System.Buffers.Binary;
using System.Numerics;

namespace Moteur;

/// <summary>
/// Fichier d'accompagnement (mf_saveN.hg), format 2004 : 108 entiers petit-boutistes, chiffrés, ou 96
/// pour les versions du jeu de 2024. La longueur d'origine est toujours gardée.
/// Seuls les champs compris sont exposés ; tous les autres sont gardés à l'identique.
/// </summary>
public sealed class Accompagnement
{
    public const int Taille = 432;
    public const int Taille2024 = 384;
    public const uint Marque = 0xEEEEEEBE;
    public const uint Format = 2004;

    private const string FormatAncien =
        "Cette sauvegarde vient d'une ancienne version du jeu. Charge-la et enregistre-la dans le jeu avant de la modifier ici.";
    private const string FormatInconnu =
        "Le format de cette sauvegarde n'est pas reconnu. Rien n'a été modifié.";

    private const int Tours = 6;
    private const uint Delta = 0x9E3779B9;

    // La taille décompressée figure deux fois dans le format 2004 (observé).
    private const int ChampTailleDecompressee = 14;
    private const int ChampTailleFichier = 15;
    private const int ChampTailleDecompresseeBis = 21;

    private readonly uint[] _mots;

    private Accompagnement(uint[] mots) => _mots = mots;

    public uint TailleDecompressee => _mots[ChampTailleDecompressee];

    public uint TailleFichier => _mots[ChampTailleFichier];

    /// <param name="fichier">Contenu chiffré du fichier.</param>
    /// <param name="rang">2 pour save.hg, 3 pour save2.hg, et ainsi de suite.</param>
    public static Accompagnement Dechiffrer(ReadOnlySpan<byte> fichier, uint rang)
    {
        if (fichier.Length is 104 or 360)
            throw new ErreurSauvegarde(FormatAncien);
        if (fichier.Length is not (Taille or Taille2024))
            throw new ErreurSauvegarde(FormatInconnu);

        var mots = new uint[fichier.Length / 4];
        for (var i = 0; i < mots.Length; i++)
            mots[i] = BinaryPrimitives.ReadUInt32LittleEndian(fichier[(i * 4)..]);
        Dechiffrer(mots, Cle(rang));

        // Marque fausse : fichier abîmé, renommé à la main, ou chiffré autrement.
        if (mots[0] != Marque || mots[1] != Format || mots[ChampTailleDecompressee] != mots[ChampTailleDecompresseeBis])
            throw new ErreurSauvegarde(FormatInconnu);
        return new Accompagnement(mots);
    }

    public byte[] Chiffrer(uint rang)
    {
        var mots = (uint[])_mots.Clone();
        Chiffrer(mots, Cle(rang));
        var fichier = new byte[mots.Length * 4];
        for (var i = 0; i < mots.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(fichier.AsSpan(i * 4), mots[i]);
        return fichier;
    }

    public Accompagnement AvecTailles(int tailleDecompressee, int tailleFichier)
    {
        var mots = (uint[])_mots.Clone();
        mots[ChampTailleDecompressee] = (uint)tailleDecompressee;
        mots[ChampTailleDecompresseeBis] = (uint)tailleDecompressee;
        mots[ChampTailleFichier] = (uint)tailleFichier;
        return new Accompagnement(mots);
    }

    // Le premier mot de la clé dépend du rang ; les autres sont le texte « EVADNAYRTNRG ».
    private static uint[] Cle(uint rang) =>
    [
        BitOperations.RotateLeft(rang ^ 0x1422CB8C, 13) * 5 + 0xE6546B64,
        0x44415645,
        0x5259414E,
        0x47524E54,
    ];

    // XXTEA avec un nombre de tours fixe.
    private static void Chiffrer(uint[] mots, uint[] cle)
    {
        var somme = 0u;
        for (var tour = 0; tour < Tours; tour++)
        {
            somme += Delta;
            for (var i = 0; i < mots.Length; i++)
                mots[i] += Melange(mots, cle, somme, i);
        }
    }

    private static void Dechiffrer(uint[] mots, uint[] cle)
    {
        var somme = unchecked(Delta * Tours);
        for (var tour = 0; tour < Tours; tour++)
        {
            for (var i = mots.Length - 1; i >= 0; i--)
                mots[i] -= Melange(mots, cle, somme, i);
            somme -= Delta;
        }
    }

    // Ne dépend que des voisins du mot i, jamais du mot lui-même.
    private static uint Melange(uint[] mots, uint[] cle, uint somme, int i)
    {
        var avant = mots[(i + mots.Length - 1) % mots.Length];
        var apres = mots[(i + 1) % mots.Length];
        var k = cle[(i & 3) ^ (int)((somme >> 2) & 3)];
        return (((apres >> 3) ^ (avant << 4)) + ((apres << 2) ^ (avant >> 5)))
             ^ ((avant ^ k) + (apres ^ somme));
    }
}
