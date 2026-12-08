namespace HomeDeck.Core.Devices.Input;

/// <summary>
/// Parses human-readable hotkey strings like <c>"Ctrl+Shift+M"</c> into modifier
/// + main-key form for an <see cref="IKeyboardSimulator"/>.
/// </summary>
public static class HotkeyParser
{
    public static (IReadOnlyList<VirtualKey> Modifiers, VirtualKey MainKey) Parse(string hotkey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hotkey);

        var tokens = hotkey.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var modifiers = new List<VirtualKey>();
        var mainKey = VirtualKey.None;

        foreach (var token in tokens)
        {
            var key = TokenToKey(token);
            if (IsModifier(key))
            {
                if (!modifiers.Contains(key))
                {
                    modifiers.Add(key);
                }
            }
            else if (mainKey != VirtualKey.None)
            {
                throw new FormatException($"Hotkey '{hotkey}' has more than one main key.");
            }
            else
            {
                mainKey = key;
            }
        }

        return (modifiers, mainKey);
    }

    private static bool IsModifier(VirtualKey key) =>
        key is VirtualKey.Control or VirtualKey.Shift or VirtualKey.Alt or VirtualKey.LWin or VirtualKey.RWin;

    private static VirtualKey TokenToKey(string token)
    {
        var t = token.ToLowerInvariant();
        return t switch
        {
            "ctrl" or "control" => VirtualKey.Control,
            "shift" => VirtualKey.Shift,
            "alt" or "menu" => VirtualKey.Alt,
            "win" or "winkey" or "lwin" => VirtualKey.LWin,
            "rwin" => VirtualKey.RWin,
            "esc" or "escape" => VirtualKey.Escape,
            "enter" or "return" => VirtualKey.Enter,
            "tab" => VirtualKey.Tab,
            "space" => VirtualKey.Space,
            "left" => VirtualKey.Left,
            "right" => VirtualKey.Right,
            "up" => VirtualKey.Up,
            "down" => VirtualKey.Down,
            "home" => VirtualKey.Home,
            "end" => VirtualKey.End,
            "pageup" or "pgup" => VirtualKey.PageUp,
            "pagedown" or "pgdn" => VirtualKey.PageDown,
            "insert" => VirtualKey.Insert,
            "delete" or "del" => VirtualKey.Delete,
            "backspace" => VirtualKey.Backspace,
            _ when t.Length == 1 && char.IsLetterOrDigit(t[0]) => SingleCharKey(t[0]),
            _ when t.StartsWith('f') && int.TryParse(t.AsSpan(1), out var fn) && fn is >= 1 and <= 12 => (VirtualKey)((ushort)VirtualKey.F1 + fn - 1),
            // Names only: Enum.TryParse alone also accepts numbers ("10") and lists ("A,B").
            _ when Enum.GetNames<VirtualKey>().Contains(t, StringComparer.OrdinalIgnoreCase)
                => Enum.Parse<VirtualKey>(t, ignoreCase: true),
            _ => throw new FormatException($"Unrecognized hotkey token '{token}'."),
        };
    }

    private static VirtualKey SingleCharKey(char c)
    {
        if (c is >= 'a' and <= 'z')
        {
            return (VirtualKey)((ushort)VirtualKey.A + (c - 'a'));
        }
        if (c is >= '0' and <= '9')
        {
            return (VirtualKey)((ushort)VirtualKey.D0 + (c - '0'));
        }
        throw new FormatException($"Unrecognized character key '{c}'.");
    }
}
