using System.Net;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Tests.Fakes;

/// <summary>
/// What an office was answered.
/// </summary>
/// <param name="HttpStatus">The HTTP status.</param>
/// <param name="Status">The IPP status, or <see langword="null"/> if the answer isn't IPP.</param>
/// <param name="Operation">The operation attributes.</param>
/// <param name="Printer">The printer's attributes.</param>
/// <param name="Jobs">Each job's attributes.</param>
/// <param name="Events">Each event's attributes.</param>
/// <param name="Unsupported">The attributes that weren't taken.</param>
/// <param name="Document">The document that came with it.</param>
internal sealed record OfficeAnswer
(
	HttpStatusCode                 HttpStatus,
	IppStatusCode?                 Status,
	IppAttributeSet                Operation,
	IppAttributeSet                Printer,
	IReadOnlyList<IppAttributeSet> Jobs,
	IReadOnlyList<IppAttributeSet> Events,
	IppAttributeSet                Unsupported,
	byte[]                         Document
);
