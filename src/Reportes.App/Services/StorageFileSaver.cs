using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Reportes.App.ViewModels;

namespace Reportes.App.Services;

/// <summary>Saves through the OS "Guardar como" dialog of the given window.</summary>
public sealed class StorageFileSaver(TopLevel owner) : IFileSaver
{
    public async Task<string?> SaveAsync(string suggestedName, byte[] content, CancellationToken ct)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar reporte",
            SuggestedFileName = suggestedName,
            DefaultExtension = Path.GetExtension(suggestedName).TrimStart('.'),
            ShowOverwritePrompt = true,
        });
        if (file is null) return null;

        await using (var stream = await file.OpenWriteAsync())
            await stream.WriteAsync(content, ct);
        return file.TryGetLocalPath() ?? file.Name;
    }
}
