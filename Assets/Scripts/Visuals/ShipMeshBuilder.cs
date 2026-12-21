using Battleship.Config;
using Battleship.Core;
using UnityEngine;

namespace Battleship.Visuals
{
    public class ShipBobber : MonoBehaviour
    {
        public float BaseY;
        public float Amplitude = 0.045f;
        public float Frequency = 1.6f;
        public float RollDegrees = 1.8f;
        public bool Is2DMode;
        public bool IsSunk;

        private float _phase;
        private Quaternion _baseRot;

        private void Start()
        {
            _phase = Random.Range(0f, Mathf.PI * 2f);
            _baseRot = transform.localRotation;
        }

        public void SetBaseRotation(Quaternion rot)
        {
            _baseRot = rot;
            transform.localRotation = rot;
        }

        private void Update()
        {
            if (Is2DMode)
            {
                var p = transform.localPosition;
                p.y = BaseY;
                transform.localPosition = p;
                transform.localRotation = _baseRot;
                return;
            }

            if (IsSunk)
            {
                var p = transform.localPosition;
                p.y = Mathf.Lerp(p.y, BaseY - 0.22f, Time.deltaTime * 2f);
                transform.localPosition = p;
                transform.localRotation = Quaternion.Slerp(
                    transform.localRotation,
                    _baseRot * Quaternion.Euler(0f, 0f, 12f),
                    Time.deltaTime * 1.5f);
                return;
            }

            float t = Time.time * Frequency + _phase;
            var pos = transform.localPosition;
            pos.y = BaseY + Mathf.Sin(t) * Amplitude;
            transform.localPosition = pos;

            float roll = Mathf.Sin(t * 0.85f) * RollDegrees;
            float pitch = Mathf.Cos(t * 0.65f) * (RollDegrees * 0.5f);
            transform.localRotation = _baseRot * Quaternion.Euler(pitch, 0f, roll);
        }
    }

    /// <summary>
    /// Procedurally constructs 3D ship models and matching 2D top-down tactical silhouettes
    /// from Admin's ShipVisualConfig while strictly honoring BattleshipRules.GetShipLength().
    /// </summary>
    public static class ShipMeshBuilder
    {
        private static Material MakeMat(Color color, float metallic = 0.2f, float glossiness = 0.45f, bool ghost = false, bool unlit = false)
        {
            if (ghost) return MaterialFactory.CreateTransparent(color);
            if (unlit) return MaterialFactory.CreateUnlit(color);
            return MaterialFactory.CreateLit(color, 0.36f);
        }

        public static GameObject BuildShipObject(
            ShipVisualConfig config,
            Transform parent,
            bool isGhost = false,
            bool ghostValid = true,
            bool isSunk = false,
            bool is2DMode = false)
        {
            config.EnsureValidForRules();
            int length = BattleshipRules.GetShipLength(config.ShipType);

            var root = new GameObject($"Ship_{config.ShipType}");
            root.transform.SetParent(parent, false);

            var model3D = new GameObject("Model3D");
            model3D.transform.SetParent(root.transform, false);

            var model2D = new GameObject("Model2D");
            model2D.transform.SetParent(root.transform, false);

            Color hullCol = config.HullColor.ToColor();
            Color deckCol = config.DeckColor.ToColor();
            Color accentCol = config.AccentColor.ToColor();

            if (isSunk)
            {
                hullCol = Color.Lerp(hullCol, new Color(0.14f, 0.12f, 0.12f), 0.75f);
                deckCol = Color.Lerp(deckCol, new Color(0.08f, 0.08f, 0.08f), 0.8f);
                accentCol = new Color(0.85f, 0.22f, 0.12f);
            }
            else if (isGhost)
            {
                Color tint = ghostValid ? new Color(0.2f, 0.95f, 0.45f, 0.52f) : new Color(0.95f, 0.22f, 0.22f, 0.52f);
                hullCol = tint;
                deckCol = tint;
                accentCol = tint;
            }

            var hullMat = MakeMat(hullCol, 0.35f, 0.5f, isGhost);
            var deckMat = MakeMat(deckCol, 0.15f, 0.3f, isGhost);
            var accentMat = MakeMat(accentCol, 0.4f, 0.65f, isGhost);
            var darkMat = MakeMat(isGhost ? hullCol : new Color(0.12f, 0.14f, 0.18f), 0.5f, 0.6f, isGhost);

            float totalLen = length - 0.14f;
            float width = config.HullWidthScale;
            float hullH = 0.28f * config.HullHeightScale;

            // --- Build 3D Geometry according to Admin HullStyle ---
            if (config.HullStyle == HullStyle.CustomVoxel)
            {
                BuildCustomVoxelHull(model3D.transform, config, length, width, hullMat, deckMat, accentMat);
            }
            else if (config.HullStyle == HullStyle.Submarine)
            {
                BuildSubmarineHull(model3D.transform, config, totalLen, width, hullH, hullMat, deckMat, accentMat, darkMat);
            }
            else if (config.HullStyle == HullStyle.PirateGalleon)
            {
                BuildPirateGalleonHull(model3D.transform, config, totalLen, width, hullH, hullMat, deckMat, accentMat);
            }
            else if (config.HullStyle == HullStyle.SciFiStealth)
            {
                BuildStealthHull(model3D.transform, config, totalLen, width, hullH, hullMat, deckMat, accentMat, darkMat);
            }
            else
            {
                BuildWarshipHull(model3D.transform, config, totalLen, width, hullH, hullMat, deckMat, accentMat, darkMat);
            }

            // --- Build Crisp 2D Tactical Overlay ---
            Build2DOverlay(model2D.transform, config, totalLen, width, hullCol, accentCol, isGhost);

            model2D.SetActive(is2DMode);
            model3D.SetActive(!is2DMode);

            // Disable colliders on ship visuals so board cell raycasts always pass through cleanly
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                Object.Destroy(col);
            }

