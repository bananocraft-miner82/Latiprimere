namespace Latiprimere.Common.Tests.Discovery;

/// <summary>
/// Replies recorded from real devices, with their addresses, host names and UUIDs changed to made-up ones.
/// </summary>
internal static class CapturedReplies
{
	/// <summary>The ID of the question that <see cref="CanonAskedForEverything"/> answers.</summary>
	internal const ushort Id = 0x1234;

	/// <summary>
	/// A Canon TS7500i's direct reply when asked for printers and scanners together, over HTTP and HTTPS. It has the
	/// scanner's details (TXT), but leaves out the printer's.
	/// </summary>
	internal static readonly byte[] CanonAskedForEverything = Convert.FromBase64String
	(
		"""
		EjSEAAAEAAQAAAAIBF9pcHAEX3RjcAVsb2NhbAAADAABBV9pcHBzwBEADAABBl91c2NhbsARAAwAAQdfdXNjYW5zwBEADAABwC0ADAABAAAA
		CgAXFENhbm9uIFRTNzUwMGkgc2VyaWVzwC3AOgAMAAEAAAAKABcUQ2Fub24gVFM3NTAwaSBzZXJpZXPAOsAMAAwAAQAAAAoAFxRDYW5vbiBU
		Uzc1MDBpIHNlcmllc8AMwCEADAABAAAACgAXFENhbm9uIFRTNzUwMGkgc2VyaWVzwCHAVAAhAAEAAAAKABgAAAAAAFAPY2Fub24tc2Nhbm5l
		cjAxwBbAVAAQAAEAAAAKAVcJdHh0dmVycz0xF3R5PUNhbm9uIFRTNzUwMGkgc2VyaWVzHnBkbD1pbWFnZS9qcGVnLGFwcGxpY2F0aW9uL3Bk
		ZgVub3RlPT9hZG1pbnVybD1odHRwOi8vY2Fub24tc2Nhbm5lcjAxLmxvY2FsLi9pbmRleC5odG1sP3BhZ2U9UEFHRV9BQVApVVVJRD0xMTEx
		MTExMS0yMjIyLTMzMzMtNDQ0NC01NTU1NTU1NTU1NTUIdmVycz0yLjlCcmVwcmVzZW50YXRpb249aHR0cDovL2Nhbm9uLXNjYW5uZXIwMS5s
		b2NhbC4vaWNvbi9wcmludGVyX2ljb24ucG5nB3JzPWVTQ0wSY3M9Z3JheXNjYWxlLGNvbG9yDWlzPXBsYXRlbixhZGYIZHVwbGV4PUYZbW9w
		cmlhLWNlcnRpZmllZC1zY2FuPTEuNQ11c2JfTUZHPUNhbm9uwHcAIQABAAAACgAIAAAAAAG7wObAdwAQAAEAAAAKAVcJdHh0dmVycz0xF3R5
		PUNhbm9uIFRTNzUwMGkgc2VyaWVzHnBkbD1pbWFnZS9qcGVnLGFwcGxpY2F0aW9uL3BkZgVub3RlPT9hZG1pbnVybD1odHRwOi8vY2Fub24t
		c2Nhbm5lcjAxLmxvY2FsLi9pbmRleC5odG1sP3BhZ2U9UEFHRV9BQVApVVVJRD0xMTExMTExMS0yMjIyLTMzMzMtNDQ0NC01NTU1NTU1NTU1
		NTUIdmVycz0yLjlCcmVwcmVzZW50YXRpb249aHR0cDovL2Nhbm9uLXNjYW5uZXIwMS5sb2NhbC4vaWNvbi9wcmludGVyX2ljb24ucG5nB3Jz
		PWVTQ0wSY3M9Z3JheXNjYWxlLGNvbG9yDWlzPXBsYXRlbixhZGYIZHVwbGV4PUYZbW9wcmlhLWNlcnRpZmllZC1zY2FuPTEuNQ11c2JfTUZH
		PUNhbm9uwJoAIQABAAAACgAIAAAAAAJ3wObAvQAhAAEAAAAKAAgAAAAAAnfA5sDmAAEAAQAAAAoABMCoARTA5gAcAAEAAAAKABD+gAAAAAAA
		AAAAAAAAAAAB
		"""
	);
}
