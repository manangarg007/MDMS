namespace MDMS.Web.Services.ApiClient;

public sealed class ApiFileDownload(Stream content, string contentType, string fileName, IDisposable? owner = null) : IDisposable
{
    public Stream Content { get; } = content;
    public string ContentType { get; } = contentType;
    public string FileName { get; } = fileName;

    public void Dispose()
    {
        if (owner is null)
            Content.Dispose();
        else
            owner.Dispose();
    }
}
