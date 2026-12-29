namespace Editeur;

/// <summary>Une demande refusée. Le message est montré au joueur, et sert de clé de traduction dans la page.</summary>
sealed class Refus(string message) : Exception(message);
