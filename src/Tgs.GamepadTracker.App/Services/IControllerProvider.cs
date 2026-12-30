namespace Tgs.GamepadTracker.Services;

public interface IControllerProvider : IAsyncDisposable
{
    string Name { get; }
    Task<IReadOnlyList<ControllerDevice>> DiscoverAsync(CancellationToken cancellationToken);
    IAsyncEnumerable<ControllerInputState> ReadInputAsync(CancellationToken cancellationToken);
}
