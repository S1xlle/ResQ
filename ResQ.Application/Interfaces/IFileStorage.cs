namespace ResQ.Application.Interfaces;

// Where uploaded files are kept (today: a folder on the server).
public interface IFileStorage
{
    // Saves the file and returns its public path, e.g. /uploads/incidents/3f2a....jpg
    Task<string> SaveAsync(Stream content, string fileName, string folder);
    void Delete(string publicPath);
}
