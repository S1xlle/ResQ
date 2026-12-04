using ResQ.Application.Interfaces;

namespace ResQ.Infrastructure.Services;

// Saves files in the API's wwwroot folder, with a random GUID name (never the user's name).
public class LocalFileStorage : IFileStorage
{
    private readonly string _webRoot;

    public LocalFileStorage(string webRoot) => _webRoot = webRoot;

    public async Task<string> SaveAsync(Stream content, string fileName, string folder)
    {
        var dir = Path.Combine(_webRoot, "uploads", folder);
        Directory.CreateDirectory(dir);

        await using var file = File.Create(Path.Combine(dir, fileName));
        await content.CopyToAsync(file);
        return $"/uploads/{folder}/{fileName}";
    }

    public void Delete(string publicPath)
    {
        var full = Path.Combine(_webRoot, publicPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(full)) File.Delete(full);
    }
}
