using AbobaRadio.Core.Configuration;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Station.Media;

/// <summary>
/// Files under the media root. The database keeps paths relative to the root (D-025),
/// so the same rows work for the bot and for Liquidsoap, which mounts the root elsewhere.
/// </summary>
public sealed class MediaStorage(IOptions<StorageOptions> options)
{
    private string Root => Path.GetFullPath(options.Value.MediaPath);

    /// <summary>Relative path in <paramref name="folder"/> for a file named <paramref name="name"/>.</summary>
    public static string RelativePath(string folder, string name) => $"{folder}/{name}";

    public string FullPath(string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(Root, relativePath));
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("Path escapes the media root.", nameof(relativePath));
        }

        return full;
    }

    /// <summary>Full path of <paramref name="folder"/>, created if missing.</summary>
    public string EnsureFolder(string folder)
    {
        var full = FullPath(folder);
        Directory.CreateDirectory(full);
        return full;
    }

    /// <summary>Moves a finished file into the media root, replacing an older one with the same name.</summary>
    public string Import(string sourcePath, string folder, string name)
    {
        EnsureFolder(folder);
        var relative = RelativePath(folder, name);
        File.Move(sourcePath, FullPath(relative), overwrite: true);
        return relative;
    }

    public async Task<string> WriteAsync(string folder, string name, Stream content, CancellationToken cancellationToken)
    {
        EnsureFolder(folder);
        var relative = RelativePath(folder, name);
        await using var file = File.Create(FullPath(relative));
        await content.CopyToAsync(file, cancellationToken);
        return relative;
    }

    public void Delete(string? relativePath)
    {
        if (relativePath is not null)
        {
            File.Delete(FullPath(relativePath));
        }
    }
}