            return root;
        }

        public static void SetShipViewMode(GameObject shipRoot, bool is2DMode)
        {
            if (shipRoot == null) return;
            var m3 = shipRoot.transform.Find("Model3D");
            var m2 = shipRoot.transform.Find("Model2D");
            if (m3 != null) m3.gameObject.SetActive(!is2DMode);
            if (m2 != null) m2.gameObject.SetActive(is2DMode);

            var bobber = shipRoot.GetComponent<ShipBobber>();
            if (bobber != null) bobber.Is2DMode = is2DMode;
        }

        private static GameObject CreatePart(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
            return go;
        }

        private static void BuildWarshipHull(
            Transform parent, ShipVisualConfig cfg, float totalLen, float width, float hullH,
            Material hullMat, Material deckMat, Material accentMat, Material darkMat)
        {
            float mainLen = cfg.BowShape == BowShape.Flat ? totalLen : totalLen * 0.78f;
            float bowOffset = cfg.BowShape == BowShape.Flat ? 0f : -totalLen * 0.08f;

            // Main hull body
            CreatePart(PrimitiveType.Cube, parent, new Vector3(bowOffset, hullH * 0.5f, 0f), new Vector3(mainLen, hullH, width), hullMat);

            // Deck plate
            CreatePart(PrimitiveType.Cube, parent, new Vector3(bowOffset, hullH + 0.025f, 0f), new Vector3(mainLen * 0.96f, 0.05f, width * 0.90f), deckMat);

            // Bow nose
            if (cfg.BowShape == BowShape.Pointed)
            {
                float bowX = bowOffset + mainLen * 0.5f + totalLen * 0.06f;
                CreatePart(PrimitiveType.Cube, parent, new Vector3(bowX, hullH * 0.5f, 0f),
                    new Vector3(width * 0.68f, hullH * 0.96f, width * 0.68f), hullMat, new Vector3(0f, 45f, 0f));
            }
            else if (cfg.BowShape == BowShape.Rounded)
            {
                float bowX = bowOffset + mainLen * 0.5f;
                CreatePart(PrimitiveType.Cylinder, parent, new Vector3(bowX, hullH * 0.5f, 0f),
                    new Vector3(width, hullH * 0.5f, width), hullMat);
            }

            // Carrier runway markings if Carrier
            if (cfg.ShipType == ShipType.Carrier)
            {
                CreatePart(PrimitiveType.Cube, parent, new Vector3(0f, hullH + 0.055f, 0f),
                    new Vector3(totalLen * 0.88f, 0.015f, 0.06f), accentMat);
                // Side island bridge
                float bh = 0.34f * cfg.BridgeHeight;
                CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.08f, hullH + bh * 0.5f, width * 0.32f),
                    new Vector3(totalLen * 0.22f, bh, width * 0.26f), hullMat);
                if (cfg.HasRadarMast)
                {
                    CreatePart(PrimitiveType.Cylinder, parent, new Vector3(-totalLen * 0.08f, hullH + bh + 0.18f, width * 0.32f),
                        new Vector3(0.05f, 0.18f, 0.05f), darkMat);
                    CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.08f, hullH + bh + 0.32f, width * 0.32f),
                        new Vector3(0.06f, 0.04f, 0.28f), accentMat);
                }
            }
            else
            {
                // Central superstructure / bridge
                float bh = 0.28f * cfg.BridgeHeight;
                float bridgeLen = Mathf.Min(totalLen * 0.32f, 1.05f);
                CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.05f, hullH + bh * 0.5f, 0f),
                    new Vector3(bridgeLen, bh, width * 0.62f), hullMat);
                CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.02f, hullH + bh + 0.08f, 0f),
                    new Vector3(bridgeLen * 0.55f, 0.16f, width * 0.45f), accentMat);

                if (cfg.HasFunnel)
                {
                    CreatePart(PrimitiveType.Cylinder, parent, new Vector3(-totalLen * 0.22f, hullH + bh * 0.7f, 0f),
                        new Vector3(width * 0.22f, bh * 0.55f, width * 0.22f), darkMat);
                }

                if (cfg.HasRadarMast)
                {
                    float mastY = hullH + bh + 0.28f;
                    CreatePart(PrimitiveType.Cylinder, parent, new Vector3(-totalLen * 0.02f, mastY, 0f),
                        new Vector3(0.04f, 0.20f, 0.04f), darkMat);
                    CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.02f, mastY + 0.16f, 0f),
                        new Vector3(0.05f, 0.04f, width * 0.45f), accentMat);
                }
            }

            // Turrets
            BuildTurrets(parent, cfg.TurretCount, totalLen, hullH + 0.08f, width, darkMat, accentMat);
        }

        private static void BuildSubmarineHull(
            Transform parent, ShipVisualConfig cfg, float totalLen, float width, float hullH,
            Material hullMat, Material deckMat, Material accentMat, Material darkMat)
        {
            // Rounded cigar hull
            CreatePart(PrimitiveType.Capsule, parent, new Vector3(0f, hullH * 0.5f, 0f),
                new Vector3(width * 0.92f, totalLen * 0.5f, hullH * 1.15f), hullMat, new Vector3(0f, 0f, 90f));

            // Conning tower (sail)
            float sailH = 0.34f * cfg.BridgeHeight;
            CreatePart(PrimitiveType.Cube, parent, new Vector3(totalLen * 0.08f, hullH + sailH * 0.45f, 0f),
                new Vector3(totalLen * 0.22f, sailH, width * 0.36f), deckMat);

            // Diving planes
            CreatePart(PrimitiveType.Cube, parent, new Vector3(totalLen * 0.08f, hullH + sailH * 0.4f, 0f),
                new Vector3(0.18f, 0.04f, width * 0.85f), accentMat);

            // Periscope
            if (cfg.HasRadarMast)
            {
                CreatePart(PrimitiveType.Cylinder, parent, new Vector3(totalLen * 0.10f, hullH + sailH + 0.15f, 0f),
                    new Vector3(0.045f, 0.16f, 0.045f), darkMat);
            }

            // Rear stabilizer fins
            CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.42f, hullH * 0.55f, 0f),
                new Vector3(0.20f, hullH * 0.95f, 0.05f), accentMat);
        }

        private static void BuildStealthHull(
            Transform parent, ShipVisualConfig cfg, float totalLen, float width, float hullH,
            Material hullMat, Material deckMat, Material accentMat, Material darkMat)
        {
            // Angular stealth body
            CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.05f, hullH * 0.48f, 0f),
                new Vector3(totalLen * 0.78f, hullH, width * 0.94f), hullMat);

            // Sharp stealth bow
            CreatePart(PrimitiveType.Cube, parent, new Vector3(totalLen * 0.34f, hullH * 0.48f, 0f),
                new Vector3(width * 0.65f, hullH * 0.92f, width * 0.65f), hullMat, new Vector3(0f, 45f, 0f));

            // Neon trim strips
            CreatePart(PrimitiveType.Cube, parent, new Vector3(0f, hullH + 0.02f, width * 0.42f),
                new Vector3(totalLen * 0.72f, 0.03f, 0.05f), accentMat);
            CreatePart(PrimitiveType.Cube, parent, new Vector3(0f, hullH + 0.02f, -width * 0.42f),
                new Vector3(totalLen * 0.72f, 0.03f, 0.05f), accentMat);

            // Pyramid-like stealth bridge
            float bh = 0.28f * cfg.BridgeHeight;
            CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.06f, hullH + bh * 0.5f, 0f),
                new Vector3(totalLen * 0.28f, bh, width * 0.52f), deckMat);

            if (cfg.HasRadarMast)
            {
                CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.06f, hullH + bh + 0.16f, 0f),
                    new Vector3(0.10f, 0.28f, 0.10f), darkMat, new Vector3(0f, 45f, 0f));
            }

            BuildTurrets(parent, cfg.TurretCount, totalLen, hullH + 0.06f, width, darkMat, accentMat);
        }

        private static void BuildPirateGalleonHull(
            Transform parent, ShipVisualConfig cfg, float totalLen, float width, float hullH,
            Material hullMat, Material deckMat, Material accentMat)
        {
            // Wooden hull & stern castle
            CreatePart(PrimitiveType.Cube, parent, new Vector3(0f, hullH * 0.55f, 0f),
                new Vector3(totalLen * 0.85f, hullH * 1.15f, width * 0.92f), hullMat);
            CreatePart(PrimitiveType.Cube, parent, new Vector3(-totalLen * 0.28f, hullH * 1.35f, 0f),
                new Vector3(totalLen * 0.30f, hullH * 0.75f, width * 0.88f), deckMat);

            // Bowsprit
            CreatePart(PrimitiveType.Cylinder, parent, new Vector3(totalLen * 0.46f, hullH * 1.05f, 0f),
                new Vector3(0.06f, 0.32f, 0.06f), deckMat, new Vector3(0f, 0f, -72f));

            // Masts & Sails
            int mastCount = Mathf.Clamp(BattleshipRules.GetShipLength(cfg.ShipType) - 1, 1, 3);
            float mastH = 0.42f * cfg.BridgeHeight;
            for (int i = 0; i < mastCount; i++)
            {
                float t = mastCount == 1 ? 0f : Mathf.Lerp(-0.22f, 0.25f, (float)i / (mastCount - 1));
                float mx = t * totalLen;
                CreatePart(PrimitiveType.Cylinder, parent, new Vector3(mx, hullH + mastH, 0f),
                    new Vector3(0.055f, mastH, 0.055f), deckMat);
                CreatePart(PrimitiveType.Cube, parent, new Vector3(mx + 0.05f, hullH + mastH * 1.05f, 0f),
                    new Vector3(0.05f, mastH * 1.15f, width * 0.88f), accentMat);
            }
        }

        private static void BuildCustomVoxelHull(
            Transform parent, ShipVisualConfig cfg, int length, float width,
            Material hullMat, Material deckMat, Material accentMat)
        {
            float startX = -(length - 1) * 0.5f;
            float blockH = 0.22f * cfg.HullHeightScale;

            for (int i = 0; i < length; i++)
            {
                int layers = cfg.VoxelSegmentHeights != null && i < cfg.VoxelSegmentHeights.Length
                    ? cfg.VoxelSegmentHeights[i]
                    : 2;

                float cx = startX + i;
                for (int h = 0; h < layers; h++)
                {
                    float wScale = h == 0 ? width : width * Mathf.Lerp(0.88f, 0.48f, (float)h / 3f);
                    float lenScale = h == 0 ? 0.94f : 0.78f;
                    Material mat = h == 0 ? hullMat : (h == layers - 1 && layers >= 3 ? accentMat : deckMat);
                    CreatePart(PrimitiveType.Cube, parent,
                        new Vector3(cx, blockH * (h + 0.5f), 0f),
                        new Vector3(lenScale, blockH * 0.95f, wScale),
                        mat);
                }
            }
        }

        private static void BuildTurrets(Transform parent, int count, float totalLen, float y, float width, Material darkMat, Material accentMat)
        {
            if (count <= 0) return;

            for (int i = 0; i < count; i++)
            {
                float norm = count == 1 ? 0.30f : Mathf.Lerp(-0.34f, 0.34f, (float)i / (count - 1));
                // Avoid center overlap with bridge when count == 2
                if (count == 2) norm = i == 0 ? -0.32f : 0.32f;

                float tx = norm * totalLen;
                float dir = tx >= 0f ? 1f : -1f;

                CreatePart(PrimitiveType.Cylinder, parent, new Vector3(tx, y + 0.05f, 0f),
                    new Vector3(width * 0.32f, 0.06f, width * 0.32f), darkMat);
                CreatePart(PrimitiveType.Cube, parent, new Vector3(tx + dir * 0.18f, y + 0.07f, 0f),
                    new Vector3(0.32f, 0.045f, 0.06f), accentMat);
            }
        }

        private static void Build2DOverlay(Transform parent, ShipVisualConfig cfg, float totalLen, float width, Color hullCol, Color accentCol, bool isGhost)
        {
            var bodyMat = MakeMat(hullCol, 0f, 0f, isGhost, unlit: !isGhost);
            var stripeMat = MakeMat(accentCol, 0f, 0f, isGhost, unlit: !isGhost);

            CreatePart(PrimitiveType.Cube, parent, new Vector3(0f, 0.14f, 0f),
                new Vector3(totalLen * 0.92f, 0.04f, width * 0.86f), bodyMat);

            // Inner tactical stripe / marker
            CreatePart(PrimitiveType.Cube, parent, new Vector3(0f, 0.17f, 0f),
                new Vector3(totalLen * 0.62f, 0.02f, width * 0.30f), stripeMat);

            // Bow direction indicator triangle-cube
            CreatePart(PrimitiveType.Cube, parent, new Vector3(totalLen * 0.38f, 0.17f, 0f),
                new Vector3(width * 0.34f, 0.02f, width * 0.34f), stripeMat, new Vector3(0f, 45f, 0f));
        }
    }
}
