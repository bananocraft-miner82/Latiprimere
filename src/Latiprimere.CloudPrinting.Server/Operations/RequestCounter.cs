using System.Collections.Concurrent;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// Counts how many requests of a kind each office or client has open, so one can't take all there is.
/// </summary>
internal sealed class RequestCounter
{
	private readonly ConcurrentDictionary<string, int> open = new ConcurrentDictionary<string, int>(StringComparer.Ordinal); // How many each has
	private readonly int most;  // The most one can have

	/// <summary>
	/// Initialises a new instance of the <see cref="RequestCounter"/> class.
	/// </summary>
	/// <param name="most">The most one can have open.</param>
	internal RequestCounter(int most)
	{
		this.most = most;
	}

	/// <summary>
	/// Counts a request, if whoever sent it can have another.
	/// </summary>
	/// <param name="caller">The office or client.</param>
	/// <returns>Whether it can. If so, <see cref="Leave"/> has to be called when the request ends.</returns>
	internal bool TryEnter(string caller)
	{
		if (this.open.AddOrUpdate(caller, 1, (_, count) => count + 1) <= this.most)
		{
			return true;
		}

		this.Leave(caller);

		return false;
	}

	/// <summary>
	/// Says that a request has ended.
	/// </summary>
	/// <param name="caller">The office or client.</param>
	internal void Leave(string caller)
	{
		this.open.AddOrUpdate(caller, 0, (_, count) => count - 1);
	}
}
