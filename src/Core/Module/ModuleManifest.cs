using Prism.SDK.Native;

namespace Prism.Core.Module;

/// <summary>
/// Describes a Prism module identity, version, and load-order dependencies.
/// </summary>
[ExportNative]
public sealed record ModuleManifest
{
    /// <summary>
    /// Gets the module name, unique within its group.
    /// </summary>
    /// <returns>The short module name.</returns>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the group namespace used to build the fully qualified id.
    /// </summary>
    /// <returns>The module group name.</returns>
    public string Group { get; init; } = "Prism";

    /// <summary>
    /// Gets the module version displayed by the loader and host.
    /// </summary>
    /// <returns>The semantic module version.</returns>
    public Version Version { get; init; } = new(1, 0, 0);

    /// <summary>
    /// Gets the hard dependencies that must be present before this module can load.
    /// </summary>
    /// <returns>A read-only list of module ids or names.</returns>
    public IReadOnlyList<string> Dependencies { get; init; } = [];

    /// <summary>
    /// Gets the optional dependencies that should load first when present.
    /// </summary>
    /// <returns>A read-only list of optional module ids or names.</returns>
    public IReadOnlyList<string> OptionalDependencies { get; init; } = [];

    /// <summary>
    /// Gets modules that should load after this module when present.
    /// </summary>
    /// <returns>A read-only list of module ids or names.</returns>
    public IReadOnlyList<string> LoadBefore { get; init; } = [];

    /// <summary>
    /// Gets the fully qualified module id in the form <c>Group:Name</c>.
    /// </summary>
    /// <returns>The stable module id.</returns>
    public string Id => $"{Group}:{Name}";

    /// <summary>
    /// Returns the fully qualified module id.
    /// </summary>
    /// <returns>The value of <see cref="Id"/>.</returns>
    public override string ToString() => Id;
}
