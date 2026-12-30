using SharpDX.XInput;
using System.Runtime.CompilerServices;

namespace Tgs.GamepadTracker.Services;

/// <summary>Provides the standard Windows XInput slots. HID/DirectInput providers can be added independently.</summary>
public sealed class XInputControllerProvider : IControllerProvider
{
    private static readonly UserIndex[] Slots =
        [UserIndex.One, UserIndex.Two, UserIndex.Three, UserIndex.Four];

    public string Name => "XInput";

    public Task<IReadOnlyList<ControllerDevice>> DiscoverAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var devices = new List<ControllerDevice>();
        foreach (var slot in Slots)
        {
            try
            {
                using var controller = new Controller(slot);
                if (controller.IsConnected)
                    devices.Add(new ControllerDevice($"xinput:{(int)slot}", $"XInput Controller {(int)slot + 1}", Name, true));
            }
            catch (SharpDXException)
            {
                // A disconnected/unavailable XInput slot is normal.
            }
        }
        return Task.FromResult<IReadOnlyList<ControllerDevice>>(devices);
    }

    public async IAsyncEnumerable<ControllerInputState> ReadInputAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            foreach (var slot in Slots)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Controller? controller = null;
                try
                {
                    controller = new Controller(slot);
                    if (!controller.IsConnected)
                        continue;

                    var state = controller.GetState();
                    var pad = state.Gamepad;
                    var buttons = (GamepadButtons)(ushort)pad.Buttons;
                    const double triggerMax = byte.MaxValue;
                    const double stickMax = short.MaxValue;

                    yield return new ControllerInputState(
                        $"xinput:{(int)slot}",
                        $"XInput Controller {(int)slot + 1}",
                        buttons,
                        pad.LeftTrigger / triggerMax,
                        pad.RightTrigger / triggerMax,
                        new StickInput(Math.Clamp(pad.LeftThumbX / stickMax, -1, 1), Math.Clamp(pad.LeftThumbY / stickMax, -1, 1)),
                        new StickInput(Math.Clamp(pad.RightThumbX / stickMax, -1, 1), Math.Clamp(pad.RightThumbY / stickMax, -1, 1)),
                        DateTimeOffset.UtcNow,
                        true);
                }
                catch (SharpDXException)
                {
                    // A slot can disconnect between discovery and polling.
                }
                finally
                {
                    controller?.Dispose();
                }
            }

            await Task.Delay(8, cancellationToken).ConfigureAwait(false);
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
