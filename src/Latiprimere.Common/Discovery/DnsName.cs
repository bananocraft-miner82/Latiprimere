namespace Latiprimere;

/// <summary>
/// A DNS name, as its labels: a device's name is one label, and may itself have dots in it. Names are compared without
/// regard to case, as DNS compares them.
/// </summary>
internal sealed class DnsName : IEquatable<DnsName>
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DnsName"/> class.
	/// </summary>
	/// <param name="labels">The labels, first to last, without the empty one that ends a name.</param>
	public DnsName(IReadOnlyList<string> labels)
	{
		ArgumentNullException.ThrowIfNull(labels);

		this.Labels = labels;
	}

	/// <summary>Gets the labels, first to last.</summary>
	public IReadOnlyList<string> Labels { get; }

	/// <summary>
	/// Makes the name of a service type on the local network, such as <c>_ipp._tcp.local</c>.
	/// </summary>
	/// <param name="serviceType">The service type, such as <c>_ipp._tcp</c>.</param>
	/// <returns>The name.</returns>
	public static DnsName OfServiceType(string serviceType)
	{
		ArgumentNullException.ThrowIfNull(serviceType);

		return new DnsName([.. serviceType.Split('.'), "local"]);
	}

	/// <summary>
	/// Tells whether this is the name of a service of a type: one label, then the type's name.
	/// </summary>
	/// <param name="serviceType">The type's name.</param>
	/// <returns>Whether it is.</returns>
	public bool IsServiceOf(DnsName serviceType)
	{
		ArgumentNullException.ThrowIfNull(serviceType);

		return this.Labels.Count == serviceType.Labels.Count + 1
			   && this.Labels.Skip(1).SequenceEqual(serviceType.Labels, StringComparer.OrdinalIgnoreCase);
	}

	/// <inheritdoc/>
	public bool Equals(DnsName? other)
	{
		return other is not null && this.Labels.SequenceEqual(other.Labels, StringComparer.OrdinalIgnoreCase);
	}

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return this.Equals(obj as DnsName);
	}

	/// <inheritdoc/>
	public override int GetHashCode()
	{
		HashCode hash = default;

		foreach (string label in this.Labels)
		{
			hash.Add(label, StringComparer.OrdinalIgnoreCase);
		}

		return hash.ToHashCode();
	}

	/// <summary>
	/// Writes the name with dots between its labels, such as <c>printer.local</c>.
	/// </summary>
	/// <returns>The name.</returns>
	public override string ToString()
	{
		return string.Join('.', this.Labels);
	}
}
