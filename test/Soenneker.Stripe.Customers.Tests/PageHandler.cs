using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Stripe.Customers.Tests;

internal sealed class PageHandler : HttpMessageHandler
{
    internal int Requests { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        bool next = request.RequestUri!.Query.Contains("starting_after=cursor", StringComparison.Ordinal);
        if (++Requests > 2 || request.Method != HttpMethod.Get || next != (Requests == 2))
            throw new InvalidOperationException("Unexpected request or cursor.");

        string json = next
            ? """{"data":[{"id":"last"}],"has_more":false}"""
            : """{"data":[{"id":"first"},{"id":"cursor"}],"has_more":true}""";
        return Task.FromResult(new HttpResponseMessage { Content = new StringContent(json, Encoding.UTF8, "application/json") });
    }
}
