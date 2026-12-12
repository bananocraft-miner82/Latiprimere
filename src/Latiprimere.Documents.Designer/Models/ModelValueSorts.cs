using System.Numerics;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// The sort of a value from its type, as <see cref="DocumentModelProperty.ValueType"/> gives it, and the type
/// standing for a sort, as a model description's reader gives it (ADR 0081, D9).
/// </summary>
internal static class ModelValueSorts
{
	/// <summary>
	/// Gets the sort of a value of a type.
	/// </summary>
	/// <param name="type">The type, or <see langword="null"/> if it isn't known.</param>
	/// <returns>Its sort: <see cref="ModelValueSort.Text"/> for anything not a number, a date, a time or a
	/// truth.</returns>
	public static ModelValueSort Of(Type? type)
	{
		type = type is null ? null : Nullable.GetUnderlyingType(type) ?? type;

		if (type is null)
		{
			return ModelValueSort.Text;
		}

		if (type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly))
		{
			return ModelValueSort.Date;
		}

		if (type == typeof(TimeSpan) || type == typeof(TimeOnly))
		{
			return ModelValueSort.Time;
		}

		if (type == typeof(bool))
		{
			return ModelValueSort.Boolean;
		}

		bool isNumber = (type.IsPrimitive
			              && type != typeof(char)
						  && type != typeof(nint)
						  && type != typeof(nuint))
			            || type == typeof(decimal)
						|| type == typeof(Half)
						|| type == typeof(Int128)
						|| type == typeof(UInt128)
						|| type == typeof(BigInteger);

		return isNumber ? ModelValueSort.Number : ModelValueSort.Text;
	}

	/// <summary>
	/// Gets the type standing for a sort, as a model description's reader gives it.
	/// </summary>
	/// <param name="sort">The sort.</param>
	/// <returns>The type.</returns>
	public static Type TypeOf(ModelValueSort sort)
	{
		return sort switch
		{
			ModelValueSort.Number  => typeof(decimal),
			ModelValueSort.Date    => typeof(DateTime),
			ModelValueSort.Time    => typeof(TimeSpan),
			ModelValueSort.Boolean => typeof(bool),
			_                      => typeof(string),
		};
	}
}
