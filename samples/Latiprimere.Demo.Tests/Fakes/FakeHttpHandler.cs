using System.Net;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// Answers every HTTP request with the status and body the test sets, without a network.
/// </summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
	private readonly HttpStatusCode status; // The answer's status
	private readonly byte[] body;           // The answer's body

	/// <summary>
	/// Initialises a new instance of the <see cref="FakeHttpHandler"/> class.
	/// </summary>
	/// <param name="status">The answer's status.</param>
	/// <param name="body">The answer's body.</param>
	public FakeHttpHandler(HttpStatusCode status, byte[] body)
	{
		this.status = status;
		this.body = body;
	}

	/// <summary>Gets how many requests were made.</summary>
	public int RequestCount { get; private set; }

	/// <inheritdoc/>
	protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		this.RequestCount++;

		return Task.FromResult(new HttpResponseMessage(this.status) { Content = new ByteArrayContent(this.body) });
	}
}
