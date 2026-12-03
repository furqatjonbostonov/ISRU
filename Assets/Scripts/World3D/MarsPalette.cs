using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Single source of truth for the Mars Outpost Art Bible.
    /// Style: Warm stylized Mars sci-fi with high readability for ages 7-12.
    /// </summary>
    public static class MarsPalette
    {
        // Terrain & Sky
        public static readonly Color TerrainBasin = Hex("#C66941");
        public static readonly Color TerrainDune = Hex("#B25432");
        public static readonly Color TerrainRim = Hex("#7E3622");
        public static readonly Color TerrainBasalt = Hex("#522E2B");
        public static readonly Color SkyDayHorizon = Hex("#E5956B");
        public static readonly Color SkyDayTop = Hex("#8E5348");
        public static readonly Color SkyNightHorizon = Hex("#2A1D2B");
        public static readonly Color SkyNightTop = Hex("#0D1224");
        public static readonly Color StormFog = Hex("#C9653B");

        // Lighting
        public static readonly Color SunDay = Hex("#FFF4E4");
        public static readonly Color SunSunset = Hex("#FF8E53");
        public static readonly Color SunNight = Hex("#6C84B8");
        public static readonly Color AmbientSkyDay = Hex("#7A5950");
        public static readonly Color AmbientEquatorDay = Hex("#5B3429");
        public static readonly Color AmbientGroundDay = Hex("#24110D");

        // Hardware & Modules
        public static readonly Color MetalCeramic = Hex("#EDF2F7");
        public static readonly Color MetalDark = Hex("#2D3748");
        public static readonly Color AccentOrange = Hex("#FF7A2F");
        public static readonly Color SolarBlue = Hex("#1A3B6E");
        public static readonly Color IceCrystal = Hex("#7CE8FF");

        // Gameplay Indicators & UI
        public static readonly Color PowerGold = Hex("#FFC83D");
        public static readonly Color LifeGreen = Hex("#30D974");
        public static readonly Color PlantWilted = Hex("#9E7B2E");
        public static readonly Color ShieldCyan = Hex("#36D6FF");
        public static readonly Color SciencePurple = Hex("#A970FF");
        public static readonly Color DangerRed = Hex("#FF4757");
        public static readonly Color WarningAmber = Hex("#FFA502");

        // UI Panels
        public static readonly Color PanelBg = new Color(0.055f, 0.085f, 0.155f, 0.96f);
        public static readonly Color CardBg = new Color(0.11f, 0.165f, 0.27f, 0.98f);
        public static readonly Color TextLight = Hex("#FFFFFF");
        public static readonly Color TextMuted = Hex("#C6D5EB");

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return Color.white;
        }
    }
}
