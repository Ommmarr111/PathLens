using System.Net;

namespace PathLens.UnitTests.Infrastructure.Tempo;

/// <summary>A hand-written fake (Guidelines §5: no mocking library) that answers from a queue.</summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _answers = new();

    public List<Uri> Requests { get; } = [];

    public FakeHttpHandler Reply(HttpStatusCode status, string body = "")
    {
        _answers.Enqueue(_ => new HttpResponseMessage(status) { Content = new StringContent(body) });
        return this;
    }

    public FakeHttpHandler Throw(Exception exception)
    {
        _answers.Enqueue(_ => throw exception);
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request.RequestUri!);
        return Task.FromResult(_answers.Dequeue()(request));
    }
}
