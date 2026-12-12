using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// Reads a <c>DocumentModelContext</c> and the model types it names, and every type reachable from them, into what
/// the generated code describes (ADR 0079, T4).
/// </summary>
internal sealed class ModelReader
{
	/// <summary>The base class of contexts.</summary>
	private const string ContextBase = "Latiprimere.Documents.Templates.DocumentModelContext";

	/// <summary>The longest name a path may have, as <c>PlaceholderPath</c> allows.</summary>
	private const int MaxNameLength = 256;

	/// <summary>The context.</summary>
	private readonly INamedTypeSymbol context;

	/// <summary>The compilation.</summary>
	private readonly Compilation compilation;

	/// <summary>What to report.</summary>
	private readonly List<DiagnosticInfo> diagnostics = new List<DiagnosticInfo>();

	/// <summary>The types described, by key, in the order found.</summary>
	private readonly Dictionary<string, ModelTypeInfo?> types = new Dictionary<string, ModelTypeInfo?>();

	/// <summary>The keys of the models the context was given, in order.</summary>
	private readonly List<string> models = new List<string>();

	/// <summary>The types found and yet to be described, with their keys.</summary>
	private readonly Queue<(INamedTypeSymbol Type, string Key)> pending = new Queue<(INamedTypeSymbol Type, string Key)>();

	/// <summary>
	/// Initialises a new instance of the <see cref="ModelReader"/> class.
	/// </summary>
	/// <param name="context">The context.</param>
	/// <param name="compilation">The compilation.</param>
	private ModelReader(INamedTypeSymbol context, Compilation compilation)
	{
		this.context = context;
		this.compilation = compilation;
	}

	/// <summary>
	/// Reads a context.
	/// </summary>
	/// <param name="source">The context, with its attributes.</param>
	/// <param name="cancellationToken">Stops reading.</param>
	/// <returns>What to generate for it.</returns>
	public static ContextInfo Read(GeneratorAttributeSyntaxContext source, CancellationToken cancellationToken)
	{
		INamedTypeSymbol context = (INamedTypeSymbol)source.TargetSymbol;
		ModelReader reader = new ModelReader(context, source.SemanticModel.Compilation);
		LocationInfo? where = LocationInfo.From(((ClassDeclarationSyntax)source.TargetNode).Identifier.GetLocation());
		string? problem = reader.ContextProblem();

		if (problem is not null)
		{
			reader.diagnostics.Add(DiagnosticInfo.Create(GeneratorDiagnostics.ContextInvalid, where, context.Name, problem));

			return reader.Result(isValid: false);
		}

		foreach (AttributeData attribute in source.Attributes)
		{
			cancellationToken.ThrowIfCancellationRequested();

			LocationInfo? attributeWhere = LocationInfo.From(attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation()) ?? where;
			ITypeSymbol? model = attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as ITypeSymbol : null;

			if (model is null || model.TypeKind == TypeKind.Error)
			{
				continue;
			}

			if (!reader.compilation.IsSymbolAccessibleWithin(model, context))
			{
				reader.diagnostics.Add(DiagnosticInfo.Create(GeneratorDiagnostics.ModelInvalid, attributeWhere, model.ToDisplayString(), "the context can't reach it"));

				continue;
			}

			Classified classified = reader.Classify(model);

			if (classified.Kind != ModelKinds.Object || classified.Element is null)
			{
				reader.diagnostics.Add(DiagnosticInfo.Create(GeneratorDiagnostics.ModelInvalid, attributeWhere, model.ToDisplayString(), classified.Reason ?? "it is a value, a collection or an image, not an object with properties"));

				continue;
			}

			string modelKey = reader.Add(classified.Element);

			if (!reader.models.Contains(modelKey))
			{
				reader.models.Add(modelKey);
			}
		}

		while (reader.pending.Count > 0)
		{
			cancellationToken.ThrowIfCancellationRequested();

			(INamedTypeSymbol type, string key) = reader.pending.Dequeue();
			reader.types[key] = reader.Describe(type, key);
		}

		return reader.Result(reader.NamesAreUnique(where));
	}

	/// <summary>
	/// Gives a type's key: its fully qualified name.
	/// </summary>
	private static string KeyOf(ITypeSymbol type)
	{
		return type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
	}

