namespace Prism.SDK.Native;

/// <summary>
/// Marks a Prism API symbol that must be projected into the stable native ABI.
/// </summary>
/// <remarks>
/// The SDK owns this attribute so Prism.Core can describe the exported API surface without owning
/// the code generator implementation.
/// </remarks>
[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Property, Inherited = false)]
public sealed class ExportNativeAttribute : Attribute
{
}
