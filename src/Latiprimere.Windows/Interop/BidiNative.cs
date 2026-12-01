using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Latiprimere.Windows.Interop;

/// <summary>
/// Bidirectional communication with a printer's driver, <c>IBidiSpl</c> and <c>IBidiRequest</c> (ADR 0066). Its COM
/// objects are called through their function tables, as the Print Ticket streams are, so Native AOT still works.
/// </summary>
[SupportedOSPlatform("windows")]
internal static unsafe partial class BidiNative
{
	/// <summary>CLSID_BidiSpl.</summary>
	internal static readonly Guid BidiSplClass = new Guid("2A614240-A4C5-4C33-BD87-1BC709331639");

	/// <summary>IID_IBidiSpl.</summary>
	internal static readonly Guid BidiSplInterface = new Guid("D580DC0E-DE39-4649-BAA8-BF0B85A03A97");

	/// <summary>CLSID_BidiRequest.</summary>
	internal static readonly Guid BidiRequestClass = new Guid("B9162A23-45F9-47CC-80F5-FE0FE9B9E1A2");

	/// <summary>IID_IBidiRequest.</summary>
	internal static readonly Guid BidiRequestInterface = new Guid("8F348BD7-4B47-4755-8A9D-0F422DF3DC89");

	/// <summary>CLSCTX_INPROC_SERVER.</summary>
	internal const uint InProcessServer = 0x1;

	/// <summary>BIDI_ACCESS_USER: bound with the user's rights.</summary>
	internal const uint UserAccess = 0x2;

	/// <summary>BIDI_ACTION_GET_ALL: every value under a schema.</summary>
	internal const string GetAll = "GetAll";

	/// <summary>The schema of a printer's consumables.</summary>
	internal const string ConsumablesSchema = @"\Printer.Consumables";

	/// <summary>BIDI_INT.</summary>
	internal const uint IntegerType = 1;

	/// <summary>BIDI_BOOL.</summary>
	internal const uint BooleanType = 3;

	/// <summary>BIDI_STRING.</summary>
	internal const uint StringType = 4;

	/// <summary>BIDI_TEXT.</summary>
	internal const uint TextType = 5;

	/// <summary>BIDI_ENUM.</summary>
	internal const uint EnumType = 6;

	private const int ReleaseSlot = 2;        // IUnknown::Release
	private const int BindDeviceSlot = 3;     // IBidiSpl::BindDevice
	private const int UnbindDeviceSlot = 4;   // IBidiSpl::UnbindDevice
	private const int SendRecvSlot = 5;       // IBidiSpl::SendRecv
	private const int SetSchemaSlot = 3;      // IBidiRequest::SetSchema
	private const int GetResultSlot = 5;      // IBidiRequest::GetResult
	private const int GetOutputDataSlot = 6;  // IBidiRequest::GetOutputData
	private const int GetEnumCountSlot = 7;   // IBidiRequest::GetEnumCount

	/// <summary>
	/// CoCreateInstance.
	/// </summary>
	/// <param name="classId">The class.</param>
	/// <param name="outer">No aggregation.</param>
	/// <param name="context">Where it runs.</param>
	/// <param name="interfaceId">The interface wanted.</param>
	/// <param name="instance">The object.</param>
	/// <returns>An HRESULT.</returns>
	[LibraryImport(PrintTicketConstants.ComLibraryName, EntryPoint = "CoCreateInstance")]
	internal static partial int CoCreateInstance(in Guid classId, IntPtr outer, uint context, in Guid interfaceId, out IntPtr instance);

	/// <summary>
	/// CoTaskMemFree.
	/// </summary>
	/// <param name="memory">Memory COM allocated, or zero.</param>
	[LibraryImport(PrintTicketConstants.ComLibraryName, EntryPoint = "CoTaskMemFree")]
	internal static partial void CoTaskMemFree(IntPtr memory);

	/// <summary>
	/// IUnknown::Release.
	/// </summary>
	/// <param name="instance">The object, or zero.</param>
	internal static void Release(IntPtr instance)
	{
		if (instance != IntPtr.Zero)
		{
			((delegate* unmanaged[Stdcall]<IntPtr, uint>)BidiNative.Slot(instance, BidiNative.ReleaseSlot))(instance);
		}
	}

