using System.Buffers.Binary;
using K4os.Compression.LZ4;

namespace Moteur;

/// <summary>
/// Fichier principal (saveN.hg) : une suite de blocs, chacun précédé d'un en-tête de 16 octets
/// (marque, taille compressée, taille décompressée, zéro), en entiers petit-boutistes.
/// </summary>
public static class Conteneur
{
    public const uint Marque = 0xFEEDA1E5;
    public const int TailleEntete = 16;
    public const int TailleMaxBloc = 0x80000;

    public static byte[] Decompresser(ReadOnlySpan<byte> fichier)
    {
        if (fichier.IsEmpty)
            throw new ErreurSauvegarde("Le fichier de sauvegarde est vide.");

        using var sortie = new MemoryStream();
        var bloc = new byte[TailleMaxBloc];
        var position = 0;
        while (position < fichier.Length)
        {
            if (fichier.Length - position < TailleEntete)
                throw new ErreurSauvegarde($"Fichier tronqué : en-tête de bloc incomplet à l'octet {position}.");

            var entete = fichier.Slice(position, TailleEntete);
            var marque = BinaryPrimitives.ReadUInt32LittleEndian(entete);
            var tailleCompressee = BinaryPrimitives.ReadUInt32LittleEndian(entete[4..]);
            var tailleBloc = BinaryPrimitives.ReadUInt32LittleEndian(entete[8..]);
            var reserve = BinaryPrimitives.ReadUInt32LittleEndian(entete[12..]);

            if (marque != Marque)
                throw new ErreurSauvegarde($"Marque de bloc inconnue à l'octet {position} : 0x{marque:X8}.");
            if (tailleBloc is 0 or > TailleMaxBloc)
                throw new ErreurSauvegarde($"Taille de bloc inattendue à l'octet {position} : {tailleBloc}.");
            if (reserve != 0)
                throw new ErreurSauvegarde($"Quatrième nombre d'en-tête inattendu à l'octet {position} : {reserve}.");

            position += TailleEntete;
            if (tailleCompressee > fichier.Length - position)
                throw new ErreurSauvegarde($"Fichier tronqué : bloc incomplet à l'octet {position}.");

            var compresse = fichier.Slice(position, (int)tailleCompressee);
            var ecrits = LZ4Codec.Decode(compresse, bloc.AsSpan(0, (int)tailleBloc));
            if (ecrits != tailleBloc)
                throw new ErreurSauvegarde($"Bloc illisible à l'octet {position}.");

            sortie.Write(bloc, 0, ecrits);
            position += (int)tailleCompressee;
        }
        return sortie.ToArray();
    }

    public static byte[] Compresser(ReadOnlySpan<byte> contenu)
    {
        using var sortie = new MemoryStream();
        var compresse = new byte[LZ4Codec.MaximumOutputSize(TailleMaxBloc)];
        Span<byte> entete = stackalloc byte[TailleEntete];
        while (!contenu.IsEmpty)
        {
            var bloc = contenu[..Math.Min(contenu.Length, TailleMaxBloc)];
            var taille = LZ4Codec.Encode(bloc, compresse);
            if (taille <= 0)
                throw new ErreurSauvegarde("La compression d'un bloc a échoué.");

            BinaryPrimitives.WriteUInt32LittleEndian(entete, Marque);
            BinaryPrimitives.WriteUInt32LittleEndian(entete[4..], (uint)taille);
            BinaryPrimitives.WriteUInt32LittleEndian(entete[8..], (uint)bloc.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(entete[12..], 0);
            sortie.Write(entete);
            sortie.Write(compresse, 0, taille);
            contenu = contenu[bloc.Length..];
        }
        return sortie.ToArray();
    }
}
