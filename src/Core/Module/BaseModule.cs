using Prism.Logger;
using Prism.SDK.Native;

namespace Prism.Core.Module;

/// <summary>
/// Provides the default base implementation for Prism modules.
/// </summary>
/// <remarks>
/// Module authors inherit from this type to implement setup, start, and shutdown hooks without
/// manually implementing the native-exported <see cref="IModule"/> contract.
/// </remarks>
[ExportNative]
public abstract class BaseModule : IModule
{
    private IModuleContext? _context;

    /// <summary>
    /// Gets the module identity and dependency declaration used by the Prism loader.
    /// </summary>
    /// <returns>The immutable manifest for this module instance.</returns>
    public abstract ModuleManifest Manifest { get; }

    /// <summary>
    /// Gets the module context assigned during setup.
    /// </summary>
    /// <returns>The active module context.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the module is accessed before setup.</exception>
    protected IModuleContext Context =>
        _context ?? throw new InvalidOperationException($"Module '{Manifest.Name}' has not been set up yet.");

    /// <summary>
    /// Gets the module-scoped logger from <see cref="Context"/>.
    /// </summary>
    /// <returns>The logger associated with this module id.</returns>
    protected ILogger Log => Context.Log;

    /// <summary>
    /// Assigns the runtime context and calls <see cref="OnSetup"/>.
    /// </summary>
    /// <param name="context">The context created by the Prism runtime for this module.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> is <c>null</c>.</exception>
    void IModule.Setup(IModuleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        OnSetup();
    }

    /// <summary>
    /// Calls <see cref="OnStart"/> when the runtime starts the module.
    /// </summary>
    void IModule.Start() => OnStart();

    /// <summary>
    /// Calls <see cref="OnShutdown"/> when the runtime shuts the module down.
    /// </summary>
    void IModule.Shutdown() => OnShutdown();

    /// <summary>
    /// Runs during module setup after the context has been assigned.
    /// </summary>
    protected virtual void OnSetup() { }

    /// <summary>
    /// Runs when all discovered modules have been set up and the module is allowed to begin work.
    /// </summary>
    protected virtual void OnStart() { }

    /// <summary>
    /// Runs during server shutdown and should release resources owned by the module.
    /// </summary>
    protected virtual void OnShutdown() { }
}
