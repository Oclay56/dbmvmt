internal static class KeyParser
{
    private static readonly Dictionary<string, int> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TAB"] = 0x09,
        ["ENTER"] = 0x0D,
        ["RETURN"] = 0x0D,
        ["SHIFT"] = 0x10,
        ["CTRL"] = 0x11,
        ["CONTROL"] = 0x11,
        ["ALT"] = 0x12,
        ["PAUSE"] = 0x13,
        ["CAPSLOCK"] = 0x14,
        ["ESC"] = 0x1B,
        ["ESCAPE"] = 0x1B,
        ["SPACE"] = 0x20,
        ["PAGEUP"] = 0x21,
        ["PAGEDOWN"] = 0x22,
        ["END"] = 0x23,
        ["HOME"] = 0x24,
        ["LEFT"] = 0x25,
        ["UP"] = 0x26,
        ["RIGHT"] = 0x27,
        ["DOWN"] = 0x28,
        ["INSERT"] = 0x2D,
        ["DELETE"] = 0x2E,
        ["LSHIFT"] = 0xA0,
        ["RSHIFT"] = 0xA1,
        ["LCTRL"] = 0xA2,
        ["RCTRL"] = 0xA3,
        ["LALT"] = 0xA4,
        ["RALT"] = 0xA5
    };

    public static bool TryParse(string? value, out int virtualKey)
    {
        virtualKey = 0;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim().ToUpperInvariant();

        if (NamedKeys.TryGetValue(normalized, out var named))
        {
            virtualKey = named;
            return true;
        }

        if (normalized.StartsWith('F')
            && normalized.Length >= 2
            && int.TryParse(normalized[1..], out var functionNumber)
            && functionNumber is >= 1 and <= 24)
        {
            virtualKey = 0x70 + (functionNumber - 1);
            return true;
        }

        if (normalized.Length == 1)
        {
            var character = normalized[0];
            if (character is >= 'A' and <= 'Z')
            {
                virtualKey = character;
                return true;
            }

            if (character is >= '0' and <= '9')
            {
                virtualKey = character;
                return true;
            }
        }

        return false;
    }
}
