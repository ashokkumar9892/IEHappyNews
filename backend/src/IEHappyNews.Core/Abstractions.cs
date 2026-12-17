namespace IEHappyNews.Core;

/// <summary>The website resolved for the current request from its approved hostname.</summary>
public interface ITenantContext
{
    int? SiteId { get; }
    string? Hostname { get; }
    bool IsResolved { get; }
    int RequireSiteId();
    void SetSite(int siteId, string hostname);
}

public sealed class TenantContext : ITenantContext
{
    public int? SiteId { get; private set; }
    public string? Hostname { get; private set; }
    public bool IsResolved => SiteId.HasValue;

    public int RequireSiteId() =>
        SiteId ?? throw new NotFoundException("This website is not configured.");

    public void SetSite(int siteId, string hostname)
    {
        SiteId = siteId;
        Hostname = hostname;
    }
}

public interface ICurrentUser
{
    string? UserId { get; }
    string? UserName { get; }
    bool IsAuthenticated { get; }
}

public interface IFileStorage
{
    Task SaveAsync(int siteId, string storedFileName, Stream content, CancellationToken ct);
    Stream? OpenRead(int siteId, string storedFileName);
    void Delete(int siteId, string storedFileName);
}
