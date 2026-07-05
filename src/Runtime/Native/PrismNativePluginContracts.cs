using System.Runtime.InteropServices;
using Prism.Runtime.Interop;

namespace Prism.Runtime.Native;

/// <summary>
/// Defines constants shared by the Prism host and external NativeAOT plugins.
/// </summary>
public static unsafe class PrismNativePluginContracts
{
    /// <summary>
    /// Gets the current native plugin ABI version.
    /// </summary>
    public const uint AbiVersion = 1;

    /// <summary>
    /// Gets the native export name every Prism plugin must expose.
    /// </summary>
    public const string EntryPoint = "Prism_GetPlugin";
}

/// <summary>
/// Native function table exposed by the Prism host to external plugins.
/// </summary>
public unsafe struct PrismHostAbi
{
    /// <summary>The ABI version implemented by the host.</summary>
    public uint AbiVersion;

    /// <summary>Writes a log message using a host logger.</summary>
    public delegate* unmanaged<PrismAbiString, int, PrismAbiString, void> Log;

    /// <summary>Registers a plugin-provided service by ABI TypeId.</summary>
    public delegate* unmanaged<ulong, PrismAbiObject, PrismAbiCallResult> ProvideService;

    /// <summary>Resolves a host or plugin service by ABI TypeId.</summary>
    public delegate* unmanaged<ulong, PrismAbiCallResult> ResolveService;
}

/// <summary>
/// Top-level ABI record returned by a native Prism plugin.
/// </summary>
public unsafe struct PrismPluginAbi
{
    /// <summary>The ABI version implemented by the plugin.</summary>
    public uint AbiVersion;

    /// <summary>The plugin display name encoded as UTF-8.</summary>
    public PrismAbiString Name;

    /// <summary>The number of modules in <see cref="Modules"/>.</summary>
    public int ModuleCount;

    /// <summary>Pointer to the native module ABI table.</summary>
    public PrismNativeModuleAbi* Modules;
}

/// <summary>
/// Native ABI record for one module exported by a plugin.
/// </summary>
public unsafe struct PrismNativeModuleAbi
{
    /// <summary>The stable ABI TypeId for the module type.</summary>
    public ulong TypeId;

    /// <summary>The module name encoded as UTF-8.</summary>
    public PrismAbiString Name;

    /// <summary>The module group encoded as UTF-8.</summary>
    public PrismAbiString Group;

    /// <summary>The module version encoded as UTF-8.</summary>
    public PrismAbiString Version;

    /// <summary>Creates a native module instance and returns its opaque handle.</summary>
    public delegate* unmanaged<nint> Create;

    /// <summary>Runs module setup with the host ABI and module id.</summary>
    public delegate* unmanaged<nint, PrismHostAbi*, PrismAbiString, int> Setup;

    /// <summary>Starts the module instance.</summary>
    public delegate* unmanaged<nint, int> Start;

    /// <summary>Shuts down the module instance.</summary>
    public delegate* unmanaged<nint, int> Shutdown;

    /// <summary>Destroys the native module instance.</summary>
    public delegate* unmanaged<nint, void> Destroy;
}

/// <summary>
/// Owns a native library handle and resolves the Prism plugin entry point.
/// </summary>
/// <remarks>
/// Loads a native plugin library from disk.
/// </remarks>
/// <param name="path">Path to the native library.</param>
/// <exception cref="DllNotFoundException">Thrown when the library or one of its dependencies cannot be loaded.</exception>
/// <exception cref="BadImageFormatException">Thrown when the file is not a valid native library for the current process.</exception>
internal sealed unsafe class NativePluginHandle(string path) : IDisposable
{
    private nint _library = NativeLibrary.Load(path);

    /// <summary>
    /// Gets the loaded library path.
    /// </summary>
    /// <returns>The native library path.</returns>
    public string Path { get; } = path;

    /// <summary>
    /// Attempts to resolve the Prism plugin entry point.
    /// </summary>
    /// <param name="export">Receives the entry point delegate when found.</param>
    /// <returns><c>true</c> when the library exports <c>Prism_GetPlugin</c>; otherwise <c>false</c>.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when this handle has already been disposed.</exception>
    public bool TryGetPluginExport(out delegate* unmanaged<PrismHostAbi*, PrismPluginAbi*> export)
    {
        if (_library == 0)
        {
            throw new ObjectDisposedException(nameof(NativePluginHandle));
        }

        if (!NativeLibrary.TryGetExport(_library, PrismNativePluginContracts.EntryPoint, out var symbol))
        {
            export = null;
            return false;
        }

        export = (delegate* unmanaged<PrismHostAbi*, PrismPluginAbi*>)symbol;
        return true;
    }

    /// <summary>
    /// Frees the native library handle.
    /// </summary>
    public void Dispose()
    {
        if (_library != 0)
        {
            NativeLibrary.Free(_library);
            _library = 0;
        }
    }
}

/// <summary>
/// Provides utility conversions for ABI UTF-8 strings.
/// </summary>
internal static class PrismAbiStringExtensions
{
    /// <summary>
    /// Converts an ABI string to a managed string.
    /// </summary>
    /// <param name="value">The ABI string to convert.</param>
    /// <returns>The decoded string, or an empty string when the ABI value is null.</returns>
    public static unsafe string ToManagedString(this PrismAbiString value) =>
        PrismNativeAbi.StringFromNative(value) ?? string.Empty;

    /// <summary>
    /// Frees memory allocated for an ABI string.
    /// </summary>
    /// <param name="value">The ABI string to free.</param>
    public static unsafe void FreeNative(this PrismAbiString value)
    {
        if (value.Data != null)
        {
            NativeMemory.Free(value.Data);
        }
    }
}
