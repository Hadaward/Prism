using Prism.Core.Module;

namespace Prism.Runtime.Modules;

/// <summary>
/// Provides modules that are compiled directly into the Prism server process.
/// </summary>
public sealed class InternalModuleProvider : IPrismModuleProvider
{
    private readonly List<Func<IModule>> _factories = [];

    /// <inheritdoc />
    public string Name => "Internal";

    /// <summary>
    /// Registers an internal module type that has a public parameterless constructor.
    /// </summary>
    /// <typeparam name="TModule">The internal module type to instantiate during discovery.</typeparam>
    /// <returns>The current provider instance for chaining.</returns>
    public InternalModuleProvider Register<TModule>() where TModule : IModule, new()
    {
        _factories.Add(static () => new TModule());
        return this;
    }

    /// <summary>
    /// Registers a factory that creates an internal module instance.
    /// </summary>
    /// <param name="factory">The factory used during module discovery.</param>
    /// <returns>The current provider instance for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="factory"/> is <c>null</c>.</exception>
    public InternalModuleProvider Register(Func<IModule> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factories.Add(factory);
        return this;
    }

    /// <inheritdoc />
    public IReadOnlyList<LoadedPrismModule> LoadModules(PrismModuleLoadContext context)
    {
        var modules = new List<LoadedPrismModule>(_factories.Count);
        foreach (var factory in _factories)
        {
            var module = factory();
            modules.Add(new LoadedPrismModule(module, PrismModuleOrigin.Internal, "<internal>"));
        }

        return modules;
    }
}
