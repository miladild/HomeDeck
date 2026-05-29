namespace HomeDeck.Core.Devices.Input;

/// <summary>
/// Subset of common virtual keys, valued to match Windows VK codes so they can be passed
/// straight into <c>SendInput</c> on Windows. Other platforms map these to their own codes.
/// </summary>
public enum VirtualKey : ushort
{
    None = 0,

    Backspace = 0x08,
    Tab = 0x09,
    Enter = 0x0D,
    Escape = 0x1B,
    Space = 0x20,

    Shift = 0x10,
    Control = 0x11,
    Alt = 0x12,
    LWin = 0x5B,
    RWin = 0x5C,

    Left = 0x25,
    Up = 0x26,
    Right = 0x27,
    Down = 0x28,

    Insert = 0x2D,
    Delete = 0x2E,
    Home = 0x24,
    End = 0x23,
    PageUp = 0x21,
    PageDown = 0x22,

    D0 = 0x30, D1, D2, D3, D4, D5, D6, D7, D8, D9,

    A = 0x41, B, C, D, E, F, G, H, I, J, K, L, M,
    N, O, P, Q, R, S, T, U, V, W, X, Y, Z,

    F1 = 0x70, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,

    VolumeMute = 0xAD,
    VolumeDown = 0xAE,
    VolumeUp = 0xAF,
    MediaNext = 0xB0,
    MediaPrev = 0xB1,
    MediaStop = 0xB2,
    MediaPlayPause = 0xB3,
}
