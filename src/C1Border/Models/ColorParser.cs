using System;
using System.Collections.Generic;
using System.Globalization;

namespace C1Border.Models
{
    public struct RgbColor : IEquatable<RgbColor>
    {
        public byte R { get; }
        public byte G { get; }
        public byte B { get; }

        public RgbColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public string ToHex()
        {
            return $"#{R:X2}{G:X2}{B:X2}";
        }

        public bool Equals(RgbColor other)
        {
            return R == other.R && G == other.G && B == other.B;
        }

        public override bool Equals(object obj)
        {
            return obj is RgbColor other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (R << 16) | (G << 8) | B;
        }

        public override string ToString()
        {
            return ToHex();
        }
    }

    public static class ColorParser
    {
        private static readonly Dictionary<string, RgbColor> Presets = new Dictionary<string, RgbColor>(StringComparer.OrdinalIgnoreCase)
        {
            [SettingsKeys.ColorWhite] = new RgbColor(255, 255, 255),
            [SettingsKeys.ColorWarmWhite] = new RgbColor(248, 246, 240),
            [SettingsKeys.ColorOffWhite] = new RgbColor(242, 242, 242),
            [SettingsKeys.ColorLightGray] = new RgbColor(217, 217, 217),
            [SettingsKeys.ColorDarkGray] = new RgbColor(38, 38, 38),
            [SettingsKeys.ColorBlack] = new RgbColor(0, 0, 0)
        };

        public static bool TryParseHex(string input, out RgbColor color)
        {
            color = default(RgbColor);
            if (string.IsNullOrWhiteSpace(input))
                return false;

            var trimmed = input.Trim();
            if (trimmed.StartsWith("#", StringComparison.Ordinal))
                trimmed = trimmed.Substring(1);

            if (trimmed.Length == 3)
            {
                if (!TryParseHexNibble(trimmed[0], out byte r) ||
                    !TryParseHexNibble(trimmed[1], out byte g) ||
                    !TryParseHexNibble(trimmed[2], out byte b))
                {
                    return false;
                }

                color = new RgbColor((byte)(r * 17), (byte)(g * 17), (byte)(b * 17));
                return true;
            }

            if (trimmed.Length == 6)
            {
                if (byte.TryParse(trimmed.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r) &&
                    byte.TryParse(trimmed.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g) &&
                    byte.TryParse(trimmed.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
                {
                    color = new RgbColor(r, g, b);
                    return true;
                }
            }

            return false;
        }

        public static bool TryResolveColor(string presetId, string customHex, out RgbColor color, out string error)
        {
            if (string.Equals(presetId, SettingsKeys.ColorCustom, StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseHex(customHex, out color))
                {
                    error = null;
                    return true;
                }

                error = "Enter a valid hex color (e.g. #FFFFFF or #1A1A1A).";
                return false;
            }

            if (!string.IsNullOrEmpty(presetId) && Presets.TryGetValue(presetId, out color))
            {
                error = null;
                return true;
            }

            // Fallback to white if preset is somehow missing
            color = new RgbColor(255, 255, 255);
            error = null;
            return true;
        }

        private static bool TryParseHexNibble(char c, out byte value)
        {
            if (c >= '0' && c <= '9')
            {
                value = (byte)(c - '0');
                return true;
            }
            if (c >= 'a' && c <= 'f')
            {
                value = (byte)(c - 'a' + 10);
                return true;
            }
            if (c >= 'A' && c <= 'F')
            {
                value = (byte)(c - 'A' + 10);
                return true;
            }

            value = 0;
            return false;
        }
    }
}
