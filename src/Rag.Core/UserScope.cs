namespace Rag.Core;

/// <summary>
/// Who is asking. Built from the authenticated principal's claims by the API layer.
/// </summary>
public sealed record UserScope(string UserId, IReadOnlyCollection<string> GroupIds);
