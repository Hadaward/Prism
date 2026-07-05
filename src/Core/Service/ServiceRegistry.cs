using Prism.SDK.Native;
using System.Collections.Concurrent;

namespace Prism.Core.Service;

/// <summary>
/// Thread-safe in-process implementation of <see cref="IServiceRegistry"/>.
/// </summary>
[ExportNative]
public sealed class ServiceRegistry : IServiceRegistry
{
    private readonly ConcurrentDictionary<Type, object> _services = new();

    /// <inheritdoc />
    public void Provide<TService>(TService service) where TService : class
    {
        ArgumentNullException.ThrowIfNull(service);
        if (!_services.TryAdd(typeof(TService), service))
        {
            throw new InvalidOperationException($"Service '{typeof(TService).Name}' is already provided.");
        }
    }

    /// <inheritdoc />
    public TService? Resolve<TService>() where TService : class =>
        _services.TryGetValue(typeof(TService), out var service)
            ? (TService)service
            : null;

    /// <inheritdoc />
    public bool TryResolve<TService>(out TService? service) where TService : class
    {
        if (_services.TryGetValue(typeof(TService), out var found))
        {
            service = (TService)found;
            return true;
        }

        service = null;
        return false;
    }
}
