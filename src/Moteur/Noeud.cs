using System.Buffers.Text;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;

namespace Moteur;

public enum Genre { Objet, Tableau, Texte, Entier, Decimal, Booleen, Nul }

/// <summary>
/// Une valeur du contenu, que l'on peut lire, modifier, déplacer ou copier. Tant qu'elle n'est pas
/// modifiée, elle garde ses octets d'origine et sera réécrite exactement comme le jeu l'avait fait.
/// </summary>
public sealed class Noeud
{
    private readonly List<Noeud>? _enfants;
    private readonly TableNoms _noms;
    private ReadOnlyMemory<byte> _brut;
    private bool _aReconstruire;

    internal Noeud(Genre genre, ReadOnlyMemory<byte> brut, List<Noeud>? enfants, TableNoms noms)
    {
        Genre = genre;
        _brut = brut;
        _enfants = enfants;
        _noms = noms;
        foreach (var enfant in enfants ?? [])
            enfant.Parent = this;
    }

    public Genre Genre { get; }

    public Noeud? Parent { get; private set; }

    /// <summary>Nom du champ tel qu'écrit dans le fichier ; null hors d'un objet.</summary>
    public string? Code { get; internal set; }

    /// <summary>Nom lisible du champ, ou son code s'il n'en a pas ; null hors d'un objet.</summary>
    public string? Nom => Code is null ? null : _noms.Nom(Code);

    public IReadOnlyList<Noeud> Enfants => _enfants ?? [];

    internal ReadOnlyMemory<byte> CleBrute { get; set; }

    // --- Trouver ---

    /// <summary>Champ d'un objet, par son nom lisible ou son code.</summary>
    public Noeud this[string nom] =>
        Champ(nom) ?? throw new ErreurSauvegarde($"Le champ « {nom} » est introuvable.");

    /// <summary>Élément d'un tableau.</summary>
    public Noeud this[int place]
    {
        get
        {
            Exiger(Genre.Tableau);
            if (place < 0 || place >= _enfants!.Count)
                throw new ErreurSauvegarde($"L'élément {place} n'existe pas.");
            return _enfants[place];
        }
    }

    /// <summary>Champ d'un objet, ou null s'il est absent.</summary>
    public Noeud? Champ(string nom)
    {
        Exiger(Genre.Objet);
        var trouves = _enfants!.Where(e => e.Code == nom || e.Nom == nom).Take(2).ToList();
        return trouves.Count switch
        {
            0 => null,
            1 => trouves[0],
            _ => throw new ErreurSauvegarde($"« {nom} » désigne plusieurs champs."),
        };
    }

    /// <summary>Suit un chemin comme « BaseContext/PlayerStateData/Multitools/0/Name ».</summary>
    public Noeud Trouver(string chemin)
    {
        var noeud = this;
        foreach (var etape in chemin.Split('/'))
            noeud = EstPlace(noeud, etape, out var place) ? noeud[place] : noeud[etape];
        return noeud;
    }

    /// <summary>Comme <see cref="Trouver"/>, mais rend null si le chemin n'existe pas dans cette sauvegarde.</summary>
    public Noeud? Chercher(string chemin)
    {
        var noeud = this;
        foreach (var etape in chemin.Split('/'))
        {
            noeud = EstPlace(noeud, etape, out var place) ? noeud.Enfants.ElementAtOrDefault(place)
                : noeud.Genre == Genre.Objet ? noeud.Champ(etape)
                : null;
            if (noeud is null)
                return null;
        }
        return noeud;
    }

    private static bool EstPlace(Noeud noeud, string etape, out int place)
    {
        place = 0;
        return noeud.Genre == Genre.Tableau
            && int.TryParse(etape, NumberStyles.None, CultureInfo.InvariantCulture, out place);
    }

    // --- Lire ---

    public long LireEntier()
    {
        Exiger(Genre.Entier);
        return Utf8Parser.TryParse(_brut.Span, out long valeur, out var lus) && lus == _brut.Length
            ? valeur
            : throw new ErreurSauvegarde("Ce nombre entier est trop grand.");
    }

    /// <summary>
    /// Entier de 32 bits sans signe. Le jeu écrit certaines quantités, dont les monnaies, comme si elles
    /// avaient un signe : au-dessus de 2 147 483 647, le fichier montre un nombre négatif.
    /// </summary>
    public uint LireEntierSansSigne() => LireEntier() switch
    {
        var v and >= int.MinValue and <= uint.MaxValue => unchecked((uint)v),
        _ => throw new ErreurSauvegarde("Ce nombre dépasse 32 bits."),
    };

