using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moteur;

namespace Editeur;

/// <summary>
/// Le petit serveur qui relie la page au moteur. Il n'écoute que ce PC. Un site ouvert dans un navigateur ne peut pas s'en servir :
/// il lui faudrait l'adresse exacte, et la clé tirée au hasard à chaque démarrage.
/// </summary>
sealed class Serveur(Archives archives, Partages partages, Reglages reglages, string cle, string[] args)
{
    static readonly Dictionary<string, string> Types = new()
    {
        [".html"] = "text/html; charset=utf-8", [".js"] = "text/javascript; charset=utf-8", [".css"] = "text/css; charset=utf-8", [".json"] = "application/json; charset=utf-8",
        [".webp"] = "image/webp", [".ico"] = "image/x-icon", [".svg"] = "image/svg+xml", [".woff2"] = "font/woff2", [".bin"] = "application/octet-stream",
    };
    const string Regles = "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; script-src 'self'; connect-src 'self' data: blob:; worker-src 'self' blob:; object-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    readonly TaskCompletionSource _fin = new();
    readonly byte[] _cle = Encoding.ASCII.GetBytes(cle);
    int _port, _presents; bool _vu; DateTime _parti = DateTime.UtcNow;

    public async Task<int> Demarrer(int port)
    {
        var b = WebApplication.CreateEmptyBuilder(new());
        b.WebHost.UseKestrelCore().ConfigureKestrel(k => { k.Listen(IPAddress.Loopback, port); k.AddServerHeader = false; });
        var app = b.Build();
        app.Run(Repondre);
        app.Lifetime.ApplicationStopping.Register(Arreter); // arrêt demandé par le système
        await app.StartAsync();
        _port = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()).Port;
        return _port;
    }

    public void Arreter() => _fin.TrySetResult();

    /// <summary>Rend la main quand la fenêtre est fermée, ou quand la page n'est plus là depuis quelques secondes.</summary>
    public async Task Attendre(bool rester)
    {
        while (await Task.WhenAny(_fin.Task, Task.Delay(1000)) != _fin.Task)
            // Après une coupure, la page se reconnecte en 1,5 seconde : un rechargement ne doit pas arrêter l'application.
            if (!rester && _vu && Volatile.Read(ref _presents) == 0 && DateTime.UtcNow - _parti > TimeSpan.FromSeconds(6)) return;
    }

    async Task Repondre(HttpContext x)
    {
        var r = x.Response;
        r.Headers.XContentTypeOptions = "nosniff"; r.Headers.ContentSecurityPolicy = Regles; r.Headers["Referrer-Policy"] = "no-referrer";
        if (x.Request.Host.Value != $"127.0.0.1:{_port}") { r.StatusCode = 403; return; }
        string chemin = x.Request.Path.Value ?? "/";
        if (!chemin.StartsWith("/api/")) { await Fichier(x, chemin == "/" ? "index.html" : chemin[1..]); return; }
        r.Headers.CacheControl = "no-store";
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(x.Request.Headers["X-Cle"].ToString()), _cle)) { r.StatusCode = 403; return; }

        string demande = chemin[5..];
        if (demande == "presence" && HttpMethods.IsGet(x.Request.Method)) { await Presence(x); return; }
        try
        {
            object? reponse;
            if (HttpMethods.IsGet(x.Request.Method)) reponse = await Lire(demande);
            else if (HttpMethods.IsPost(x.Request.Method))
            {
                using var corps = await JsonDocument.ParseAsync(x.Request.Body, cancellationToken: x.RequestAborted);
                if (corps.RootElement.ValueKind != JsonValueKind.Object) throw new Refus("Demande inconnue.");
                // Une écriture commencée va jusqu'au bout, même si la page se ferme.
                reponse = await Task.Run(() => Faire(demande, corps.RootElement));
            }
            else { r.StatusCode = 405; return; }
            if (reponse is Introuvable) { r.StatusCode = 404; reponse = new { erreur = "Demande inconnue." }; }
            if (reponse is Image i) { r.ContentType = "image/png"; await r.Body.WriteAsync(i.Octets); return; }
            r.ContentType = "application/json; charset=utf-8";
            await r.Body.WriteAsync(reponse as byte[] ?? JsonSerializer.SerializeToUtf8Bytes(reponse));
        }
        catch (Exception e) when (e is Refus or ErreurSauvegarde) { await Refuser(x, e.Message); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { await Refuser(x, "Demande inconnue."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException && !x.RequestAborted.IsCancellationRequested) { await Refuser(x, "Ce fichier n'a pas pu être lu : " + e.Message); }
        catch (Exception) when (x.RequestAborted.IsCancellationRequested) { }
    }

    static async Task Refuser(HttpContext x, string message)
    {
        if (x.Response.HasStarted) return;
        x.Response.StatusCode = 409; x.Response.ContentType = "application/json; charset=utf-8";
        await x.Response.Body.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(new { erreur = message }));
    }

    async Task Fichier(HttpContext x, string nom)
    {
        if (!HttpMethods.IsGet(x.Request.Method)) { x.Response.StatusCode = 405; return; }
        if (nom.StartsWith("moteur/") || !Types.TryGetValue(Path.GetExtension(nom), out var type) || archives.Lire(nom) is not { } f) { x.Response.StatusCode = 404; return; }
        x.Response.Headers.ETag = f.Marque; x.Response.Headers.CacheControl = "no-cache";
        if (x.Request.Headers.IfNoneMatch == f.Marque) { x.Response.StatusCode = 304; return; }
        x.Response.ContentType = type; x.Response.ContentLength = f.Octets.Length;
        try { await x.Response.Body.WriteAsync(f.Octets, x.RequestAborted); } catch (OperationCanceledException) { }
    }

    sealed record Introuvable;
    sealed record Image(byte[] Octets);

    async Task<object?> Lire(string demande)
    {
        switch (demande)
        {
            case "parties": return await Task.Run(partages.Lister);
            case "copies": return partages.ListerCopies();
            case "apercus": return reglages.Apercus();
            case "langue": return new { langue = reglages.Mot("langue") };
            case "theme": return new { theme = reglages.Mot("theme") };
            case "ici": return new { actuelle = MiseAJour.Version, depot = Identite.Depot };
            case "version": var v = await MiseAJour.Chercher(); return new { actuelle = MiseAJour.Version, derniere = v.Version, nouvelle = v.Nouvelle, taille = v.Taille, notes = v.Notes };
            case "suite": return Liaison.Suite();
            case "avatar": return Liaison.Avatar() is { } a ? new Image(a) : new Introuvable();
            case "repere-corvette": var (nombre, mod) = Jeu.Corvette(Array.IndexOf(args, "--jeu") is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null); return new { nombre, mod };
        }
        var (tete, reste) = Couper(demande);
        return tete switch
        {
            "partie" => await Task.Run(() => partages.Ouvrir(reste)),
            "copies" => await Task.Run(() => partages.OuvrirCopie(Uri.UnescapeDataString(reste))),
            "memoire" => new JsonObject { ["valeur"] = reglages.Memoire(reste) },
            _ => new Introuvable(),
        };
    }

    async Task<object?> Faire(string demande, JsonElement c)
    {
        string Texte(string n) => c.GetProperty(n).GetString() ?? throw new FormatException();
        string TexteOuRien(string n) => c.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        bool Oui(string n) => c.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.True;
        switch (demande)
        {
            case "copies": return partages.Restaurer(Texte("nom"), Oui("ecranTitre"));
            case "jeu-ouvert": reglages.EcranTitre = Oui("libre"); return new { libre = reglages.EcranTitre };
            case "apercus": return reglages.Apercu(Texte("graine"), JsonNode.Parse(c.GetProperty("pieces").GetRawText()) as JsonArray ?? throw new FormatException());
            case "langue" or "theme": reglages.Mot(demande, Texte(demande)); return new { };
            case "avatar": Liaison.Proposer(c.GetProperty("apparence").GetRawText()); return new { };
            case "outil": return new { etat = Liaison.Ouvrir(Texte("role")) };
            case "profil": return new { etat = Liaison.Ouvrir("launcher", "profil") };
            case "ouvrir": return new { adresse = Ouvrir.Lien(Texte("lien"), TexteOuRien("page")) };
            case "jouer": return new { adresse = Ouvrir.Partir() };
            case "version": await Installer(); return new { };
        }
        var (tete, reste) = Couper(demande);
        switch (tete)
        {
            case "partie": return partages.Enregistrer(reste, Texte("empreinte"), c.GetProperty("changements"), Oui("ecranTitre"));
            case "memoire": reglages.Memoire(reste, JsonNode.Parse(c.GetProperty("valeur").GetRawText())); return new { };
            default: return new Introuvable();
        }
    }

    static (string, string) Couper(string demande) => demande.IndexOf('/') is > 0 and var i ? (demande[..i], demande[(i + 1)..]) : ("", "");

    async Task Installer()
    {
        await MiseAJour.Installer();
#if FENETRE
        bool propre = Fenetre.Propre;
#else
        bool propre = false;
#endif
        try { MiseAJour.Relancer(_port, cle, args, propre); }
        catch (System.ComponentModel.Win32Exception) { throw new Refus("La nouvelle version est installée, mais ne répond pas. Ferme cette fenêtre, puis relance l'éditeur."); }
        _ = Task.Delay(300).ContinueWith(_ => Arreter()); // le temps que la page reçoive la réponse
    }

    /// <summary>Reste ouverte tant que la page l'est. Chaque ligne envoyée est une page demandée par un autre outil.</summary>
    async Task Presence(HttpContext x)
    {
        Interlocked.Increment(ref _presents); _vu = true;
        try
        {
            x.Response.ContentType = "text/plain; charset=utf-8"; await x.Response.StartAsync(x.RequestAborted); await x.Response.Body.FlushAsync(x.RequestAborted);
            while (!_fin.Task.IsCompleted)
            {
                await Task.Delay(300, x.RequestAborted);
                if (Liaison.Prendre() is not { Length: > 0 } page) continue;
#if FENETRE
                Fenetre.Devant();
#endif
                await x.Response.WriteAsync(page + "\n", x.RequestAborted); await x.Response.Body.FlushAsync(x.RequestAborted);
            }
        }
        catch (OperationCanceledException) { }
        finally { _parti = DateTime.UtcNow; Interlocked.Decrement(ref _presents); }
    }
}
