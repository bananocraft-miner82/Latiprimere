using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Models;

/// <summary>
/// Reading a model description (ADR 0081, D9 and D13): the model it names, with each property's kind, type and sort,
/// and a file that isn't one refused within limits, as a file from anywhere may be.
/// </summary>
public sealed class ModelDescriptionReaderTests
{
	[Fact]
	public void GivenADescriptionWhenReadThenItsFirstModelIsDesignedForWithItsPropertiesAndSorts()
	{
		// Act
		DesignModel model = ModelSamples.Read(ModelSamples.Order);

		// Assert
		Assert.Equal(ModelSource.Description, model.Source);
		Assert.Equal("shop.lpdm", model.SourceName);
		Assert.True(model.NamesModel);
		Assert.Equal("Order", model.Root.Name);
		Assert.Equal(["Order", "Invoice"], model.Models.Select(type => type.Name));
		Assert.Equal(["Number", "Name", "Date", "Logo", "Customer", "Lines"], model.Root.Properties.Select(property => property.Name));
		Assert.Equal(DocumentModelPropertyKind.Collection, model.Root.Find("Lines")!.Kind);
		Assert.Equal("Line", model.Root.Find("Lines")!.Type!.Name);
		Assert.Equal(ModelValueSort.Date, ModelValueSorts.Of(model.Root.Find("Date")!.ValueType));
		Assert.Equal(ModelValueSort.Number, ModelValueSorts.Of(model.Root.Find("Lines")!.Type!.Find("Quantity")!.ValueType));
		Assert.Equal(ModelValueSort.Text, ModelValueSorts.Of(model.Root.Find("Customer")!.Type!.Find("Name")!.ValueType));
	}

	[Fact]
	public void GivenAModelNamedWhenReadThenThatModelIsDesignedFor()
	{
		// Act
		DesignModel model = ModelSamples.Read(ModelSamples.Order, "Invoice");

		// Assert
		Assert.Equal("Invoice", model.Root.Name);
		Assert.Equal("Order", model.WithRoot("Order").Root.Name);
	}
}
