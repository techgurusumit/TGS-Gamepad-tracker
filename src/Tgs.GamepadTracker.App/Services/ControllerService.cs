namespace Tgs.GamepadTracker.Services;

public sealed class ControllerService(IEnumerable<IControllerProvider> providers)
{
    private readonly IReadOnlyList<IControllerProvider> _providers = providers.ToArray();

    public async Task<IReadOnlyList<ControllerDevice>> DiscoverAllAsync(CancellationToken cancellationToken = default)
    {
        var results = await Task.WhenAll(_providers.Select(p => SafeDiscoverAsync(p, cancellationToken)));
        return results.SelectMany(x => x)
            .GroupBy(d => d.DeviceId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToArray();
    }

    private static async Task<IReadOnlyList<ControllerDevice>> SafeDiscoverAsync(
        IControllerProvider provider, CancellationToken cancellationToken)
    {
        try { return await provider.DiscoverAsync(cancellationToken); }
        catch (OperationCanceledException) { throw; }
        catch { return Array.Empty<ControllerDevice>(); }
    }

    public async IAsyncEnumerable<ControllerInputState> ReadAllAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var channels = System.Threading.Channels.Channel.CreateUnbounded<ControllerInputState>();
        var tasks = _providers.Select(async provider =>
        {
            try
            {
                await foreach (var input in provider.ReadInputAsync(cancellationToken).WithCancellation(cancellationToken))
                    await channels.Writer.WriteAsync(input, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
            catch { /* Individual provider failures must not stop other input providers. */ }
        }).ToArray();

        _ = Task.WhenAll(tasks).ContinueWith(_ => channels.Writer.TryComplete(), TaskScheduler.Default);
        await foreach (var input in channels.Reader.ReadAllAsync(cancellationToken))
            yield return input;
    }
}