	/// <summary>
	/// Gives a type's model name: its name, after its containing types' and with its type arguments'.
	/// </summary>
	private static string ModelName(INamedTypeSymbol type)
	{
		string name = type.Name;

		if (type.TypeArguments.Length > 0)
		{
			name += "<" + string.Join(",", type.TypeArguments.Select(argument => argument is INamedTypeSymbol named ? ModelReader.ModelName(named) : argument.Name)) + ">";
		}

		return type.ContainingType is null ? name : ModelReader.ModelName(type.ContainingType) + "." + name;
	}

	/// <summary>
	/// Gives a C# identifier made of a model name's letters and digits.
	/// </summary>
	private static string MemberName(string modelName)
	{
		StringBuilder name = new StringBuilder();

		foreach (char character in modelName)
		{
			if (char.IsLetterOrDigit(character) || character == '_')
			{
				name.Append(character);
			}
		}

		return name.ToString();
	}

	/// <summary>
	/// Gets whether a name can be a path's name: ASCII letters, digits and underscores, not starting with a digit.
	/// </summary>
	private static bool IsPathName(string name)
	{
		if (name.Length == 0 || name.Length > ModelReader.MaxNameLength || char.IsDigit(name[0]))
		{
			return false;
		}

		return name.All(character => character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_');
	}

	/// <summary>
	/// Gives a name as C# can write it, escaping a keyword.
	/// </summary>
	private static string Identifier(string name)
	{
		return SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;
	}

	/// <summary>
	/// Gives the declaration of a type the context is nested in.
	/// </summary>
	private static string Declaration(INamedTypeSymbol type)
	{
		string keyword = type.IsRecord
			? (type.TypeKind == TypeKind.Struct ? "record struct" : "record")
			: type.TypeKind switch
			{
				TypeKind.Struct    => "struct",
				TypeKind.Interface => "interface",
				_                  => "class",
			};

		return "partial " + keyword + " " + ModelReader.Identifier(type.Name);
	}

	/// <summary>
	/// Gets whether a type is declared partial.
	/// </summary>
	private static bool IsPartial(INamedTypeSymbol type)
	{
		return type.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
	}

	/// <summary>
	/// Gets whether a type is in a namespace of .NET's or of Microsoft's own, whose types are printed as text rather
	/// than read along paths, so a model doesn't reach into the framework.
	/// </summary>
	private static bool IsFrameworkType(ITypeSymbol type)
	{
		INamespaceSymbol? space = type.ContainingNamespace;

		while (space is not null && !space.IsGlobalNamespace && !space.ContainingNamespace.IsGlobalNamespace)
		{
			space = space.ContainingNamespace;
		}

		return space is { Name: "System" or "Microsoft" };
	}

	/// <summary>
	/// Says what is wrong with the context, if anything.
	/// </summary>
	private string? ContextProblem()
	{
		INamedTypeSymbol? contextBase = this.compilation.GetTypeByMetadataName(ModelReader.ContextBase);
		bool derives = false;

		for (INamedTypeSymbol? type = this.context.BaseType; type is not null; type = type.BaseType)
		{
			derives |= SymbolEqualityComparer.Default.Equals(type, contextBase);
		}

		if (!derives)
		{
			return "it must derive from DocumentModelContext";
		}

		for (INamedTypeSymbol? type = this.context; type is not null; type = type.ContainingType)
		{
			if (!ModelReader.IsPartial(type))
			{
				return type.Equals(this.context, SymbolEqualityComparer.Default) ? "it must be partial" : $"the type it is in, {type.Name}, must be partial";
			}

			if (type.IsGenericType)
			{
				return type.Equals(this.context, SymbolEqualityComparer.Default) ? "it can't be generic" : $"the type it is in, {type.Name}, can't be generic";
			}
		}

		if (this.context.IsAbstract || this.context.IsStatic)
		{
			return "it can't be abstract or static, as the generated Default property makes one";
		}

		if (!this.context.InstanceConstructors.Any(constructor => constructor.Parameters.Length == 0))
		{
			return "it needs a constructor without parameters, as the generated Default property makes one";
		}

		return null;
	}

	/// <summary>
	/// Adds a type to describe, if it isn't already, and gives its key.
	/// </summary>
	private string Add(INamedTypeSymbol type)
	{
		string key = ModelReader.KeyOf(type);

		if (!this.types.ContainsKey(key))
		{
			this.types.Add(key, null);
			this.pending.Enqueue((type, key));
		}

		return key;
	}

	/// <summary>
	/// Describes a type's properties.
	/// </summary>
	private ModelTypeInfo Describe(INamedTypeSymbol type, string key)
	{
		List<ModelProperty> properties = new List<ModelProperty>();
		HashSet<string> names = new HashSet<string>();
		IEnumerable<INamedTypeSymbol> declaring = type.TypeKind == TypeKind.Interface
			? new[] { type }.Concat(type.AllInterfaces)
			: ModelReader.SelfAndBases(type);

		foreach (INamedTypeSymbol declarer in declaring)
		{
			foreach (IPropertySymbol property in declarer.GetMembers().OfType<IPropertySymbol>())
			{
				if (property.IsStatic || property.IsIndexer || property.GetMethod is null || property.DeclaredAccessibility != Accessibility.Public
					|| property.ExplicitInterfaceImplementations.Length > 0 || !this.compilation.IsSymbolAccessibleWithin(property.GetMethod, this.context)
					|| !names.Add(property.Name))
				{
					continue;
				}

				ModelProperty? described = this.DescribeProperty(type, property);

				if (described is not null)
				{
					properties.Add(described);
				}
			}
		}

		string modelName = ModelReader.ModelName(type);

		return new ModelTypeInfo(key, modelName, ModelReader.MemberName(modelName), new EquatableArray<ModelProperty>(properties.ToArray()));
	}

	/// <summary>
	/// Describes a property, or says why templates can't use it.
	/// </summary>
	private ModelProperty? DescribeProperty(INamedTypeSymbol type, IPropertySymbol property)
	{
		if (!ModelReader.IsPathName(property.Name))
		{
			this.Skip(type, property, "its name isn't one a path can have: ASCII letters, digits and underscores");

			return null;
		}

		Classified classified = this.Classify(property.Type);

		if (classified.Reason is not null)
		{
			this.Skip(type, property, classified.Reason);

			return null;
		}

		if (classified.Element is not null && !this.compilation.IsSymbolAccessibleWithin(classified.Element, this.context))
		{
			this.Skip(type, property, $"the context can't reach {classified.Element.ToDisplayString()}");

			return null;
		}

		string? elementKey = classified.Element is null ? null : this.Add(classified.Element);
		string access = $"(({ModelReader.KeyOf(property.ContainingType)})value).{ModelReader.Identifier(property.Name)}";

		bool isValue = classified.Kind == ModelKinds.Value;

		return new ModelProperty(
			property.Name,
			classified.Kind,
			elementKey,
			access,
			isValue ? ModelReader.ValueSort(property.Type) : null,
			isValue ? this.TypeOfName(property.Type) : null,
			DocumentationText.Summary(property));
	}

	/// <summary>
	/// How a value's type is named for <c>typeof</c>: fully qualified, and without the nullable reference types'
	/// <c>?</c>, which <c>typeof</c> refuses anywhere in its type.
	/// </summary>
	private static readonly SymbolDisplayFormat TypeOfFormat = SymbolDisplayFormat.FullyQualifiedFormat
		.RemoveMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

	/// <summary>
	/// Names a value's type as <c>typeof</c> takes it, if the context can reach it (ADR 0081, D9).
	/// </summary>
	/// <param name="type">The property's type.</param>
	/// <returns>The name, or <see langword="null"/> if <c>typeof</c> can't take it here.</returns>
	private string? TypeOfName(ITypeSymbol type)
	{
		bool named = type.TypeKind is not (TypeKind.Dynamic or TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Error or TypeKind.TypeParameter);

		return named && this.compilation.IsSymbolAccessibleWithin(type, this.context)
			? type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(ModelReader.TypeOfFormat)
			: null;
	}

	/// <summary>
	/// Gets what sort of value a property holds, so a designer can make up a sample of it (ADR 0081, D10).
	/// </summary>
	/// <param name="type">The property's type.</param>
	/// <returns><c>number</c>, <c>date</c>, <c>time</c>, <c>boolean</c>, or <c>text</c> for anything else.</returns>
	private static string ValueSort(ITypeSymbol type)
	{
		if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
		{
			type = nullable.TypeArguments[0];
		}

		switch (type.SpecialType)
		{
			case SpecialType.System_SByte:
			case SpecialType.System_Byte:
			case SpecialType.System_Int16:
			case SpecialType.System_UInt16:
			case SpecialType.System_Int32:
			case SpecialType.System_UInt32:
			case SpecialType.System_Int64:
			case SpecialType.System_UInt64:
			case SpecialType.System_Decimal:
			case SpecialType.System_Single:
			case SpecialType.System_Double:
				return "number";

			case SpecialType.System_DateTime:
				return "date";

			case SpecialType.System_Boolean:
				return "boolean";
		}

		return type.ToDisplayString() switch
		{
			"System.DateTimeOffset" or "System.DateOnly"                                         => "date",
			"System.TimeOnly" or "System.TimeSpan"                                               => "time",
			"System.Int128" or "System.UInt128" or "System.Half" or "System.Numerics.BigInteger" => "number",
			_                                                                                    => "text",
		};
	}

	/// <summary>
	/// Reports a property templates can't use, if it is in this project's code.
	/// </summary>
	private void Skip(INamedTypeSymbol type, IPropertySymbol property, string reason)
	{
		Location? location = property.Locations.FirstOrDefault(candidate => candidate.IsInSource);

		if (location is not null && SymbolEqualityComparer.Default.Equals(property.ContainingAssembly, this.compilation.Assembly))
		{
			this.diagnostics.Add(DiagnosticInfo.Create(GeneratorDiagnostics.PropertySkipped, LocationInfo.From(location), type.Name, property.Name, reason));
		}
	}

	/// <summary>
	/// Gives a class and its base classes, below <see cref="object"/>.
	/// </summary>
	private static IEnumerable<INamedTypeSymbol> SelfAndBases(INamedTypeSymbol type)
	{
		for (INamedTypeSymbol? current = type; current is not null && current.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType); current = current.BaseType)
		{
			yield return current;
		}
	}

