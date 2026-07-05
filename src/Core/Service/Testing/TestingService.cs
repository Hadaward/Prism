using Prism.SDK.Native;

namespace Prism.Core.Service.Testing;

/// <summary>
/// Default implementation of <see cref="ITestingService"/> used by the sample server.
/// </summary>
[ExportNative]
public sealed class TestingService : ITestingService
{
    /// <inheritdoc />
    public string SayHello(string name) => $"Hello, {name}, from Prism.Core TestingService";
}
