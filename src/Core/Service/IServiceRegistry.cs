using Prism.SDK.Native;

namespace Prism.Core.Service;

/// <summary>
/// Provides type-keyed service registration and lookup for host and module communication.
/// </summary>
[ExportNative]
public interface IServiceRegistry
{
    /// <summary>
    /// Registers a service instance under the static type <typeparamref name="TService"/>.
    /// </summary>
    /// <typeparam name="TService">The public contract used to expose the service.</typeparam>
    /// <param name="service">The service instance to register.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="service"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a service with the same type is already registered.</exception>
    void Provide<TService>(TService service) where TService : class;

    /// <summary>
    /// Resolves a service by its static contract type.
    /// </summary>
    /// <typeparam name="TService">The contract type to resolve.</typeparam>
    /// <returns>The registered service instance, or <c>null</c> when no service exists.</returns>
    TService? Resolve<TService>() where TService : class;

    /// <summary>
    /// Attempts to resolve a service by its static contract type.
    /// </summary>
    /// <typeparam name="TService">The contract type to resolve.</typeparam>
    /// <param name="service">Receives the service instance when found; otherwise <c>null</c>.</param>
    /// <returns><c>true</c> when the service exists; otherwise <c>false</c>.</returns>
    bool TryResolve<TService>(out TService? service) where TService : class;
}
