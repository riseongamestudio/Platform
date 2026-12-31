using UnityEditor;
using UnityEngine;

namespace RiseOn.Platform.Platforms.Editor {
    /// <summary>The system a stand-in looks like and its colors: the active build target's, in the Editor's theme. Targets other than Android look like iOS.</summary>
    public readonly struct PlatformLook {
        public bool IsIOS { get; }
        public bool IsDark { get; }

        internal static PlatformLook Current => new(EditorUserBuildSettings.activeBuildTarget is not BuildTarget.Android, EditorGUIUtility.isProSkin);

        internal PlatformLook(bool isIOS, bool isDark) {
            IsIOS  = isIOS;
            IsDark = isDark;
        }

        /// <summary>Behind a page that hides the game.</summary>
        public Color Page => IsIOS ? Pick(0xFFFFFF, 0x1C1C1E) : Pick(0xFFFFFF, 0x131314);
        /// <summary>A card that iOS draws as glass; measured on iOS 26 over a bright picture. Android has no glass.</summary>
        public Color Card => !IsIOS ? Page : IsDark ? Clear(.1f, .7f, .5f) : Clear(1, .62f, .5f);
        public Color Ink => IsIOS ? Pick(0x000000, 0xFFFFFF) : Pick(0x1F1F1F, 0xE3E3E3);
        public Color Muted => !IsIOS ? Pick(0x444746, 0xC4C7C5) : Veil(.6f, .55f);
        public Color Rule => !IsIOS ? Pick(0xC4C7C5, 0x444746) : Veil(.12f, .1f);
        /// <summary>Links and main buttons. On Android it is Google Play's, measured on its 2026 pages.</summary>
        public Color Accent => IsIOS ? Pick(0x0079E1, 0x29B4FF) : Pick(0x0B57D0, 0xA8C7FA);
        /// <summary>Links and buttons of Play Games' own pages, which kept the older green.</summary>
        public Color PlayGames => Pick(0x01875F, 0x00A173);
        /// <summary>A choice that deletes or loses something.</summary>
        public Color Warning => IsIOS ? Pick(0xFF383C, 0xFF4245) : Pick(0xB3261E, 0xF2B8B5);
        public Color OnAccent => IsIOS ? Color.white : Pick(0xFFFFFF, 0x062E6F);
        /// <summary>A button of no special weight.</summary>
        public Color Button => Veil(.08f, .06f);

        /// <summary>A see-through gray that looks as on a device, which mixes colors in gamma space, also in a project in linear space.</summary>
        /// <param name="shade">0 for black, 1 for white.</param>
        /// <param name="behind">The shade it mostly lies on.</param>
        public static Color Clear(float shade, float alpha, float behind) {
            if (QualitySettings.activeColorSpace is ColorSpace.Linear) {
                var under = Mathf.GammaToLinearSpace(behind);
                alpha = (Mathf.GammaToLinearSpace(Mathf.Lerp(behind, shade, alpha)) - under) / (Mathf.GammaToLinearSpace(shade) - under);
            }
            return new Color(shade, shade, shade, alpha);
        }

        // White over a dark surface, or black over a light one.
        private Color Veil(float white, float black) => IsDark ? Clear(1, white, .12f) : Clear(0, black, 1);

        private Color Pick(int light, int dark) {
            var hex = IsDark ? dark : light;
            return new Color32((byte) (hex >> 16), (byte) (hex >> 8), (byte) hex, 255);
        }
    }
}