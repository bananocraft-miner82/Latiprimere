using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.CloudPrinting.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LatiprimereCloudPrintingWeb;

/// <summary>
/// A web app that prints to printers in offices it can't reach: it holds each job until the office collects it.
/// <c>dotnet run -- new-secret</c> makes a secret for an office or a client; without arguments it runs the app.
/// </summary>
internal static class Program
{
	/// <summary>
	/// Makes a secret, or runs the web app until it is stopped.
	/// </summary>
	/// <param name="args"><c>new-secret</c>, or the web app's own settings.</param>
	/// <returns>A task that completes when it is done.</returns>
	private static async Task Main(string[] args)
	{
		if (args is ["new-secret"])
		{
			CloudPrintSecret secret = CloudPrintSecret.Create();
			Console.WriteLine($"Secret, for the office or client: {secret.Secret}");
			Console.WriteLine($"Hash, for this app's settings:    {secret.Hash}");

			return;
		}

		WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

		builder.Services.AddLatiprimere();
		builder.Services.AddLatiprimereCloudPrintServer(options =>
		{
			builder.Configuration.GetSection("CloudPrinting").Bind(options);
			options.Directory = Path.Combine(builder.Environment.ContentRootPath, options.Directory);
		});

		// Waiting jobs are encrypted with these keys and can't be read without them, so a container has to keep them too
		if (builder.Configuration["DataProtectionKeys"] is { Length: > 0 } keys)
		{
			builder.Services.AddDataProtection().SetApplicationName("latiprimere-cloudprinting-web").PersistKeysToFileSystem(new DirectoryInfo(keys));
		}

		// Offices, which collect jobs, and other software that prints here. Leave the second out if there is none.
		builder.Services.AddLatiprimereCloudPrintOfficeSignIn<OfficeDirectory>();
		builder.Services.AddLatiprimereCloudPrintClientSignIn<ClientDirectory>();

		await using WebApplication app = builder.Build();

		app.UseAuthentication();
		app.UseAuthorization();

		app.MapLatiprimereCloudPrintOffices();
		app.MapLatiprimereCloudPrintClients();

		// The app's own way to print, for a client to try. Yours would check its own users, and make the document itself.
		app.MapPost("/print/{office}/{printer}", Program.PrintAsync)
			.RequireAuthorization(CloudPrintClientSignInDefaults.PolicyName);

		await app.RunAsync();
	}

	/// <summary>
	/// Prints the PDF in the request's body: <c>POST /print/amsterdam/labels</c>.
	/// </summary>
	/// <param name="office">The office.</param>
	/// <param name="printer">The name the office shares its printer under.</param>
	/// <param name="request">The request.</param>
	/// <param name="catalog">The printers.</param>
	/// <param name="cancellationToken">Cancelled if the client goes away.</param>
	/// <returns>202 Accepted with the job's ID, or why it wasn't taken.</returns>
	private static async Task<IResult> PrintAsync(string office, string printer, HttpRequest request, IPrinterCatalog catalog, CancellationToken cancellationToken)
	{
		// The catalog has every office's printers, so the app decides who may use which: a whole office, or one printer
		string[] names = [office, $"cloud:{office}", $"{office}/{printer}", $"cloud:{office}/{printer}"];

		if (!request.HttpContext.User.FindAll(CloudPrintClientSignInDefaults.PrinterClaimType).Any(claim => names.Contains(claim.Value, StringComparer.OrdinalIgnoreCase)))
		{
			return Results.NotFound();
		}

		try
		{
			IPrinter found = await catalog.GetPrinterAsync(CloudPrintServer.GetPrinterId(office, printer), cancellationToken);
			IPrintJob job = await found.SubmitAsync(PrintContent.FromPdf(request.Body), new PrintOptions { JobName = "From the web app" }, cancellationToken);

			// It is on disk now, and prints once the office collects it: at once, if it is connected
			return Results.Accepted(value: new { job.PrinterId, JobId = job.Id });
		}
		catch (PrinterNotFoundException)
		{
			return Results.NotFound();
		}
		catch (Exception exception) when (exception is PrintException or ArgumentException)
		{
			return Results.Problem(exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
		}
	}
}
