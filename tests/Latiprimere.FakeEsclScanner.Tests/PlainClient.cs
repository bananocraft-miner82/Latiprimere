using System.Net;
using System.Text;
using System.Xml.Linq;
using Xunit;

namespace Latiprimere.FakeEsclScanner.Tests;

/// <summary>
/// Asks a fake scanner for things as simply as can be, so its tests rely on nothing of Latiprimere's.
/// </summary>
internal sealed class PlainClient : IDisposable
{
	private readonly HttpClient http; // Sends the requests
	private readonly Uri scanner;     // The scanner's address

	/// <summary>
	/// Initialises a new instance of the <see cref="PlainClient"/> class.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="handler">The connection, or <see langword="null"/> for an ordinary one.</param>
	public PlainClient(FakeScanner scanner, HttpMessageHandler? handler = null)
	{
		this.http = new HttpClient(handler ?? new SocketsHttpHandler { UseProxy = false });
		this.scanner = scanner.ScannerUri;
	}

	/// <summary>
	/// Writes a request for a scan.
	/// </summary>
	/// <param name="source"><c>Platen</c> or <c>Feeder</c>.</param>
	/// <param name="duplex">Whether both sides are asked for.</param>
	/// <param name="format">The format.</param>
	/// <param name="color">The colour mode.</param>
	/// <param name="resolution">The dots per inch.</param>
	/// <param name="width">The width, in 300ths of an inch.</param>
	/// <param name="height">The height, in 300ths of an inch.</param>
	/// <returns>The XML.</returns>
	public static string WriteSettings
	(
		string source = "Platen",
		bool duplex = false,
		string format = "image/jpeg",
		string color = "Grayscale8",
		int resolution = 75,
		int width = 1200,
		int height = 600
	)
	{
		return $"""
			<scan:ScanSettings xmlns:scan="http://schemas.hp.com/imaging/escl/2011/05/03" xmlns:pwg="http://www.pwg.org/schemas/2010/12/sm">
				<pwg:Version>2.0</pwg:Version>
				<pwg:ScanRegions><pwg:ScanRegion>
					<pwg:Width>{width}</pwg:Width><pwg:Height>{height}</pwg:Height><pwg:XOffset>0</pwg:XOffset><pwg:YOffset>0</pwg:YOffset>
				</pwg:ScanRegion></pwg:ScanRegions>
				<pwg:DocumentFormat>{format}</pwg:DocumentFormat>
				<pwg:InputSource>{source}</pwg:InputSource>
				<scan:ColorMode>{color}</scan:ColorMode>
				<scan:XResolution>{resolution}</scan:XResolution><scan:YResolution>{resolution}</scan:YResolution>
				<scan:Duplex>{(duplex ? "true" : "false")}</scan:Duplex>
			</scan:ScanSettings>
			""";
	}

	/// <summary>
	/// Reads the capabilities or the status.
	/// </summary>
	/// <param name="name">Which.</param>
	/// <returns>The XML.</returns>
	public async Task<XDocument> ReadAsync(string name)
	{
		return XDocument.Parse(await this.http.GetStringAsync(new Uri($"{this.scanner}/{name}")));
	}

	/// <summary>
	/// Reads the text of the first element with a name in the scanner's status.
	/// </summary>
	/// <param name="name">The element's name.</param>
	/// <returns>Its text.</returns>
	public async Task<string> ReadStatusAsync(string name)
	{
		return (await this.ReadAsync("ScannerStatus")).Descendants().First(element => element.Name.LocalName == name).Value;
	}

	/// <summary>
	/// Asks for a scan.
	/// </summary>
	/// <param name="settings">The request.</param>
	/// <returns>The answer.</returns>
	public async Task<HttpResponseMessage> StartAsync(string settings)
	{
		using StringContent content = new StringContent(settings, Encoding.UTF8, "text/xml");

		return await this.http.PostAsync(new Uri(this.scanner + "/ScanJobs"), content);
	}

	/// <summary>
	/// Asks for a scan, which must start.
	/// </summary>
	/// <param name="settings">The request.</param>
	/// <returns>The scan's address.</returns>
	public async Task<Uri> StartScanAsync(string settings)
	{
		using HttpResponseMessage response = await this.StartAsync(settings);
		Assert.Equal(HttpStatusCode.Created, response.StatusCode);

		return new Uri(this.scanner, response.Headers.Location!);
	}

	/// <summary>
	/// Asks for the next document.
	/// </summary>
	/// <param name="scan">The scan's address.</param>
	/// <param name="cancellationToken">Cancels waiting.</param>
	/// <returns>The answer's status, and the document if there is one.</returns>
	public async Task<(int Status, byte[] Document)> GetNextAsync(Uri scan, CancellationToken cancellationToken = default)
	{
		using HttpResponseMessage response = await this.http.GetAsync(new Uri(scan + "/NextDocument"), cancellationToken);

		return ((int)response.StatusCode, await response.Content.ReadAsByteArrayAsync(cancellationToken));
	}

	/// <summary>
	/// Reads documents until the scanner answers anything but 200.
	/// </summary>
	/// <param name="scan">The scan's address.</param>
	/// <returns>The documents, and the last status.</returns>
	public async Task<(List<byte[]> Documents, int LastStatus)> GetAllAsync(Uri scan)
	{
		List<byte[]> documents = new List<byte[]>();
		(int status, byte[] document) = await this.GetNextAsync(scan);

		while (status == 200)
		{
			documents.Add(document);
			(status, document) = await this.GetNextAsync(scan);
		}

		return (documents, status);
	}

	/// <summary>
	/// Asks for a scan to be ended.
	/// </summary>
	/// <param name="scan">The scan's address.</param>
	/// <returns>The answer's status.</returns>
	public async Task<int> EndAsync(Uri scan)
	{
		using HttpResponseMessage response = await this.http.DeleteAsync(scan);

		return (int)response.StatusCode;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.http.Dispose();
	}
}
