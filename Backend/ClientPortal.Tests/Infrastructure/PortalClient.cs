using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ClientPortal.Tests.Infrastructure;

/// <summary>
/// Behaves like a browser running the Angular app: keeps cookies, fetches the XSRF token first, and
/// echoes it in the X-XSRF-TOKEN header on every request. Cookies are managed manually so tests can
/// inspect cookie attributes and replay old tokens.
/// </summary>
public sealed class PortalClient
{
    private readonly HttpClient _http;
    public Dictionary<string, string> Cookies { get; } = new();
    public List<string> LastSetCookieHeaders { get; private set; } = [];

    public PortalClient(ApiFactory app)
    {
        _http = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
    }

    public async Task InitAsync() => await GetAsync("/api/auth/csrf");

    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(new HttpRequestMessage(HttpMethod.Get, path));

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null, bool withXsrf = true) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body ?? new { }) }, withXsrf);

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, bool withXsrf = true)
    {
        if (Cookies.Count > 0)
            req.Headers.Add("Cookie", string.Join("; ", Cookies.Select(c => $"{c.Key}={c.Value}")));
        if (withXsrf && Cookies.TryGetValue("XSRF-TOKEN", out var xsrf))
            req.Headers.Add("X-XSRF-TOKEN", xsrf);

        var res = await _http.SendAsync(req);
        LastSetCookieHeaders = res.Headers.TryGetValues("Set-Cookie", out var sc) ? sc.ToList() : [];
        foreach (var header in LastSetCookieHeaders)
        {
            var first = header.Split(';')[0];
            var eq = first.IndexOf('=');
            var name = first[..eq];
            var value = first[(eq + 1)..];
            var deleted = value.Length == 0 || header.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase);
            if (deleted) Cookies.Remove(name); else Cookies[name] = value;
        }
        return res;
    }

    public string? SetCookieFor(string name) =>
        LastSetCookieHeaders.FirstOrDefault(h => h.StartsWith(name + "=", StringComparison.Ordinal));
}
