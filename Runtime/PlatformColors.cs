using System;
using UnityEngine;

namespace RiseOn.Platform {
    /// <summary>The device's semantic colors, shared by all player-facing pack UI.</summary>
    public readonly struct PlatformColors : IEquatable<PlatformColors> {
        private readonly int[] values;
        public Color SurfaceContainerHigh => Decode(values[0]);
        public Color OnSurface => Decode(values[1]);
        public Color OnSurfaceVariant => Decode(values[2]);
        public Color Primary => Decode(values[3]);
        public Color OnPrimary => Decode(values[4]);
        public Color SecondaryContainer => Decode(values[5]);
        public Color OnSecondaryContainer => Decode(values[6]);
        public Color Error => Decode(values[7]);
        public Color OnError => Decode(values[8]);
        public Color OutlineVariant => Decode(values[9]);
        public Color Scrim => Decode(values[10]);

        internal PlatformColors(int[] values) { this.values = values; }
        internal int[] ToArray() => (int[]) values.Clone();

        /// <summary>AOSP defaults for Android, or the existing iOS pack palette.</summary>
        public static PlatformColors Default(bool isIOS, bool isDark) {
            if (!isIOS) return new PlatformColors(isDark ? androidDark : androidLight);
            return new PlatformColors(isDark ? iosDark : iosLight);
        }

        public bool Equals(PlatformColors other) {
            if (ReferenceEquals(values, other.values)) return true;
            if (values == null || other.values == null) return false;
            for (var i = 0; i < values.Length; i++) if (values[i] != other.values[i]) return false;
            return true;
        }
        public override bool Equals(object other) => other is PlatformColors colors && Equals(colors);
        public override int GetHashCode() {
            var hash = 17;
            if (values != null) foreach (var color in values) hash = unchecked(hash * 31 + color);
            return hash;
        }
        private static Color Decode(int argb) => new Color32((byte) (argb >> 16), (byte) (argb >> 8), (byte) argb, (byte) (argb >> 24));

        // AOSP frameworks/base a38d32bb09756370c5c28d210a051415e85e0be2, core/res/res/values/colors.xml.
        private static readonly int[] androidLight = { unchecked((int) 0xFFE9E7EC), unchecked((int) 0xFF1B1B1F), unchecked((int) 0xFF44474F), unchecked((int) 0xFF445E91), unchecked((int) 0xFFFFFFFF), unchecked((int) 0xFFDBE2F9), unchecked((int) 0xFF141B2C), unchecked((int) 0xFFC00003), unchecked((int) 0xFFFFFFFF), unchecked((int) 0xFFC4C7C5), unchecked((int) 0xFF000000) };
        private static readonly int[] androidDark = { unchecked((int) 0xFF292A2D), unchecked((int) 0xFFE3E2E6), unchecked((int) 0xFFC4C6D0), unchecked((int) 0xFFADC6FF), unchecked((int) 0xFF102F60), unchecked((int) 0xFF3F4759), unchecked((int) 0xFFDBE2F9), unchecked((int) 0xFFFFB4A8), unchecked((int) 0xFF690001), unchecked((int) 0xFF444746), unchecked((int) 0xFF000000) };
        private static readonly int[] iosLight = { unchecked((int) 0xFFF7F7FA), unchecked((int) 0xFF000000), unchecked((int) 0xFF6F6F71), unchecked((int) 0xFF0079E1), unchecked((int) 0xFFFFFFFF), unchecked((int) 0xFFE8E8EB), unchecked((int) 0xFF000000), unchecked((int) 0xFFFF383C), unchecked((int) 0xFFFFFFFF), unchecked((int) 0xFFDADADC), unchecked((int) 0xFF000000) };
        private static readonly int[] iosDark = { unchecked((int) 0xFF1F1F21), unchecked((int) 0xFFFFFFFF), unchecked((int) 0xFFA5A5A8), unchecked((int) 0xFF29B4FF), unchecked((int) 0xFFFFFFFF), unchecked((int) 0xFF313134), unchecked((int) 0xFFFFFFFF), unchecked((int) 0xFFFF4245), unchecked((int) 0xFFFFFFFF), unchecked((int) 0xFF3A3A3E), unchecked((int) 0xFF000000) };
    }
}