using System.Net;

namespace Viga.Logging.Serilog.Tests;

internal sealed record Request(string Url, string? Authorization, string? Tenant, string Body);

// Records the requests to Loki instead of sending them.
internal sealed class RecordingHandler : HttpMessageHandler
{
    private readonly List<Request> _requests = [];

    public IReadOnlyList<Request> Requests
    {
        get
        {
            lock (_requests)
            {
                return [.. _requests];
            }
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        var recorded = new Request(
            request.RequestUri!.ToString(),
            request.Headers.Authorization?.ToString(),
            request.Headers.TryGetValues("X-Scope-OrgID", out var tenant) ? tenant.Single() : null,
            body);
        lock (_requests)
        {
            _requests.Add(recorded);
        }

        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }
}
