using System.Net;
using System.Text;

namespace Rag.Api.Tests;

/// <summary>Answers HTTP calls from SDK clients with canned JSON and records what was sent.</summary>
internal sealed class StubHttpHandler(Func<HttpRequestMessage, string, string> respond) : HttpMessageHandler
{
    public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (Requests)
        {
            Requests.Add((request, body));
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(respond(request, body), Encoding.UTF8, "application/json"),
        };
    }
}
