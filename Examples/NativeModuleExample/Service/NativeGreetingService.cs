namespace NativeModuleExample.Service;

/// <summary>
/// Example implementation of a service exported by the external NativeAOT module.
/// </summary>
public sealed class NativeGreetingService : INativeGreetingService
{
    /// <inheritdoc />
    public string SayHello(string name) => $"Hello, {name}, from NativeModuleExample.dll";
}
