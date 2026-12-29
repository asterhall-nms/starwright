using System.Globalization;
using System.Text;

namespace Moteur;

/// <summary>
/// Écrit une valeur neuve comme le jeu l'écrit : texte en UTF-8 avec le minimum d'échappements,
/// nombre décimal toujours marqué comme tel (« 1.0 »), exposant seulement sous un millionième.
/// </summary>
internal static class EcritureJson
{
    public static byte[] Texte(string valeur)
    {
        var sortie = new StringBuilder("\"");
        foreach (var c in valeur)
        {
            sortie.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\b' => "\\b",
                '\f' => "\\f",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                < ' ' => $"\\u{(int)c:X4}",
                _ => c.ToString(),
            });
        }
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetBytes(sortie.Append('"').ToString());
        }
        catch (EncoderFallbackException)
        {
            throw new ErreurSauvegarde("Ce texte contient un caractère incomplet.");
        }
    }

    public static byte[] Decimal(double valeur)
    {
        if (!double.IsFinite(valeur))
            throw new ErreurSauvegarde("Ce nombre n'est pas valable.");

        // « R » donne les chiffres les plus courts, mais se trompe d'un cran pour quelques puissances de
        // deux (2^-25 par exemple) : « G17 » est alors toujours exact.
        var absolue = Math.Abs(valeur);
        var brut = absolue.ToString("R", CultureInfo.InvariantCulture);
        if (!double.Parse(brut, CultureInfo.InvariantCulture).Equals(absolue))
            brut = absolue.ToString("G17", CultureInfo.InvariantCulture);
        var morceaux = brut.Split('E');
        var exposant = morceaux.Length > 1 ? int.Parse(morceaux[1], CultureInfo.InvariantCulture) : 0;
        var parties = morceaux[0].Split('.');
        var chiffres = parties[0] + (parties.Length > 1 ? parties[1] : "");
        var virgule = parties[0].Length + exposant;

        var zeros = chiffres.Length - chiffres.TrimStart('0').Length;
        chiffres = chiffres[zeros..].TrimEnd('0');
        virgule -= zeros;

        string texte;
        if (chiffres.Length == 0)
            texte = "0.0";
        else if (virgule is > 0 and <= 21)
            texte = chiffres.Length <= virgule
                ? chiffres.PadRight(virgule, '0') + ".0"
                : chiffres[..virgule] + "." + chiffres[virgule..];
        else if (virgule is > -6 and <= 0)
            texte = "0." + new string('0', -virgule) + chiffres;
        else
            texte = chiffres[0] + (chiffres.Length > 1 ? "." + chiffres[1..] : "")
                  + "e" + (virgule - 1).ToString(CultureInfo.InvariantCulture);

        return Encoding.ASCII.GetBytes(double.IsNegative(valeur) ? "-" + texte : texte);
    }
}
