using Prism.Runtime.Native;

namespace Prism.Runtime.Modules;

/// <summary>
/// Loads external Prism modules from NativeAOT shared libraries in the mods directory.
/// </summary>
public sealed unsafe class NativeModuleProvider : IPrismModuleProvider, IDisposable
{
    private readonly List<NativePluginHandle> _plugins = [];

    /// <inheritdoc />
    public string Name => "Native";

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Thrown when a native plugin is malformed or uses an incompatible ABI version.</exception>
    public IReadOnlyList<LoadedPrismModule> LoadModules(PrismModuleLoadContext context)
    {
        if (!Directory.Exists(context.ModsDirectory))
        {
            return [];
        }

        var modules = new List<LoadedPrismModule>();
        foreach (var file in EnumerateNativeLibraries(context.ModsDirectory))
        {
            NativePluginHandle plugin;
            try
            {
                plugin = new NativePluginHandle(file);
            }
            catch (BadImageFormatException)
            {
                // Not a native Prism module. This commonly happens when managed dependency DLLs
                // are copied into mods/ beside the actual NativeAOT plugin DLL.
                continue;
            }
            catch (DllNotFoundException ex)
            {
                throw new InvalidOperationException($"Native plugin '{file}' could not be loaded because one of its native dependencies was not found.", ex);
            }

            if (!plugin.TryGetPluginExport(out var getPlugin))
            {
                plugin.Dispose();
                continue;
            }

            var abi = getPlugin(PrismNativeHostAbi.Get());

            if (abi == null)
            {
                plugin.Dispose();
                throw new InvalidOperationException($"Native plugin '{file}' returned a null ABI pointer.");
            }

            if (abi->AbiVersion != PrismNativePluginContracts.AbiVersion)
            {
                plugin.Dispose();
                throw new InvalidOperationException($"Native plugin '{file}' uses ABI version {abi->AbiVersion}, expected {PrismNativePluginContracts.AbiVersion}.");
            }

            _plugins.Add(plugin);

            for (var i = 0; i < abi->ModuleCount; i++)
            {
                var module = new NativeExternalModule(&abi->Modules[i]);
                modules.Add(new LoadedPrismModule(module, PrismModuleOrigin.ExternalNative, file));
            }
        }

        return modules;
    }

    /// <summary>
    /// Releases all native libraries owned by this provider.
    /// </summary>
    public void Dispose()
    {
        for (var i = _plugins.Count - 1; i >= 0; i--)
        {
            _plugins[i].Dispose();
        }

        _plugins.Clear();
    }

    /// <summary>
    /// Enumerates platform-specific native library files from a directory.
    /// </summary>
    /// <param name="directory">The directory to scan.</param>
    /// <returns>Native library paths in deterministic order.</returns>
    private static IEnumerable<string> EnumerateNativeLibraries(string directory)
    {
        var pattern = OperatingSystem.IsWindows() ? "*.dll" : OperatingSystem.IsMacOS() ? "*.dylib" : "*.so";
        return Directory.EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
    }
}
