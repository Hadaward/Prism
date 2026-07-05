using Prism.Core.Service;

namespace Prism.Runtime.Modules;

/// <summary>
/// Contains shared information used while module providers discover modules.
/// </summary>
public sealed class PrismModuleLoadContext
{
    /// <summary>
    /// Creates a module load context for an application directory.
    /// </summary>
    /// <param name="applicationDirectory">The directory that contains the Prism server executable.</param>
    /// <param name="services">The shared service registry for the running server.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="applicationDirectory"/> or <paramref name="services"/> is <c>null</c>.</exception>
    public PrismModuleLoadContext(string applicationDirectory, IServiceRegistry services)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDirectory);
        ArgumentNullException.ThrowIfNull(services);
        ApplicationDirectory = Path.GetFullPath(applicationDirectory);
        Services = services;
        ModsDirectory = Path.Combine(ApplicationDirectory, "mods");
    }

    /// <summary>
    /// Gets the normalized application directory.
    /// </summary>
    /// <returns>The absolute application directory path.</returns>
    public string ApplicationDirectory { get; }

    /// <summary>
    /// Gets or sets the directory scanned for external native modules.
    /// </summary>
    /// <returns>The absolute or relative mods directory path.</returns>
    public string ModsDirectory { get; init; }

    /// <summary>
    /// Gets the service registry shared by all modules.
    /// </summary>
    /// <returns>The active service registry.</returns>
    public IServiceRegistry Services { get; }
}
