using System.Runtime.Versioning;
using HomeDeck.Core.Devices.Input;
using HomeDeck.Platform.Windows.Internal;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Platform.Windows.Input;

[SupportedOSPlatform("windows")]
public sealed class KeyboardSimulator : IKeyboardSimulator
{
    private readonly ILogger<KeyboardSimulator> _logger;

    public KeyboardSimulator(ILogger<KeyboardSimulator> logger)
    {
        _logger = logger;
    }

    public void Tap(VirtualKey key)
    {
        Span<Win32Input.INPUT> inputs = stackalloc Win32Input.INPUT[2];
        inputs[0] = MakeKey(key, keyUp: false);
        inputs[1] = MakeKey(key, keyUp: true);
        Send(inputs);
    }

    public void SendHotkey(string hotkey)
    {
        ArgumentException.ThrowIfNullOrEmpty(hotkey);

        var (modifiers, mainKey) = HotkeyParser.Parse(hotkey);
        if (mainKey == VirtualKey.None)
        {
            throw new ArgumentException($"Hotkey '{hotkey}' has no main key.", nameof(hotkey));
        }

        Span<Win32Input.INPUT> inputs = stackalloc Win32Input.INPUT[(modifiers.Count * 2) + 2];
        var i = 0;
        foreach (var mod in modifiers)
        {
            inputs[i++] = MakeKey(mod, keyUp: false);
        }
        inputs[i++] = MakeKey(mainKey, keyUp: false);
        inputs[i++] = MakeKey(mainKey, keyUp: true);
        for (var m = modifiers.Count - 1; m >= 0; m--)
        {
            inputs[i++] = MakeKey(modifiers[m], keyUp: true);
        }

        Send(inputs);
        _logger.LogDebug("Sent hotkey {Hotkey}", hotkey);
    }

    private static Win32Input.INPUT MakeKey(VirtualKey key, bool keyUp)
    {
        return new Win32Input.INPUT
        {
            type = Win32Input.INPUT_KEYBOARD,
            u = new Win32Input.InputUnion
            {
                ki = new Win32Input.KEYBDINPUT
                {
                    wVk = (ushort)key,
                    dwFlags = (keyUp ? Win32Input.KEYEVENTF_KEYUP : 0)
                        | (IsExtendedKey(key) ? Win32Input.KEYEVENTF_EXTENDEDKEY : 0),
                },
            },
        };
    }

    // Without this flag Windows reads these as their numeric-keypad twins.
    private static bool IsExtendedKey(VirtualKey key) => key is
        VirtualKey.Left or VirtualKey.Up or VirtualKey.Right or VirtualKey.Down
        or VirtualKey.Home or VirtualKey.End or VirtualKey.PageUp or VirtualKey.PageDown
        or VirtualKey.Insert or VirtualKey.Delete or VirtualKey.LWin or VirtualKey.RWin;

    private static void Send(Span<Win32Input.INPUT> inputs)
    {
        // SendInput accepts arrays; copy off the stack-allocated span.
        var array = inputs.ToArray();
        var sent = Win32Input.SendInput((uint)array.Length, array, System.Runtime.InteropServices.Marshal.SizeOf<Win32Input.INPUT>());
        if (sent != array.Length)
        {
            throw new InvalidOperationException($"SendInput sent {sent}/{array.Length} events.");
        }
    }
}
