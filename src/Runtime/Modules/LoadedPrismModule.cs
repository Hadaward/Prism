using Prism.Core.Module;

namespace Prism.Runtime.Modules;

/// <summary>
/// Identifies where a loaded module came from.
/// </summary>
public enum PrismModuleOrigin
{
    /// <summary>The module was compiled into the host process.</summary>
    Internal = 1,

    /// <summary>The module was loaded from an external NativeAOT plugin library.</summary>
    ExternalNative = 2,
}

/// <summary>
/// Represents a module discovered by a module provider.
/// </summary>
/// <param name="Instance">The module instance used by the loader.</param>
/// <param name="Origin">The source category of the module.</param>
/// <param name="Source">The file path or provider-specific source description.</param>
/// <param name="OwnsLifetime">Whether the loader should dispose the instance when it is shut down.</param>
public sealed record LoadedPrismModule(
    IModule Instance,
    PrismModuleOrigin Origin,
    string Source,
    bool OwnsLifetime = true)
{
    /// <summary>
    /// Gets the manifest exposed by the module instance.
    /// </summary>
    /// <returns>The module manifest.</returns>
    public ModuleManifest Manifest => Instance.Manifest;
}
