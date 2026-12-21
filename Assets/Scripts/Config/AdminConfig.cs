using System;
using System.IO;
using Battleship.Core;
using UnityEngine;

namespace Battleship.Config
{
    public enum HullStyle
    {
        ModernWarship = 0,
        ClassicBattleship = 1,
        Submarine = 2,
        SciFiStealth = 3,
        PirateGalleon = 4,
        CustomVoxel = 5
    }

    public enum BowShape
    {
        Pointed = 0,
        Rounded = 1,
        Flat = 2
    }

    [Serializable]
    public class ColorDTO
    {
        public float r, g, b, a = 1f;

        public ColorDTO() { }
        public ColorDTO(Color c) { r = c.r; g = c.g; b = c.b; a = c.a; }
        public Color ToColor() => new Color(r, g, b, a <= 0f ? 1f : a);
        public static ColorDTO FromHex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out var c))
                return new ColorDTO(c);
            return new ColorDTO(Color.gray);
        }
    }

    /// <summary>
    /// Visual-only customization for the 3D/2D scene environment.
    /// Does not affect 10x10 board coordinates or game rules.
    /// </summary>
    [Serializable]
    public class SceneThemeConfig
    {
        public string ThemeName = "Deep Ocean";
        public ColorDTO WaterColor = ColorDTO.FromHex("#11527A");
        public ColorDTO WaterDeepColor = ColorDTO.FromHex("#0A2E47");
        public ColorDTO SkyColor = ColorDTO.FromHex("#1C3B57");
        public ColorDTO FogColor = ColorDTO.FromHex("#16324A");
        public ColorDTO BoardFrameColor = ColorDTO.FromHex("#1E2D3B");
        public ColorDTO GridLineColor = ColorDTO.FromHex("#38B6FF");

        public float SunIntensity = 1.2f;
        public float SunAngleX = 48f;
        public float SunAngleY = -32f;
        public float WaveSpeed = 1.1f;
        public float WaveHeight = 0.12f;

        public bool ShowIslands = true;
        public bool ShowBuoys = true;
        public bool ShowLighthouse = true;
        public bool ShowClouds = true;
        public int PropSeed = 42;

        public static SceneThemeConfig CreatePreset(string presetName)
        {
            switch (presetName)
            {
                case "Golden Sunset":
                    return new SceneThemeConfig
                    {
                        ThemeName = "Golden Sunset",
                        WaterColor = ColorDTO.FromHex("#1E4B63"),
                        WaterDeepColor = ColorDTO.FromHex("#16253B"),
                        SkyColor = ColorDTO.FromHex("#D97A43"),
                        FogColor = ColorDTO.FromHex("#8C4B3B"),
                        BoardFrameColor = ColorDTO.FromHex("#2E2326"),
                        GridLineColor = ColorDTO.FromHex("#FFB35C"),
                        SunIntensity = 1.35f,
                        SunAngleX = 22f,
                        SunAngleY = -60f,
                        WaveSpeed = 0.9f,
                        WaveHeight = 0.14f,
                        ShowIslands = true,
                        ShowBuoys = true,
                        ShowLighthouse = true,
                        ShowClouds = true,
                        PropSeed = 108
                    };
                case "Arctic Storm":
                    return new SceneThemeConfig
                    {
                        ThemeName = "Arctic Storm",
                        WaterColor = ColorDTO.FromHex("#244454"),
                        WaterDeepColor = ColorDTO.FromHex("#13252E"),
                        SkyColor = ColorDTO.FromHex("#6B8291"),
                        FogColor = ColorDTO.FromHex("#5C7280"),
                        BoardFrameColor = ColorDTO.FromHex("#2B3840"),
                        GridLineColor = ColorDTO.FromHex("#A5F3FC"),
                        SunIntensity = 0.85f,
                        SunAngleX = 35f,
                        SunAngleY = 25f,
                        WaveSpeed = 1.8f,
                        WaveHeight = 0.22f,
                        ShowIslands = true,
                        ShowBuoys = true,
                        ShowLighthouse = false,
                        ShowClouds = true,
                        PropSeed = 77
                    };
                case "Night Radar":
                    return new SceneThemeConfig
                    {
                        ThemeName = "Night Radar",
                        WaterColor = ColorDTO.FromHex("#071D26"),
                        WaterDeepColor = ColorDTO.FromHex("#030D12"),
                        SkyColor = ColorDTO.FromHex("#050F17"),
                        FogColor = ColorDTO.FromHex("#06141C"),
                        BoardFrameColor = ColorDTO.FromHex("#0A1F24"),
                        GridLineColor = ColorDTO.FromHex("#00FF9D"),
                        SunIntensity = 0.55f,
                        SunAngleX = 62f,
                        SunAngleY = 15f,
                        WaveSpeed = 0.65f,
                        WaveHeight = 0.08f,
                        ShowIslands = false,
                        ShowBuoys = true,
                        ShowLighthouse = true,
                        ShowClouds = false,
                        PropSeed = 19
                    };
                case "Tropical Reef":
                    return new SceneThemeConfig
                    {
                        ThemeName = "Tropical Reef",
                        WaterColor = ColorDTO.FromHex("#0E9AA7"),
                        WaterDeepColor = ColorDTO.FromHex("#0B6E7D"),
                        SkyColor = ColorDTO.FromHex("#63C5DA"),
                        FogColor = ColorDTO.FromHex("#4AA8BE"),
                        BoardFrameColor = ColorDTO.FromHex("#1C3B47"),
                        GridLineColor = ColorDTO.FromHex("#E0FBFC"),
                        SunIntensity = 1.45f,
                        SunAngleX = 65f,
                        SunAngleY = -20f,
                        WaveSpeed = 1.0f,
                        WaveHeight = 0.10f,
                        ShowIslands = true,
                        ShowBuoys = true,
                        ShowLighthouse = true,
                        ShowClouds = true,
                        PropSeed = 202
                    };
                case "Deep Ocean":
                default:
                    return new SceneThemeConfig();
            }
        }
    }

    /// <summary>
    /// Visual-only ship shape customization.
    /// Grid length is strictly read from BattleshipRules.GetShipLength(ShipType) and CANNOT be altered.
    /// </summary>
    [Serializable]
    public class ShipVisualConfig
    {
        public ShipType ShipType;
        public HullStyle HullStyle = HullStyle.ModernWarship;
        public BowShape BowShape = BowShape.Pointed;

        public ColorDTO HullColor = ColorDTO.FromHex("#546473");
        public ColorDTO DeckColor = ColorDTO.FromHex("#3A4652");
        public ColorDTO AccentColor = ColorDTO.FromHex("#E67E22");

        public float HullWidthScale = 0.76f;   // Clamped 0.50..0.90 so ships stay inside their cells
        public float HullHeightScale = 1.0f;   // Clamped 0.50..1.80
        public float BridgeHeight = 1.0f;      // Clamped 0.20..2.20
        public int TurretCount = 2;            // Clamped 0..4
        public bool HasRadarMast = true;
        public bool HasFunnel = true;

        // CustomVoxel mode: height level (1..4) for each segment along the ship's FIXED international length
        public int[] VoxelSegmentHeights;

        public void EnsureValidForRules()
        {
            int fixedLength = BattleshipRules.GetShipLength(ShipType);
            HullWidthScale = Mathf.Clamp(HullWidthScale, 0.50f, 0.90f);
            HullHeightScale = Mathf.Clamp(HullHeightScale, 0.50f, 1.80f);
            BridgeHeight = Mathf.Clamp(BridgeHeight, 0.20f, 2.20f);
            TurretCount = Mathf.Clamp(TurretCount, 0, 4);

            if (VoxelSegmentHeights == null || VoxelSegmentHeights.Length != fixedLength)
            {
                VoxelSegmentHeights = new int[fixedLength];
                for (int i = 0; i < fixedLength; i++)
                {
                    VoxelSegmentHeights[i] = (i == fixedLength / 2) ? 3 : 2;
                }
            }
            else
            {
                for (int i = 0; i < fixedLength; i++)
                {
                    VoxelSegmentHeights[i] = Mathf.Clamp(VoxelSegmentHeights[i], 1, 4);
                }
            }
        }

        public static ShipVisualConfig CreateDefault(ShipType type)
        {
            ShipVisualConfig cfg;
            switch (type)
            {
                case ShipType.Carrier:
                    cfg = new ShipVisualConfig
                    {
                        ShipType = type,
                        HullStyle = HullStyle.ModernWarship,
                        BowShape = BowShape.Flat,
                        HullColor = ColorDTO.FromHex("#4B5B6B"),
                        DeckColor = ColorDTO.FromHex("#2E3740"),
                        AccentColor = ColorDTO.FromHex("#F1C40F"),
                        HullWidthScale = 0.86f,
                        HullHeightScale = 1.15f,
                        BridgeHeight = 1.25f,
                        TurretCount = 0,
                        HasRadarMast = true,
                        HasFunnel = false,
                        VoxelSegmentHeights = new[] { 2, 2, 4, 2, 2 }
                    };
                    break;
                case ShipType.Battleship:
                    cfg = new ShipVisualConfig
                    {
                        ShipType = type,
                        HullStyle = HullStyle.ClassicBattleship,
                        BowShape = BowShape.Pointed,
                        HullColor = ColorDTO.FromHex("#5C6B78"),
                        DeckColor = ColorDTO.FromHex("#7B6348"),
                        AccentColor = ColorDTO.FromHex("#E74C3C"),
                        HullWidthScale = 0.80f,
                        HullHeightScale = 1.10f,
                        BridgeHeight = 1.40f,
                        TurretCount = 3,
                        HasRadarMast = true,
                        HasFunnel = true,
                        VoxelSegmentHeights = new[] { 2, 3, 4, 2 }
                    };
                    break;
                case ShipType.Cruiser:
                    cfg = new ShipVisualConfig
                    {
                        ShipType = type,
                        HullStyle = HullStyle.ModernWarship,
                        BowShape = BowShape.Pointed,
                        HullColor = ColorDTO.FromHex("#607385"),
                        DeckColor = ColorDTO.FromHex("#3B4A59"),
                        AccentColor = ColorDTO.FromHex("#3498DB"),
                        HullWidthScale = 0.72f,
                        HullHeightScale = 1.0f,
                        BridgeHeight = 1.15f,
                        TurretCount = 2,
                        HasRadarMast = true,
                        HasFunnel = true,
                        VoxelSegmentHeights = new[] { 2, 3, 2 }
                    };
                    break;
                case ShipType.Submarine:
                    cfg = new ShipVisualConfig
                    {
                        ShipType = type,
                        HullStyle = HullStyle.Submarine,
                        BowShape = BowShape.Rounded,
                        HullColor = ColorDTO.FromHex("#2C3E50"),
                        DeckColor = ColorDTO.FromHex("#1F2C38"),
                        AccentColor = ColorDTO.FromHex("#1ABC9C"),
                        HullWidthScale = 0.64f,
                        HullHeightScale = 0.85f,
                        BridgeHeight = 1.10f,
                        TurretCount = 0,
                        HasRadarMast = true,
                        HasFunnel = false,
                        VoxelSegmentHeights = new[] { 1, 3, 1 }
                    };
                    break;
                case ShipType.Destroyer:
                default:
                    cfg = new ShipVisualConfig
                    {
                        ShipType = type,
                        HullStyle = HullStyle.SciFiStealth,
                        BowShape = BowShape.Pointed,
                        HullColor = ColorDTO.FromHex("#6C7A89"),
                        DeckColor = ColorDTO.FromHex("#45505B"),
                        AccentColor = ColorDTO.FromHex("#E67E22"),
                        HullWidthScale = 0.68f,
                        HullHeightScale = 0.90f,
                        BridgeHeight = 0.95f,
                        TurretCount = 1,
                        HasRadarMast = true,
                        HasFunnel = true,
                        VoxelSegmentHeights = new[] { 2, 3 }
                    };
                    break;
            }
            cfg.EnsureValidForRules();
            return cfg;
        }
    }

    [Serializable]
    public class AdminConfigData
    {
        public string AdminPin = "1234";
        public SceneThemeConfig SceneTheme = SceneThemeConfig.CreatePreset("Deep Ocean");
        public ShipVisualConfig[] ShipVisuals;

        public static AdminConfigData CreateDefault()
        {
            var data = new AdminConfigData
            {
                AdminPin = "1234",
                SceneTheme = SceneThemeConfig.CreatePreset("Deep Ocean"),
                ShipVisuals = new ShipVisualConfig[BattleshipRules.StandardFleet.Length]
            };

            for (int i = 0; i < BattleshipRules.StandardFleet.Length; i++)
            {
                data.ShipVisuals[i] = ShipVisualConfig.CreateDefault(BattleshipRules.StandardFleet[i]);
            }
            return data;
        }

        public void EnsureValid()
        {
            if (SceneTheme == null)
                SceneTheme = SceneThemeConfig.CreatePreset("Deep Ocean");

            if (ShipVisuals == null || ShipVisuals.Length != BattleshipRules.StandardFleet.Length)
            {
                ShipVisuals = new ShipVisualConfig[BattleshipRules.StandardFleet.Length];
                for (int i = 0; i < BattleshipRules.StandardFleet.Length; i++)
                    ShipVisuals[i] = ShipVisualConfig.CreateDefault(BattleshipRules.StandardFleet[i]);
            }
            else
            {
                for (int i = 0; i < BattleshipRules.StandardFleet.Length; i++)
                {
                    if (ShipVisuals[i] == null)
                        ShipVisuals[i] = ShipVisualConfig.CreateDefault(BattleshipRules.StandardFleet[i]);
                    ShipVisuals[i].ShipType = BattleshipRules.StandardFleet[i];
                    ShipVisuals[i].EnsureValidForRules();
                }
            }
        }

        public ShipVisualConfig GetShipVisual(ShipType type)
        {
            EnsureValid();
            int idx = (int)type;
            if (idx >= 0 && idx < ShipVisuals.Length)
                return ShipVisuals[idx];
            return ShipVisuals[0];
        }
    }

    public static class AdminConfigStorage
    {
        public static string FilePath
        {
            get
            {
                string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(baseDir))
                    baseDir = Application.persistentDataPath;
                string folder = Path.Combine(baseDir, "Battleship3D");
                if (!Directory.Exists(folder))
                    Directory.CreateDirectory(folder);
                return Path.Combine(folder, "battleship_admin_config.json");
            }
        }

        public static DateTime GetLastWriteTimeUtc()
        {
            try
            {
                if (File.Exists(FilePath))
                    return File.GetLastWriteTimeUtc(FilePath);
            }
            catch { }
            return DateTime.MinValue;
        }

        public static AdminConfigData Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    var data = JsonUtility.FromJson<AdminConfigData>(json);
                    if (data != null)
                    {
                        data.EnsureValid();
                        return data;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AdminConfig] Failed to load config, using defaults: {ex.Message}");
            }
            return AdminConfigData.CreateDefault();
        }

        public static void Save(AdminConfigData data)
        {
            try
            {
                data.EnsureValid();
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AdminConfig] Failed to save config: {ex.Message}");
            }
        }

        public static string SerializeCompact(AdminConfigData data)
        {
            data.EnsureValid();
            return JsonUtility.ToJson(data, false);
        }

        public static AdminConfigData Deserialize(string json)
        {
            var data = JsonUtility.FromJson<AdminConfigData>(json);
            if (data == null) return AdminConfigData.CreateDefault();
            data.EnsureValid();
            return data;
        }
    }
}
