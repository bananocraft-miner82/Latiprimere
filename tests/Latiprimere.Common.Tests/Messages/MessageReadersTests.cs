using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using Xunit;

namespace Latiprimere.Common.Tests.Messages;

/// <summary>
/// Each area's messages are read by a class written by hand, as the source generator can't name one for a file outside
/// the project: every message in its resource file has a member, and every member finds its message, under the name
/// each library that links the area embeds the file with (ADR 0085, D5).
/// </summary>
public sealed class MessageReadersTests
{
	public static TheoryData<Type, string> Readers { get; } = new TheoryData<Type, string>
	{
		{ typeof(ImageMessages), "Latiprimere.Common.Images.ImageMessages" },
		{ typeof(PdfMessages), "Latiprimere.Common.Pdf.PdfMessages" },
		{ typeof(BarcodeMessages), "Latiprimere.Common.Barcodes.BarcodeMessages" },
		{ typeof(HttpMessages), "Latiprimere.Common.Http.HttpMessages" }
	};

	[Theory]
	[MemberData(nameof(MessageReadersTests.Readers))]
	public void GivenAnAreasMessagesWhenListedThenTheReaderHasAMemberForEach(Type reader, string resourceName)
	{
		// Arrange
		ResourceSet messages = new ResourceManager(resourceName, reader.Assembly).GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true)!;

		// Act
		string[] missing = messages.Cast<DictionaryEntry>()
			.Select(entry => (string)entry.Key)
			.Where(name => reader.GetProperty(name, BindingFlags.Static | BindingFlags.NonPublic) is null
						   && reader.GetMethod("Format" + name, BindingFlags.Static | BindingFlags.NonPublic) is null)
			.ToArray();

		// Assert
		Assert.Empty(missing);
	}

	[Theory]
	[MemberData(nameof(MessageReadersTests.Readers))]
	public void GivenAReadersMembersWhenReadThenEachFindsItsMessage(Type reader, string resourceName)
	{
		// Arrange — a member that didn't find its message would give the message's name
		ResourceManager messages = new ResourceManager(resourceName, reader.Assembly);
		IEnumerable<(string Name, string Text)> read = reader.GetProperties(BindingFlags.Static | BindingFlags.NonPublic)
			.Where(property => property.PropertyType == typeof(string))
			.Select(property => (property.Name, (string)property.GetValue(null)!))
			.Concat(reader.GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
				.Where(method => method.Name.StartsWith("Format", StringComparison.Ordinal) && method.ReturnType == typeof(string))
				.Select(method => (method.Name["Format".Length..], (string)method.Invoke(null, method.GetParameters().Select(_ => (object?)"x").ToArray())!)));

		// Act
		string[] unfound = read
			.Where(message => message.Text == message.Name || messages.GetString(message.Name, CultureInfo.InvariantCulture) is null)
			.Select(message => message.Name)
			.ToArray();

		// Assert
		Assert.NotEmpty(read);
		Assert.Empty(unfound);
	}
}
