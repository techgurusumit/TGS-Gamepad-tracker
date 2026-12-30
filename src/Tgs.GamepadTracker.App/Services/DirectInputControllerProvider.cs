using SharpDX.DirectInput;
using System.Runtime.CompilerServices;

namespace Tgs.GamepadTracker.Services;

/// <summary>
/// DirectInput provider for gamepads and joysticks exposed by Windows as DirectInput devices.
/// This complements XInput; devices hidden by exclusive software remappers may not appear here.
/// </summary>
public sealed class DirectInputControllerProvider : IControllerProvider
{
    private readonly DirectInput _directInput = new();
    private readonly Dictionary<Guid, (Joystick Device, string Name)> _devices = new();
    private readonly object _sync = new();

    public string Name => "DirectInput";

    public Task<IReadOnlyList<ControllerDevice>> DiscoverAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var found = new List<ControllerDevice>();

        var instances = _directInput.GetDevices(DeviceType.Gamepad, DeviceEnumerationFlags.AttachedOnly)
            .Concat(_directInput.GetDevices(DeviceType.Joystick, DeviceEnumerationFlags.AttachedOnly))
            .GroupBy(x => x.InstanceGuid)
            .Select(x => x.First());

        foreach (var instance in instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                lock (_sync)
                {
                    if (!_devices.ContainsKey(instance.InstanceGuid))
                    {
                        var joystick = new Joystick(_directInput, instance.InstanceGuid);
                        joystick.Properties.BufferSize = 32;
                        joystick.Acquire();
                        _devices.Add(instance.InstanceGuid, (joystick, instance.ProductName));
                    }
                }

                found.Add(new ControllerDevice(
                    $"dinput:{instance.InstanceGuid:D}",
                    string.IsNullOrWhiteSpace(instance.ProductName) ? "DirectInput Gamepad" : instance.ProductName,
                    Name,
                    true));
            }
            catch (Exception)
            {
                // Devices can disappear while Windows is enumerating them.
            }
        }

        return Task.FromResult<IReadOnlyList<ControllerDevice>>(found);
    }

    public async IAsyncEnumerable<ControllerInputState> ReadInputAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            KeyValuePair<Guid, (Joystick Device, string Name)>[] snapshot;
            lock (_sync)
                snapshot = _devices.ToArray();

            foreach (var entry in snapshot)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ControllerInputState? input = null;
                try
                {
                    entry.Value.Device.Poll();
                    var state = entry.Value.Device.GetCurrentState();
                    var buttons = state.Buttons;
                    GamepadButtons mapped = GamepadButtons.None;

                    if (IsPressed(buttons, 0)) mapped |= GamepadButtons.A;
                    if (IsPressed(buttons, 1)) mapped |= GamepadButtons.B;
                    if (IsPressed(buttons, 2)) mapped |= GamepadButtons.X;
                    if (IsPressed(buttons, 3)) mapped |= GamepadButtons.Y;
                    if (IsPressed(buttons, 4)) mapped |= GamepadButtons.LeftShoulder;
                    if (IsPressed(buttons, 5)) mapped |= GamepadButtons.RightShoulder;
                    if (IsPressed(buttons, 6)) mapped |= GamepadButtons.Back;
                    if (IsPressed(buttons, 7)) mapped |= GamepadButtons.Start;
                    if (IsPressed(buttons, 8)) mapped |= GamepadButtons.LeftThumb;
                    if (IsPressed(buttons, 9)) mapped |= GamepadButtons.RightThumb;
                    MapPov(state.PointOfViewControllers, ref mapped);

                    var sliders = state.Sliders ?? Array.Empty<int>();
                    var leftTrigger = sliders.Length > 0 ? NormalizeTrigger(sliders[0]) : 0;
                    var rightTrigger = sliders.Length > 1 ? NormalizeTrigger(sliders[1]) : 0;

                    input = new ControllerInputState(
                        $"dinput:{entry.Key:D}",
                        string.IsNullOrWhiteSpace(entry.Value.Name) ? "DirectInput Gamepad" : entry.Value.Name,
                        mapped,
                        leftTrigger,
                        rightTrigger,
                        new StickInput(NormalizeAxis(state.X), -NormalizeAxis(state.Y)),
                        new StickInput(NormalizeAxis(state.RotationX), -NormalizeAxis(state.RotationY)),
                        DateTimeOffset.UtcNow,
                        true);
                }
                catch (Exception)
                {
                    // The device may disconnect or become unavailable during polling.
                }

                if (input is not null)
                    yield return input;
            }

            await Task.Delay(12, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsPressed(bool[] buttons, int index) =>
        buttons is not null && buttons.Length > index && buttons[index];

    private static double NormalizeAxis(int value) =>
        Math.Clamp((value - 32767.5) / 32767.5, -1d, 1d);

    private static double NormalizeTrigger(int value) =>
        Math.Clamp(value / 65535d, 0d, 1d);

    private static void MapPov(int[]? povs, ref GamepadButtons buttons)
    {
        if (povs is null || povs.Length == 0 || povs[0] < 0 || povs[0] >= 36000)
            return;

        var angle = povs[0];
        if (angle >= 31500 || angle < 4500) buttons |= GamepadButtons.DPadUp;
        if (angle >= 4500 && angle < 13500) buttons |= GamepadButtons.DPadRight;
        if (angle >= 13500 && angle < 22500) buttons |= GamepadButtons.DPadDown;
        if (angle >= 22500 && angle < 31500) buttons |= GamepadButtons.DPadLeft;
    }

    public ValueTask DisposeAsync()
    {
        lock (_sync)
        {
            foreach (var item in _devices.Values)
            {
                try { item.Device.Unacquire(); } catch { }
                item.Device.Dispose();
            }
            _devices.Clear();
        }
        _directInput.Dispose();
        return ValueTask.CompletedTask;
    }
}
