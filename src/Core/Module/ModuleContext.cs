using Prism.Core.Service;
using Prism.Logger;
using Prism.SDK.Native;

namespace Prism.Core.Module;

/// <summary>
/// Default implementation of <see cref="IModuleContext"/> used by the runtime.
/// </summary>
[ExportNative]
public sealed class ModuleContext : IModuleContext
{
    /// <summary>
    /// Creates a context for a module and allocates a logger named after the module id.
    /// </summary>
    /// <param name="moduleId">The fully qualified id of the owning module.</param>
    /// <param name="services">The shared service registry.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="moduleId"/> or <paramref name="services"/> is <c>null</c>.</exception>
    public ModuleContext(string moduleId, IServiceRegistry services)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
        ArgumentNullException.ThrowIfNull(services);
        ModuleId = moduleId;
        Services = services;
        Log = LoggerFactory.GetLogger(moduleId);
    }

    /// <inheritdoc />
    public string ModuleId { get; }

    /// <inheritdoc />
    public IServiceRegistry Services { get; }

    /// <inheritdoc />
    public ILogger Log { get; }
}
