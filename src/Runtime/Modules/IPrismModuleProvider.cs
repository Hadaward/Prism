namespace Prism.Runtime.Modules;

/// <summary>
/// Discovers Prism modules from a specific source such as compiled-in factories or native plugin files.
/// </summary>
public interface IPrismModuleProvider
{
    /// <summary>
    /// Gets the provider name used for diagnostics.
    /// </summary>
    /// <returns>A human-readable provider name.</returns>
    string Name { get; }

    /// <summary>
    /// Loads modules using the supplied runtime load context.
    /// </summary>
    /// <param name="context">The application directories and shared services available during discovery.</param>
    /// <returns>The modules discovered by this provider.</returns>
    /// <exception cref="Exception">Implementations may throw when a module source is invalid or cannot be loaded.</exception>
    IReadOnlyList<LoadedPrismModule> LoadModules(PrismModuleLoadContext context);
}
