namespace NetEvolve.Schemas.Tests.Unit.Resources.Http;

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

/// <summary>A scripted message handler that records every request it sees.</summary>
internal sealed class FakeHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    : HttpMessageHandler
{
    public List<Uri> Requests { get; } = [];

    public List<string> Accepts { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request.RequestUri!);
        Accepts.Add(request.Headers.Accept.ToString());
        return await respond(request, cancellationToken);
    }
}
