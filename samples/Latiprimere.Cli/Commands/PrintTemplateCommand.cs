using System.Text.Json;
using Latiprimere.Cli.Resources;
using Latiprimere.Documents;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>print-template</c> command: fills an <c>.lpdt</c> template from a JSON file and prints it, with
/// <c>print</c>'s options (ADR 0079, T10).
/// </summary>
internal static class PrintTemplateCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "print-template";

	/// <summary>
	/// Fills the template, prints the document, and reports each status change until the job finishes.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="arguments">The printer ID, the template, the JSON file and any of print's options.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IPrinterCatalog catalog, string[] arguments)
	{
		// The template and the printer's arguments are read as print reads its file and options; the data comes third
		PrintArguments? printArguments = arguments.Length < 3 ? null : PrintArguments.Parse([arguments[0], arguments[1], .. arguments[3..]], out string? error);

		if (printArguments is null || printArguments.IsRaw)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, arguments.Length < 3 ? CliMessages.MissingTemplateArguments : CliMessages.TemplateNotRaw);

			return ConsoleOutput.WriteUsage();
		}

		Document? document = PrintTemplateCommand.Fill(printArguments.FilePath, arguments[2]);

		if (document is null)
		{
			return ExitCodes.InvalidArguments;
		}

		IPrinter printer = await catalog.GetPrinterAsync(printArguments.PrinterId, CancellationToken.None);
		PrintArguments? resolved = await PrintCommand.ResolvePaperAndTrayAsync(printer, printArguments);

		if (resolved is null)
		{
			return ExitCodes.InvalidArguments;
		}

		// The template's paper, as long as what is on it for a roll, unless --paper chose another
		if (resolved.PaperName is null)
		{
			resolved = resolved with { Options = resolved.Options with { MediaSize = document.GetPaper() } };
		}

		ConsoleOutput.Write(CliMessages.TemplateFilled, Path.GetFileName(printArguments.FilePath), document.CountPages());

		return await PrintCommand.SubmitAndFollowAsync(printer, resolved, () => printer.SubmitAsync(document.ToPrintContent(), resolved.Options, CancellationToken.None));
	}

	/// <summary>
	/// Loads the template and fills it from the JSON file, reporting what is wrong with either.
	/// </summary>
	/// <param name="templatePath">The <c>.lpdt</c> file.</param>
	/// <param name="dataPath">The JSON file.</param>
	/// <returns>The document, or <see langword="null"/> if it can't be made, which has been reported.</returns>
	private static Document? Fill(string templatePath, string dataPath)
	{
		try
		{
			DocumentTemplate template;

			using (FileStream file = File.OpenRead(templatePath))
			{
				template = DocumentTemplate.Load(file);
			}

			using JsonDocument data = JsonDocument.Parse(File.ReadAllText(dataPath));

			Document document = template.Build(DocumentModel.FromJson(data.RootElement));

			// Laid out here, so what fits on no page is reported before anything is asked of the printer
			document.CountPages();

			return document;
		}
		catch (DocumentTemplateException exception)
		{
			ConsoleOutput.WriteError(CliMessages.TemplateProblems, Path.GetFileName(templatePath));

			foreach (DocumentTemplateProblem problem in exception.Problems)
			{
				ConsoleOutput.WriteError(CliMessages.TemplateProblem, problem.Location, problem.Message);
			}
		}
		catch (DocumentLayoutException exception)
		{
			ConsoleOutput.WriteError(CliMessages.TemplateNotLaidOut, Path.GetFileName(templatePath), exception.Message);
		}
		catch (JsonException exception)
		{
			ConsoleOutput.WriteError(CliMessages.TemplateDataInvalid, Path.GetFileName(dataPath), exception.Message);
		}

		return null;
	}
}
