using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Essais;
using Moteur;

// fabriquer <partie.json> <dossier> [save5.hg]
var fichier = args.Length > 2 ? args[2] : "save5.hg";
var numero = fichier == "save.hg" ? 1u : uint.Parse(fichier.AsSpan(4, fichier.Length - 7));
var contenu = Encoding.UTF8.GetBytes(Coder(JsonNode.Parse(File.ReadAllBytes(args[0])))!.ToJsonString(
    new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\0");
var principal = Conteneur.Compresser(contenu);
Directory.CreateDirectory(args[1]);
File.WriteAllBytes(Path.Combine(args[1], fichier), principal);
File.WriteAllBytes(Path.Combine(args[1], "mf_" + fichier), Fabrique.CompagnonNeuf(contenu.Length, principal.Length, numero + 1));

// Les vrais fichiers portent les codes courts à la place des noms.
static JsonNode? Coder(JsonNode? n) => n switch
{
    JsonObject o => new JsonObject(o.Select(x => KeyValuePair.Create(Fabrique.Noms.Code(x.Key) ?? x.Key, Coder(x.Value)))),
    JsonArray a => new JsonArray([.. a.Select(Coder)]),
    _ => n?.DeepClone(),
};
