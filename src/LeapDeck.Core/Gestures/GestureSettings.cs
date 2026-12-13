namespace LeapDeck.Core.Gestures;

public sealed record GestureSettings
{
    public double HoldToOpenSeconds { get; init; } = 0.5;
    public double StillSpeedMmPerSecond { get; init; } = 90;
    public double ReopenCooldownSeconds { get; init; } = 1.5;
    public double HandLostSeconds { get; init; } = 0.5;
    public double OpenPalmMaxGrab { get; init; } = 0.3;
    public double OpenPalmMaxPinch { get; init; } = 0.4;
    public double PalmDownMaxNormalY { get; init; } = -0.6;
    public double GrabOn { get; init; } = 0.95;
    public double FistReleaseGrab { get; init; } = 0.5;
    public double PinchOn { get; init; } = 0.8;
    public double PinchOff { get; init; } = 0.5;
    public double PinchMaxGrab { get; init; } = 0.7;
    public double PinchConfirmSeconds { get; init; } = 0.12;
    public double ReachXMm { get; init; } = 60;
    public double ReachYMm { get; init; } = 40;
    public double Smoothing { get; init; } = 0.35;
    public double ZoneXMm { get; init; } = 160;
    public double ZoneZMm { get; init; } = 160;
    public double ZoneMinYMm { get; init; } = 80;
    public double ZoneMaxYMm { get; init; } = 450;
    public bool ScrollEnabled { get; init; } = true;
    public double ScrollGain { get; init; } = 10;
}
