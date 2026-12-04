using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;

namespace MDMS.Web.Services.Authentication;

public sealed class DistributedCacheTicketStore : ITicketStore
{
    private const string KeyPrefix = "mdms:auth-ticket:";
    private static readonly TicketSerializer Serializer = TicketSerializer.Default;
    private readonly IDistributedCache _cache;

    public DistributedCacheTicketStore(IDistributedCache cache)
    {
        _cache = cache;
    }

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = Guid.NewGuid().ToString("N");
        await SaveAsync(key, ticket);
        return key;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket) => SaveAsync(key, ticket);

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var data = await _cache.GetAsync(KeyPrefix + key);
        return data is null ? null : Serializer.Deserialize(data);
    }

    public Task RemoveAsync(string key) => _cache.RemoveAsync(KeyPrefix + key);

    private Task SaveAsync(string key, AuthenticationTicket ticket)
    {
        var expiresAt = ticket.Properties.ExpiresUtc ?? DateTimeOffset.UtcNow.AddHours(8);
        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpiration = expiresAt
        };

        return _cache.SetAsync(KeyPrefix + key, Serializer.Serialize(ticket), options);
    }
}
