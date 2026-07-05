using NLog;

namespace Prism.Logger;

/// <summary>
/// NLog-backed implementation of the Prism logger facade.
/// </summary>
/// <remarks>
/// Creates a logger for the supplied name.
/// </remarks>
/// <param name="name">The NLog logger name.</param>
internal sealed class PrismLogger(string name) : ILogger
{
    private readonly NLog.ILogger _logger = LogManager.GetLogger(name);

    /// <inheritdoc />
    public void Trace(string message) => _logger.Trace(message);

    /// <inheritdoc />
    public void Debug(string message) => _logger.Debug(message);

    /// <inheritdoc />
    public void Info(string message) => _logger.Info(message);

    /// <inheritdoc />
    public void Warn(string message) => _logger.Warn(message);

    /// <inheritdoc />
    public void Error(string message) => _logger.Error(message);

    /// <inheritdoc />
    public void Fatal(string message) => _logger.Fatal(message);
}
