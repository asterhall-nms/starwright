using System.Runtime.InteropServices;

namespace Essais;

/// <summary>
/// Chiffrement écrit une seconde fois, déroulé pas à pas, pour ne pas vérifier le moteur avec lui-même.
/// </summary>
internal static class ChiffreReference
{
    public static byte[] Chiffrer(uint[] mots, uint rang)
    {
        var v = (uint[])mots.Clone();
        var n = v.Length;
        var melange = rang ^ 0x1422CB8Cu;
        uint[] cle = [((melange << 13) | (melange >> 19)) * 5 + 0xE6546B64, 0x44415645, 0x5259414E, 0x47524E54];
        var z = v[n - 1];
        for (uint tour = 1; tour <= 6; tour++)
        {
            var somme = tour * 0x9E3779B9;
            var e = (somme >> 2) & 3;
            for (uint p = 0; p < n; p++)
            {
                var y = v[(p + 1) % n];
                z = v[p] += ((y >> 3 ^ z << 4) + (y << 2 ^ z >> 5)) ^ ((z ^ cle[(p & 3) ^ e]) + (y ^ somme));
            }
        }
        return MemoryMarshal.AsBytes<uint>(v).ToArray();
    }
}
