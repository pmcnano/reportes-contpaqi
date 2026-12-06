namespace Reportes.App.ViewModels;

/// <summary>Asks where to save a file and writes it: the path, or null if cancelled.</summary>
public interface IFileSaver
{
    Task<string?> SaveAsync(string suggestedName, byte[] content, CancellationToken ct);
}
