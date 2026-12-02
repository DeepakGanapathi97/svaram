namespace Svaram.AI;

/// <summary>Provides the optional Svaram Cloud client key sent in the <c>X-Svaram-Client-Key</c> header.</summary>
public interface IClientKeyProvider
{
    /// <summary>Returns the trimmed client key when configured, or null if absent.</summary>
    string? GetClientKey();
}