    /// <summary>Lit un décimal ; un entier est accepté aussi.</summary>
    public double LireDecimal()
    {
        if (Genre is not (Genre.Decimal or Genre.Entier))
            throw MauvaisGenre(Genre.Decimal);
        return double.Parse(_brut.Span, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public bool LireBooleen()
    {
        Exiger(Genre.Booleen);
        return _brut.Span[0] == 't';
    }

    /// <summary>
    /// Texte décodé, pour l'affichage. Un octet hors UTF-8 y devient « � » : pour recopier un texte à
    /// l'identique, utiliser <see cref="Copier"/> et <see cref="RemplacerPar"/>.
    /// </summary>
    public string LireTexte()
    {
        Exiger(Genre.Texte);
        var texte = Encoding.UTF8.GetString(_brut.Span[1..^1]);
        if (!texte.Contains('\\'))
            return texte;

        var sortie = new StringBuilder(texte.Length);
        for (var i = 0; i < texte.Length; i++)
        {
            if (texte[i] != '\\')
            {
                sortie.Append(texte[i]);
                continue;
            }
            i++;
            switch (texte[i])
            {
                case 'b': sortie.Append('\b'); break;
                case 'f': sortie.Append('\f'); break;
                case 'n': sortie.Append('\n'); break;
                case 'r': sortie.Append('\r'); break;
                case 't': sortie.Append('\t'); break;
                case 'u':
                    sortie.Append((char)ushort.Parse(texte.AsSpan(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    i += 4;
                    break;
                default: sortie.Append(texte[i]); break;
            }
        }
        return sortie.ToString();
    }

    // --- Changer une valeur simple. Une valeur identique ne change rien, pas même son écriture. ---

    public void Fixer(long valeur)
    {
        Exiger(Genre.Entier);
        if (LireEntier() != valeur)
            Reecrire(Encoding.ASCII.GetBytes(valeur.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Voir <see cref="LireEntierSansSigne"/>.</summary>
    public void FixerSansSigne(uint valeur)
    {
        if (LireEntierSansSigne() != valeur)
            Fixer(unchecked((int)valeur));
    }

    public void Fixer(double valeur)
    {
        Exiger(Genre.Decimal);
        if (!LireDecimal().Equals(valeur))
            Reecrire(EcritureJson.Decimal(valeur));
    }

    public void Fixer(bool valeur)
    {
        if (LireBooleen() != valeur)
            Reecrire(valeur ? "true"u8.ToArray() : "false"u8.ToArray());
    }

    public void Fixer(string valeur)
    {
        if (LireTexte() != valeur)
            Reecrire(EcritureJson.Texte(valeur));
    }

    // --- Changer la structure ---

    /// <summary>
    /// Copie détachée, champs inconnus compris, à placer ailleurs avec <see cref="Ajouter(Noeud)"/>,
    /// <see cref="Inserer"/> ou <see cref="RemplacerPar"/>.
    /// </summary>
    public Noeud Copier() => new(Genre, _brut, _enfants?.ConvertAll(e =>
    {
        var copie = e.Copier();
        copie.Code = e.Code;
        copie.CleBrute = e.CleBrute;
        return copie;
    }), _noms)
    {
        _aReconstruire = _aReconstruire,
    };

    /// <summary>
    /// Fabrique une valeur neuve et détachée à partir d'un JSON aux noms lisibles, traduits en codes.
    /// Un nom que la table ne sait pas traduire est refusé.
    /// </summary>
    public Noeud Fabriquer(string json)
    {
        try
        {
            using var lu = JsonDocument.Parse(json);
            using var sortie = new MemoryStream();
            Traduire(lu.RootElement, sortie);
            var octets = sortie.ToArray();
            return Analyseur.Analyser(octets, octets.Length, _noms);
        }
        catch (JsonException e)
        {
            throw new ErreurSauvegarde($"Bloc mal formé : {e.Message}");
        }
    }

    /// <summary>Ajoute un élément à la fin d'un tableau.</summary>
    public void Ajouter(Noeud element) => Inserer(Enfants.Count, element);

    /// <summary>Insère un élément dans un tableau ; les suivants sont décalés.</summary>
    public void Inserer(int place, Noeud element)
    {
        Exiger(Genre.Tableau);
        if (place < 0 || place > _enfants!.Count)
            throw new ErreurSauvegarde($"La place {place} n'existe pas.");
        ExigerDetache(element);
        _enfants.Insert(place, element);
        element.Parent = this;
        Marquer();
    }

    /// <summary>Ajoute un champ à la fin d'un objet.</summary>
    public void AjouterChamp(string nom, Noeud valeur)
    {
        if (Champ(nom) is not null)
            throw new ErreurSauvegarde($"Le champ « {nom} » existe déjà.");
        ExigerDetache(valeur);
        valeur.Code = CodeSur(nom);
        valeur.CleBrute = EcritureJson.Texte(valeur.Code);
        _enfants!.Add(valeur);
        valeur.Parent = this;
        Marquer();
    }

    /// <summary>Retire cette valeur de son tableau ou de son objet. Elle peut ensuite être placée ailleurs.</summary>
    public void Retirer()
    {
        var parent = ExigerParent();
        parent._enfants!.Remove(this);
        parent.Marquer();
        Detacher();
    }

    /// <summary>Met une autre valeur à cette place. Dans un objet, le nom du champ reste le même.</summary>
    public void RemplacerPar(Noeud autre)
    {
        var parent = ExigerParent();
        ExigerDetache(autre);
        parent._enfants![parent._enfants.IndexOf(this)] = autre;
        autre.Parent = parent;
        autre.Code = Code;
        autre.CleBrute = CleBrute;
        parent.Marquer();
        Detacher();
    }

    // --- Écrire ---

    internal void Ecrire(Stream sortie)
    {
        if (_aReconstruire)
            EcrireSuite(sortie, e => sortie.Write(e.CleBrute.Span), e => e.Ecrire(sortie));
        else
            sortie.Write(_brut.Span);
    }

    /// <summary>
    /// Écrit la valeur avec les noms lisibles, pour l'affichage. Le résultat est toujours de l'UTF-8
    /// valide, donc pas toujours fidèle à l'octet : ne jamais l'enregistrer comme sauvegarde.
    /// </summary>
    public void EcrireLisible(Stream sortie)
    {
        if (Genre is Genre.Objet or Genre.Tableau)
            EcrireSuite(sortie, e => sortie.Write(EcritureJson.Texte(e.Nom!)), e => e.EcrireLisible(sortie));
        else if (Genre == Genre.Texte && !Utf8.IsValid(_brut.Span))
            sortie.Write(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(_brut.Span)));
        else
            sortie.Write(_brut.Span);
    }

    private void EcrireSuite(Stream sortie, Action<Noeud> ecrireCle, Action<Noeud> ecrireValeur)
    {
        var objet = Genre == Genre.Objet;
        sortie.WriteByte(objet ? (byte)'{' : (byte)'[');
        for (var i = 0; i < _enfants!.Count; i++)
        {
            if (i > 0)
                sortie.WriteByte((byte)',');
            if (objet)
            {
                ecrireCle(_enfants[i]);
                sortie.WriteByte((byte)':');
            }
            ecrireValeur(_enfants[i]);
        }
        sortie.WriteByte(objet ? (byte)'}' : (byte)']');
    }

    /// <summary>Valeur telle qu'elle sera écrite dans le fichier.</summary>
    public override string ToString()
    {
        using var sortie = new MemoryStream();
        Ecrire(sortie);
        return Encoding.UTF8.GetString(sortie.ToArray());
    }

    /// <summary>Vrai si les deux valeurs s'écrivent exactement pareil.</summary>
    internal bool MemesOctets(Noeud autre)
    {
        using var ici = new MemoryStream();
        using var la = new MemoryStream();
        Ecrire(ici);
        autre.Ecrire(la);
        return ici.GetBuffer().AsSpan(0, (int)ici.Length).SequenceEqual(la.GetBuffer().AsSpan(0, (int)la.Length));
    }

    private void Reecrire(byte[] brut)
    {
        _brut = brut;
        Parent?.Marquer();
    }

    private void Marquer()
    {
        for (var noeud = this; noeud is { _aReconstruire: false }; noeud = noeud.Parent)
            noeud._aReconstruire = true;
    }

    private void Detacher()
    {
        Parent = null;
        Code = null;
        CleBrute = default;
    }

    private void Traduire(JsonElement element, Stream sortie)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                sortie.WriteByte((byte)'{');
                var vus = new HashSet<string>();
                foreach (var champ in element.EnumerateObject())
                {
                    var code = CodeSur(champ.Name);
                    if (!vus.Add(code))
                        throw new ErreurSauvegarde($"Le champ « {champ.Name} » est en double.");
                    if (vus.Count > 1)
                        sortie.WriteByte((byte)',');
                    sortie.Write(EcritureJson.Texte(code));
                    sortie.WriteByte((byte)':');
                    Traduire(champ.Value, sortie);
                }
                sortie.WriteByte((byte)'}');
                break;
            case JsonValueKind.Array:
                sortie.WriteByte((byte)'[');
                var premier = true;
                foreach (var enfant in element.EnumerateArray())
                {
                    if (!premier)
                        sortie.WriteByte((byte)',');
                    premier = false;
                    Traduire(enfant, sortie);
                }
                sortie.WriteByte((byte)']');
                break;
            case JsonValueKind.String:
                sortie.Write(EcritureJson.Texte(element.GetString()!));
                break;
            default:
                sortie.Write(Encoding.ASCII.GetBytes(element.GetRawText()));
                break;
        }
    }

    private string CodeSur(string nom) =>
        _noms.Code(nom) ?? (_noms.Connait(nom) ? nom : throw new ErreurSauvegarde($"Nom de champ inconnu : « {nom} »."));

    private Noeud ExigerParent() =>
        Parent ?? throw new ErreurSauvegarde("Cette valeur n'est placée nulle part.");

    private void ExigerDetache(Noeud noeud)
    {
        if (noeud.Parent is not null)
            throw new ErreurSauvegarde("Cette valeur est déjà placée ailleurs : la copier ou la retirer d'abord.");
        for (var ancetre = this; ancetre is not null; ancetre = ancetre.Parent)
            if (ancetre == noeud)
                throw new ErreurSauvegarde("Une valeur ne peut pas être placée dans elle-même.");
    }

    private void Exiger(Genre genre)
    {
        if (Genre != genre)
            throw MauvaisGenre(genre);
    }

    private ErreurSauvegarde MauvaisGenre(Genre attendu) =>
        new($"« {Nom ?? "cette valeur"} » est du genre {Genre}, pas {attendu}.");
}
