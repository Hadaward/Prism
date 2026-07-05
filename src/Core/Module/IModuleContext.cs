using Prism.Core.Service;
using Prism.Logger;
using Prism.SDK.Native;

namespace Prism.Core.Module;

/// <summary>
/// Exposes runtime services that are scoped to a single module instance.
/// </summary>
[ExportNative]
public interface IModuleContext
{
    /// <summary>
    /// Gets the fully qualified module identifier in the form <c>Group:Name</c>.
    /// </summary>
    /// <returns>The module id assigned from the module manifest.</returns>
    string ModuleId { get; }

    /// <summary>
    /// Gets the shared service registry used for communication between modules and the host.
    /// </summary>
    /// <returns>The service registry visible to this module.</returns>
    IServiceRegistry Services { get; }

    /// <summary>
    /// Gets the logger created for this module id.
    /// </summary>
    /// <returns>A module-scoped logger.</returns>
    ILogger Log { get; }
}