	/// <summary>
	/// Says what a type holds.
	/// </summary>
	private Classified Classify(ITypeSymbol type)
	{
		if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
		{
			type = nullable.TypeArguments[0];
		}

		switch (type.TypeKind)
		{
			case TypeKind.Error:
			case TypeKind.TypeParameter:
				return Classified.Skipped("its type isn't known when the context is compiled");

			case TypeKind.Pointer:
			case TypeKind.FunctionPointer:
			case TypeKind.Delegate:
				return Classified.Skipped("it is a pointer or a delegate");

			case TypeKind.Dynamic:
			case TypeKind.Enum:
				return Classified.Of(ModelKinds.Value);
		}

		if (type.IsRefLikeType)
		{
			return Classified.Skipped("it is a ref struct, which can't be read as an object");
		}

		if (type.SpecialType is SpecialType.System_Object or SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_SByte
			or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32
			or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Decimal or SpecialType.System_Single or SpecialType.System_Double
			or SpecialType.System_String or SpecialType.System_IntPtr or SpecialType.System_UIntPtr or SpecialType.System_DateTime)
		{
			return Classified.Of(ModelKinds.Value);
		}

		if (this.IsImage(type))
		{
			return Classified.Of(ModelKinds.Image);
		}

		ITypeSymbol? item = type is IArrayTypeSymbol array ? array.ElementType : ModelReader.ItemType(type);

		if (item is not null)
		{
			Classified items = this.Classify(item);

			return items.Kind == ModelKinds.Object && items.Element is not null
				? Classified.Collection(items.Element)
				: Classified.Skipped("its items are values, collections or images, and a template repeats only over objects");
		}

		if (ModelReader.IsFrameworkType(type) || type.AllInterfaces.Any(candidate => candidate.ToDisplayString() == "System.IFormattable"))
		{
			return Classified.Of(ModelKinds.Value);
		}

		if (type.AllInterfaces.Any(candidate => candidate.SpecialType == SpecialType.System_Collections_IEnumerable))
		{
			return Classified.Skipped("it is a collection whose items' type isn't known");
		}

		return type is INamedTypeSymbol named && type.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Interface
			? Classified.Object(named)
			: Classified.Skipped("it isn't a value, an object, a collection or an image");
	}

