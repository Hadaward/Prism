namespace Prism.SDK.Native;

/// <summary>
/// Overrides the stable ABI TypeId or MemberId generated for a symbol.
/// </summary>
[AttributeUsage(AttributeTargets.Interface | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Parameter, Inherited = false)]
public sealed class NativeTypeIdAttribute : Attribute
{
    /// <summary>
    /// Creates an override from an unsigned 64-bit id.
    /// </summary>
    /// <param name="value">The exact TypeId or MemberId to use.</param>
    public NativeTypeIdAttribute(ulong value) => Value = value;

    /// <summary>
    /// Creates an override from a decimal or hexadecimal string.
    /// </summary>
    /// <param name="value">The id text. Hexadecimal values may use the <c>0x</c> prefix.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> is empty.</exception>
    /// <exception cref="FormatException">Thrown when <paramref name="value"/> cannot be parsed as an unsigned integer.</exception>
    public NativeTypeIdAttribute(string value) => Value = Parse(value);

    /// <summary>
    /// Gets the id supplied by the attribute.
    /// </summary>
    /// <returns>The stable ABI id.</returns>
    public ulong Value { get; }

    /// <summary>
    /// Parses a decimal or hexadecimal id string.
    /// </summary>
    /// <param name="value">The id text.</param>
    /// <returns>The parsed unsigned 64-bit id.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> is empty.</exception>
    /// <exception cref="FormatException">Thrown when <paramref name="value"/> is not a valid number.</exception>
    private static ulong Parse(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToUInt64(value[2..], 16)
            : Convert.ToUInt64(value, 10);
    }
}