	/// <summary>
	/// IBidiSpl::BindDevice.
	/// </summary>
	/// <param name="spooler">The IBidiSpl.</param>
	/// <param name="printerName">The printer.</param>
	/// <returns>An HRESULT.</returns>
	internal static int BindDevice(IntPtr spooler, string printerName)
	{
		fixed (char* name = printerName)
		{
			return ((delegate* unmanaged[Stdcall]<IntPtr, char*, uint, int>)BidiNative.Slot(spooler, BidiNative.BindDeviceSlot))(spooler, name, BidiNative.UserAccess);
		}
	}

	/// <summary>
	/// IBidiSpl::UnbindDevice.
	/// </summary>
	/// <param name="spooler">The IBidiSpl.</param>
	/// <returns>An HRESULT.</returns>
	internal static int UnbindDevice(IntPtr spooler)
	{
		return ((delegate* unmanaged[Stdcall]<IntPtr, int>)BidiNative.Slot(spooler, BidiNative.UnbindDeviceSlot))(spooler);
	}

	/// <summary>
	/// IBidiSpl::SendRecv.
	/// </summary>
	/// <param name="spooler">The IBidiSpl.</param>
	/// <param name="action">The action, such as <see cref="GetAll"/>.</param>
	/// <param name="request">The IBidiRequest.</param>
	/// <returns>An HRESULT.</returns>
	internal static int SendRecv(IntPtr spooler, string action, IntPtr request)
	{
		fixed (char* text = action)
		{
			return ((delegate* unmanaged[Stdcall]<IntPtr, char*, IntPtr, int>)BidiNative.Slot(spooler, BidiNative.SendRecvSlot))(spooler, text, request);
		}
	}

	/// <summary>
	/// IBidiRequest::SetSchema.
	/// </summary>
	/// <param name="request">The IBidiRequest.</param>
	/// <param name="schema">The schema.</param>
	/// <returns>An HRESULT.</returns>
	internal static int SetSchema(IntPtr request, string schema)
	{
		fixed (char* text = schema)
		{
			return ((delegate* unmanaged[Stdcall]<IntPtr, char*, int>)BidiNative.Slot(request, BidiNative.SetSchemaSlot))(request, text);
		}
	}

	/// <summary>
	/// IBidiRequest::GetResult.
	/// </summary>
	/// <param name="request">The IBidiRequest.</param>
	/// <param name="result">The request's own HRESULT.</param>
	/// <returns>An HRESULT.</returns>
	internal static int GetResult(IntPtr request, out int result)
	{
		int value;
		int called = ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)BidiNative.Slot(request, BidiNative.GetResultSlot))(request, &value);
		result = value;

		return called;
	}

	/// <summary>
	/// IBidiRequest::GetEnumCount.
	/// </summary>
	/// <param name="request">The IBidiRequest.</param>
	/// <param name="count">How many values came back.</param>
	/// <returns>An HRESULT.</returns>
	internal static int GetEnumCount(IntPtr request, out uint count)
	{
		uint value;
		int called = ((delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)BidiNative.Slot(request, BidiNative.GetEnumCountSlot))(request, &value);
		count = value;

		return called;
	}

	/// <summary>
	/// IBidiRequest::GetOutputData. The caller frees <paramref name="schema"/> and <paramref name="data"/> with
	/// <see cref="CoTaskMemFree"/>.
	/// </summary>
	/// <param name="request">The IBidiRequest.</param>
	/// <param name="index">Which value.</param>
	/// <param name="schema">The value's schema, a string.</param>
	/// <param name="type">The value's type.</param>
	/// <param name="data">The value.</param>
	/// <param name="size">Its size in bytes.</param>
	/// <returns>An HRESULT.</returns>
	internal static int GetOutputData(IntPtr request, uint index, out IntPtr schema, out uint type, out IntPtr data, out uint size)
	{
		IntPtr schemaValue;
		uint typeValue;
		IntPtr dataValue;
		uint sizeValue;
		int called = ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, uint*, IntPtr*, uint*, int>)BidiNative.Slot(request, BidiNative.GetOutputDataSlot))
			(request, index, &schemaValue, &typeValue, &dataValue, &sizeValue);

		schema = schemaValue;
		type = typeValue;
		data = dataValue;
		size = sizeValue;

		return called;
	}

	/// <summary>
	/// Gets a method from a COM object's function table.
	/// </summary>
	/// <param name="instance">The object.</param>
	/// <param name="slot">The method's place in the table.</param>
	/// <returns>The method.</returns>
	private static IntPtr Slot(IntPtr instance, int slot)
	{
		IntPtr table = *(IntPtr*)instance;

		return ((IntPtr*)table)[slot];
	}
}
