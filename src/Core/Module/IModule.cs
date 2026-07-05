using Prism.SDK.Native;

namespace Prism.Core.Module;

/// <summary>
/// Defines the lifecycle contract implemented by every Prism module.
/// </summary>
[ExportNative]
public interface IModule
{
    /// <summary>
    /// Gets the identity and dependency declaration used by the loader.
    /// </summary>
    /// <returns>The module manifest.</returns>
    ModuleManifest Manifest { get; }

    /// <summary>
    /// Initializes the module with its runtime context.
    /// </summary>
    /// <param name="context">The context that exposes services, logging, and runtime facilities.</param>
    /// <exception cref="Exception">Implementations may throw when required setup resources are unavailable.</exception>
    void Setup(IModuleContext context);

    /// <summary>
    /// Starts the module after discovery and setup have completed.
    /// </summary>
    /// <exception cref="Exception">Implementations may throw when startup fails.</exception>
    void Start();

    /// <summary>
    /// Stops the module and releases any resources it owns.
    /// </summary>
    /// <exception cref="Exception">Implementations may throw when shutdown fails.</exception>
    void Shutdown();
}
