namespace Moteur;

/// <summary>Refus de lire ou d'écrire. Le message est destiné à l'utilisateur.</summary>
public sealed class ErreurSauvegarde(string message) : Exception(message);