	/// <summary>
	/// Gets whether a type is an image's bytes: a byte array, a <c>ReadOnlyMemory&lt;byte&gt;</c> or
	/// <c>Memory&lt;byte&gt;</c>, or a <c>Stream</c>.
	/// </summary>
	private bool IsImage(ITypeSymbol type)
	{
		if (type is IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Byte })
		{
			return true;
		}

		if (type is INamedTypeSymbol { IsGenericType: true } generic
			&& generic.TypeArguments[0].SpecialType == SpecialType.System_Byte
			&& generic.OriginalDefinition.ToDisplayString() is "System.ReadOnlyMemory<T>" or "System.Memory<T>")
		{
			return true;
		}

		INamedTypeSymbol? stream = this.compilation.GetTypeByMetadataName("System.IO.Stream");

		for (ITypeSymbol? current = type; current is not null; current = current.BaseType)
		{
			if (SymbolEqualityComparer.Default.Equals(current, stream))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Gives a collection's items' type: the <c>T</c> of the <c>IEnumerable&lt;T&gt;</c> it is or implements, if just one.
	/// </summary>
	private static ITypeSymbol? ItemType(ITypeSymbol type)
	{
		IEnumerable<INamedTypeSymbol> candidates = type is INamedTypeSymbol named && type.TypeKind == TypeKind.Interface ? new[] { named }.Concat(type.AllInterfaces) : type.AllInterfaces;
		ITypeSymbol[] items = candidates
			.Where(candidate => candidate.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
			.Select(candidate => candidate.TypeArguments[0])
			.Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)
			.ToArray();

		return items.Length == 1 ? items[0] : null;
	}

	/// <summary>
	/// Checks no two types share a model name or a property name, renaming a property that would take the context's
	/// own name or <c>Default</c>.
	/// </summary>
	private bool NamesAreUnique(LocationInfo? where)
	{
		Dictionary<string, string> byName = new Dictionary<string, string>();
		Dictionary<string, string> byMember = new Dictionary<string, string>();
		bool unique = true;

		foreach (KeyValuePair<string, ModelTypeInfo?> entry in this.types.ToList())
		{
			ModelTypeInfo type = entry.Value!;

			if (type.MemberName == this.context.Name || type.MemberName == "Default")
			{
				type = type with { MemberName = type.MemberName + "Model" };
				this.types[entry.Key] = type;
			}

			foreach ((Dictionary<string, string> taken, string name) in new[] { (byName, type.Name), (byMember, type.MemberName) })
			{
				if (taken.TryGetValue(name, out string? other))
				{
					this.diagnostics.Add(DiagnosticInfo.Create(GeneratorDiagnostics.NameTaken, where, other, type.Key, name));
					unique = false;

					// One report for a pair, though both their names clash
					break;
				}
				else
				{
					taken.Add(name, type.Key);
				}
			}
		}

		return unique;
	}

	/// <summary>
	/// Gives what to generate.
	/// </summary>
	private ContextInfo Result(bool isValid)
	{
		List<string> containers = new List<string>();

		for (INamedTypeSymbol? type = this.context.ContainingType; type is not null; type = type.ContainingType)
		{
			containers.Insert(0, ModelReader.Declaration(type));
		}

		string? space = this.context.ContainingNamespace.IsGlobalNamespace ? null : this.context.ContainingNamespace.ToDisplayString();
		string hint = ModelReader.KeyOf(this.context).Replace("global::", string.Empty).Replace('<', '_').Replace('>', '_') + ".DocumentModels.g.cs";

		return new ContextInfo(
			hint,
			space,
			new EquatableArray<string>(containers.ToArray()),
			ModelReader.Identifier(this.context.Name),
			isValid,
			new EquatableArray<ModelTypeInfo>(isValid ? this.types.Values.Select(type => type!).ToArray() : System.Array.Empty<ModelTypeInfo>()),
			new EquatableArray<DiagnosticInfo>(this.diagnostics.ToArray()),
			ModelReader.KeyOf(this.context).Replace("global::", string.Empty),
			new EquatableArray<string>(isValid ? this.models.Select(key => this.types[key]!.Name).ToArray() : System.Array.Empty<string>()));
	}
}
