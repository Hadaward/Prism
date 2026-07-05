using Prism.Core.Module;
using Prism.Core.Service;

namespace Prism.Runtime.Modules;

/// <summary>
/// Coordinates module discovery and lifecycle execution across registered providers.
/// </summary>
public sealed class PrismModuleLoader : IDisposable
{
    private readonly List<IPrismModuleProvider> _providers = [];
    private readonly List<LoadedPrismModule> _loaded = [];

    /// <summary>
    /// Creates a loader backed by a shared service registry.
    /// </summary>
    /// <param name="services">The service registry passed to every module context.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is <c>null</c>.</exception>
    public PrismModuleLoader(IServiceRegistry services)
    {
        ArgumentNullException.ThrowIfNull(services);
        Services = services;
    }

    /// <summary>
    /// Gets the service registry shared by loaded modules.
    /// </summary>
    /// <returns>The active service registry.</returns>
    public IServiceRegistry Services { get; }

    /// <summary>
    /// Gets the modules discovered by the most recent <see cref="Discover"/> call.
    /// </summary>
    /// <returns>A read-only view of loaded module records.</returns>
    public IReadOnlyList<LoadedPrismModule> LoadedModules => _loaded;

    /// <summary>
    /// Adds a provider used during discovery.
    /// </summary>
    /// <param name="provider">The provider to add.</param>
    /// <returns>The current loader instance for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="provider"/> is <c>null</c>.</exception>
    public PrismModuleLoader AddProvider(IPrismModuleProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _providers.Add(provider);
        return this;
    }

    /// <summary>
    /// Discovers modules from all registered providers.
    /// </summary>
    /// <param name="applicationDirectory">The directory that contains the Prism server executable.</param>
    /// <returns>The modules discovered in provider order.</returns>
    /// <exception cref="Exception">A provider may throw when a module cannot be loaded.</exception>
    public IReadOnlyList<LoadedPrismModule> Discover(string applicationDirectory)
    {
        var context = new PrismModuleLoadContext(applicationDirectory, Services);
        _loaded.Clear();

        foreach (var provider in _providers)
        {
            foreach (var module in provider.LoadModules(context))
            {
                _loaded.Add(module);
            }
        }

        return _loaded;
    }

    /// <summary>
    /// Runs setup for every discovered module.
    /// </summary>
    /// <exception cref="Exception">Thrown when a module fails during setup.</exception>
    public void SetupAll()
    {
        foreach (var module in OrderModules(_loaded))
        {
            module.Instance.Setup(new ModuleContext(module.Manifest.Id, Services));
        }
    }

    /// <summary>
    /// Starts every discovered module.
    /// </summary>
    /// <exception cref="Exception">Thrown when a module fails during start.</exception>
    public void StartAll()
    {
        foreach (var module in OrderModules(_loaded))
        {
            module.Instance.Start();
        }
    }

    /// <summary>
    /// Shuts down discovered modules in reverse load order and disposes owned module instances.
    /// </summary>
    public void ShutdownAll()
    {
        foreach (var module in OrderModules(_loaded).Reverse())
        {
            try
            {
                module.Instance.Shutdown();
            }
            finally
            {
                if (module.OwnsLifetime && module.Instance is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        }
    }

    /// <summary>
    /// Disposes providers that own unmanaged resources.
    /// </summary>
    public void Dispose()
    {
        foreach (var provider in _providers.OfType<IDisposable>().Reverse())
        {
            provider.Dispose();
        }
    }

    /// <summary>
    /// Orders modules deterministically until dependency sorting is added.
    /// </summary>
    /// <param name="modules">The modules to order.</param>
    /// <returns>The ordered module list.</returns>
    private static IReadOnlyList<LoadedPrismModule> OrderModules(IReadOnlyList<LoadedPrismModule> modules) =>
        [.. modules
            .OrderBy(m => m.Manifest.Group, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Manifest.Name, StringComparer.OrdinalIgnoreCase)];
}
