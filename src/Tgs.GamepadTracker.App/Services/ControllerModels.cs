namespace Tgs.GamepadTracker.Services;

[Flags]
public enum GamepadButtons
{
    None = 0,
    DPadUp = 1 << 0, DPadDown = 1 << 1, DPadLeft = 1 << 2, DPadRight = 1 << 3,
    Start = 1 << 4, Back = 1 << 5, LeftThumb = 1 << 6, RightThumb = 1 << 7,
    LeftShoulder = 1 << 8, RightShoulder = 1 << 9,
    A = 1 << 12, B = 1 << 13, X = 1 << 14, Y = 1 << 15
}

public sealed record StickInput(double X, double Y);

public sealed record ControllerInputState(
    string DeviceId,
    string DisplayName,
    GamepadButtons Buttons,
    double LeftTrigger,
    double RightTrigger,
    StickInput LeftStick,
    StickInput RightStick,
    DateTimeOffset CapturedAt,
    bool IsConnected);

public sealed record ControllerDevice(
    string DeviceId,
    string DisplayName,
    string Provider,
    bool IsConnected);
