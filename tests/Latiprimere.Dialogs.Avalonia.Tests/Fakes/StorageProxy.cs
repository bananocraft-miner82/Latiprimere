using System.Reflection;

namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// Stands in for one of Avalonia's storage interfaces, which it lets no other code implement.
/// </summary>
public class StorageProxy : DispatchProxy
{
	private Func<string, object?[], object?> answer = (_, _) => null;

	/// <summary>
	/// Makes one.
	/// </summary>
	/// <typeparam name="T">The interface.</typeparam>
	/// <param name="answer">Gives what a member answers, from its name and arguments.</param>
	/// <returns>The stand-in.</returns>
	public static T Create<T>(Func<string, object?[], object?> answer)
		where T : class
	{
		T made = DispatchProxy.Create<T, StorageProxy>();
		((StorageProxy)(object)made).answer = answer;

		return made;
	}

	/// <inheritdoc/>
	protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
	{
		ArgumentNullException.ThrowIfNull(targetMethod);

		return this.answer(targetMethod.Name, args ?? []);
	}
}
