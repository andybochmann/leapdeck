namespace LeapDeck.Core.Hands;

public readonly record struct Vec3(float X, float Y, float Z);

public enum Handedness { Left, Right }

/// <summary>Millimetres from the device centre. Y is up, Z is toward the user.</summary>
public sealed record HandFrame(Vec3 Palm, float SpeedMmPerSecond, float PalmNormalY,
                               float Grab, float Pinch, Handedness Hand);
