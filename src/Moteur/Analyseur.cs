using System.Text;

namespace Moteur;

/// <summary>
/// Lit le JSON octet par octet. Certains textes du jeu ne sont pas de l'UTF-8 valide : rien n'est
/// converti, chaque valeur est seulement repérée par sa place. Le jeu n'écrit aucun blanc entre les
/// éléments, l'analyse n'en accepte donc pas.
/// </summary>
internal sealed class Analyseur
{
    private const int ProfondeurMax = 200;

    private readonly byte[] _octets;
    private readonly int _fin;
    private readonly TableNoms _noms;
    private int _position;

    private Analyseur(byte[] octets, int fin, TableNoms noms)
    {
        _octets = octets;
        _fin = fin;
        _noms = noms;
    }

    /// <summary>Analyse les <paramref name="fin"/> premiers octets, qui doivent former une seule valeur.</summary>
    public static Noeud Analyser(byte[] octets, int fin, TableNoms noms)
    {
        var analyseur = new Analyseur(octets, fin, noms);
        var noeud = analyseur.LireValeur(default, null, 0);
        if (analyseur._position != fin)
            throw analyseur.Illisible();
        return noeud;
    }

    private Noeud LireValeur(Range cle, string? code, int profondeur)
    {
        if (profondeur > ProfondeurMax)
            throw Illisible();

        var debut = _position;
        List<Noeud>? enfants = null;
        Genre genre;
        switch (Courant)
        {
            case (byte)'{':
                genre = Genre.Objet;
                enfants = LireSuite((byte)'}', estObjet: true, profondeur);
                break;
            case (byte)'[':
                genre = Genre.Tableau;
                enfants = LireSuite((byte)']', estObjet: false, profondeur);
                break;
            case (byte)'"':
                genre = Genre.Texte;
                LireTexte();
                break;
            case (byte)'t':
                genre = Genre.Booleen;
                LireMot("true"u8);
                break;
            case (byte)'f':
                genre = Genre.Booleen;
                LireMot("false"u8);
                break;
            case (byte)'n':
                genre = Genre.Nul;
                LireMot("null"u8);
                break;
            default:
                genre = LireNombre();
                break;
        }
        return new Noeud(genre, _octets.AsMemory(debut, _position - debut), enfants, _noms)
        {
            Code = code,
            CleBrute = code is null ? default : _octets.AsMemory(cle),
        };
    }

    private List<Noeud> LireSuite(byte fermeture, bool estObjet, int profondeur)
    {
        var enfants = new List<Noeud>();
        _position++;
        if (Courant == fermeture)
        {
            _position++;
            return enfants;
        }
        while (true)
        {
            Range cle = default;
            string? code = null;
            if (estObjet)
            {
                var debut = _position;
                LireTexte();
                cle = debut.._position;
                code = Encoding.UTF8.GetString(_octets, debut + 1, _position - debut - 2);
                Attendre((byte)':');
            }
            enfants.Add(LireValeur(cle, code, profondeur + 1));
            if (Courant == fermeture)
            {
                _position++;
                return enfants;
            }
            Attendre((byte)',');
        }
    }

    private void LireTexte()
    {
        Attendre((byte)'"');
        while (Courant != '"')
        {
            if (Courant < 0x20)
                throw Illisible();
            if (Courant == '\\')
            {
                _position++;
                if (Courant == 'u')
                {
                    for (var i = 0; i < 4; i++)
                    {
                        _position++;
                        if (!char.IsAsciiHexDigit((char)Courant))
                            throw Illisible();
                    }
                }
                else if (!"\"\\/bfnrt"u8.Contains(Courant))
                {
                    throw Illisible();
                }
            }
            _position++;
        }
        _position++;
    }

    private Genre LireNombre()
    {
        var genre = Genre.Entier;
        if (Courant == '-')
            _position++;
        if (Courant == '0')
            _position++;
        else
            LireChiffres();
        if (Courant == '.')
        {
            genre = Genre.Decimal;
            _position++;
            LireChiffres();
        }
        if (Courant is (byte)'e' or (byte)'E')
        {
            genre = Genre.Decimal;
            _position++;
            if (Courant is (byte)'+' or (byte)'-')
                _position++;
            LireChiffres();
        }
        return genre;
    }

    private void LireChiffres()
    {
        if (!char.IsAsciiDigit((char)Courant))
            throw Illisible();
        while (char.IsAsciiDigit((char)Courant))
            _position++;
    }

    private void LireMot(ReadOnlySpan<byte> mot)
    {
        if (!_octets.AsSpan(_position, _fin - _position).StartsWith(mot))
            throw Illisible();
        _position += mot.Length;
    }

    private void Attendre(byte attendu)
    {
        if (Courant != attendu)
            throw Illisible();
        _position++;
    }

    private byte Courant => _position < _fin ? _octets[_position] : (byte)0;

    private ErreurSauvegarde Illisible() => new($"Contenu illisible à l'octet {_position}.");
}
