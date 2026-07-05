using Prism.SDK.Native;

namespace Prism.Logger;

/// <summary>
/// Defines the Prism logging facade exported through the native ABI.
/// </summary>
[ExportNative]
public interface ILogger
{
    /// <summary>Writes a trace-level diagnostic message.</summary>
    /// <param name="message">The message to write.</param>
    void Trace(string message);

    /// <summary>Writes a debug-level diagnostic message.</summary>
    /// <param name="message">The message to write.</param>
    void Debug(string message);

    /// <summary>Writes an informational message.</summary>
    /// <param name="message">The message to write.</param>
    void Info(string message);

    /// <summary>Writes a warning message.</summary>
    /// <param name="message">The message to write.</param>
    void Warn(string message);

    /// <summary>Writes an error message.</summary>
    /// <param name="message">The message to write.</param>
    void Error(string message);

    /// <summary>Writes a fatal error message.</summary>
    /// <param name="message">The message to write.</param>
    void Fatal(string message);
}
