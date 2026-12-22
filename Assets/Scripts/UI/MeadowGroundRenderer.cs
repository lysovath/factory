using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory.UI
{
    /// <summary>
    /// Replaces FloorGenerator's repetitive diamond tile grid with a single seamless,
    /// Clash-of-Clans-style pixel-art sage meadow clearing surrounded by pixel trees, bushes,
    /// and mossy boulders — matched directly to #5C6146 / #6D714A / #4F543D and Mythryl sprites.
    /// Zero modifications to FloorGenerator.cs, SampleScene.unity, or Mythryl assets.
    /// </summary>
    public class MeadowGroundRenderer : MonoBehaviour
    {
        private const int PixelsPerUnit = 16;

        // Exact user grass reference palette + Mythryl Studio sage-works foliage/wood/stone tones
        private static readonly Color32 ColBase      = Hex(0x5C, 0x61, 0x46); // User Main Base
        private static readonly Color32 ColMidWarm   = Hex(0x63, 0x67, 0x48); // Gentle mid highlight
        private static readonly Color32 ColHi        = Hex(0x6D, 0x71, 0x4A); // User Lighter Highlight
        private static readonly Color32 ColHiTip     = Hex(0x7C, 0x81, 0x56); // Sunlit grass tip
        private static readonly Color32 ColMidShade  = Hex(0x55, 0x5A, 0x41); // Soft depth
        private static readonly Color32 ColSh        = Hex(0x4F, 0x54, 0x3D); // User Darker Shadow
        private static readonly Color32 ColOuter     = Hex(0x49, 0x4E, 0x38); // Surrounding wild grass
        private static readonly Color32 ColOuterDk   = Hex(0x41, 0x46, 0x32); // Outer meadow shade
        private static readonly Color32 ColOuterRim  = Hex(0x3B, 0x40, 0x2E); // Far forest edge (matches camera bg)

        private static readonly Color32 ColInk       = Hex(0x23, 0x25, 0x1B); // Warm pixel outline
        private static readonly Color32 ColTreeDeep  = Hex(0x33, 0x38, 0x26); // Deep tree canopy shadow
        private static readonly Color32 ColTrunkHi   = Hex(0xA1, 0x76, 0x51); // Mythryl wood light
        private static readonly Color32 ColTrunkMid  = Hex(0x7A, 0x50, 0x37); // Mythryl wood mid
        private static readonly Color32 ColTrunkDk   = Hex(0x52, 0x33, 0x25); // Mythryl wood dark
        private static readonly Color32 ColRockHi    = Hex(0x88, 0x79, 0x94); // Mythryl steel/stone light
        private static readonly Color32 ColRockMid   = Hex(0x5E, 0x56, 0x66); // Mythryl stone mid
        private static readonly Color32 ColRockDk    = Hex(0x3B, 0x34, 0x42); // Mythryl stone shadow
        private static readonly Color32 ColFlower    = Hex(0xD6, 0xBD, 0x96); // Warm cream flower
        private static readonly Color32 ColFlower2   = Hex(0xF5, 0xB3, 0x4D); // Tiny golden buttercup
        private static readonly Color32 ColPebble    = Hex(0x85, 0x7C, 0x68); // Tiny stone speck

        private static readonly string[] BushArt =
        {
            "...kkkk...",
            ".kkhhmmkk.",
            "khhmmmmssk",
            "kmmmmssssk",
            "kmssssdddk",
            ".kddddddk.",
            "..kkkkkk.."
        };

        private static readonly string[] RockArt =
        {
            "...kkkk...",
            "..khhrrk..",
            ".khhmrrrk.",
            "krmmmrrrdk",
            "krrrrrrddk",
            "krrrdddddk",
            ".kddddddk.",
            "..kkkkkk.."
        };

        private static readonly string[] OakTreeArt =
        {
            "......kkkk......",
            "....kkhhhhkk....",
            "...khhmmmmhhk...",
            "..khhmmmmmmssk..",
            ".khhmmmmmmssssk.",
            ".kmmmmmmmsssssk.",
            "khhmmmmmmssssddk",
            "kmmmmmmmssssdddk",
            "kmmmmmmssssddddk",
            ".kmmmsssssddddk.",
            ".kmmssssddddddk.",
            "..ksssdddddddk..",
            "...kkddddddkk...",
            ".....kkttkk.....",
            "......kbtk......",
            "......kttk......",
            "......ktzk......",
            "......ktzk......",
            ".....kktzkk.....",
            "......kkkk......"
        };

        private static readonly string[] PineTreeArt =
        {
            ".......kk.......",
            "......khhk......",
            ".....khhmmk.....",
            "....khhmmssk....",
            "...khhmmmsssk...",
            "....kkmmsskk....",
            "...khhmmmsssk...",
            "..khhmmmmssssk..",
            ".khhmmmmssssddk.",
            "..kkmmmsssddkk..",
            ".khhmmmmssssddk.",
            "khhmmmmssssddddk",
            "kmmmmmssssdddddk",
            ".kkmmsssdddddkk.",
            "...kkkddddkkk...",
            "......kbtk......",
            "......kttk......",
            "......ktzk......",
            ".....kktzkk.....",
            "......kkkk......"
        };

        private static readonly string[] PostArt =
        {
            ".kkk.",
            "kbbtk",
            "kbtzk",
            "kttzk",
            "ktzzk",
            ".kkk."
        };

        private GameObject _groundObject;
        private GameObject _depositsRoot;
        private Texture2D _meadowTexture;
        private Sprite _meadowSprite;
        private readonly HashSet<Vector2Int> _oreDepositCells = new HashSet<Vector2Int>();

        public static MeadowGroundRenderer Instance { get; private set; }

        public bool IsOreDeposit(Vector2Int cell) => _oreDepositCells.Contains(cell);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        public void BuildMeadow()
        {
            if (GameManager.Instance == null || GameManager.Instance.FloorGenerator == null || GameManager.Instance.Grid == null)
                return;

            FloorGenerator floor = GameManager.Instance.FloorGenerator;
            Grid grid = GameManager.Instance.Grid;

            // Hide the default separated concrete diamond tiles while keeping FloorGenerator bounds intact.
            for (int i = 0; i < floor.transform.childCount; i++)
            {
                floor.transform.GetChild(i).gameObject.SetActive(false);
            }

            // Match camera clear color seamlessly to the outer forest meadow rim.
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = new Color(ColOuterRim.r / 255f, ColOuterRim.g / 255f, ColOuterRim.b / 255f, 1f);
            }

            Vector3 offset = floor.center;
            Vector3 vBottom = grid.CellToWorld(new Vector3Int(floor.MinX, floor.MinY, 0)) + offset;
            Vector3 vRight  = grid.CellToWorld(new Vector3Int(floor.MaxX + 1, floor.MinY, 0)) + offset;
            Vector3 vTop    = grid.CellToWorld(new Vector3Int(floor.MaxX + 1, floor.MaxY + 1, 0)) + offset;
            Vector3 vLeft   = grid.CellToWorld(new Vector3Int(floor.MinX, floor.MaxY + 1, 0)) + offset;

            Vector2 centerWorld = new Vector2((vLeft.x + vRight.x) * 0.5f, (vBottom.y + vTop.y) * 0.5f);
            float halfW = Mathf.Max(4f, Mathf.Abs(vRight.x - vLeft.x) * 0.5f);
            float halfH = Mathf.Max(2f, Mathf.Abs(vTop.y - vBottom.y) * 0.5f);

            // Extend generously beyond the buildable clearing for a Clash-of-Clans forest border.
            float worldW = (halfW + 15f) * 2f;
            float worldH = (halfH + 9.5f) * 2f;

            int texW = Mathf.Clamp(Mathf.RoundToInt(worldW * PixelsPerUnit), 256, 2048);
            int texH = Mathf.Clamp(Mathf.RoundToInt(worldH * PixelsPerUnit), 128, 1280);

            CleanupTexture();

            Color32[] pixels = GenerateMeadowPixels(texW, texH, halfW, halfH);

            _meadowTexture = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: false)
            {
                name = "MeadowGroundTexture",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _meadowTexture.SetPixels32(pixels);
            _meadowTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            _meadowSprite = Sprite.Create(
                _meadowTexture,
                new Rect(0, 0, texW, texH),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            _meadowSprite.name = "MeadowGroundSprite";

            if (_groundObject == null)
            {
                _groundObject = new GameObject("UI_MeadowGround");
                _groundObject.transform.SetParent(transform, false);
            }

            _groundObject.transform.position = new Vector3(centerWorld.x, centerWorld.y, 0f);
            var sr = _groundObject.GetComponent<SpriteRenderer>();
            if (sr == null) sr = _groundObject.AddComponent<SpriteRenderer>();
            sr.sprite = _meadowSprite;
            sr.sortingOrder = FloorGenerator.FloorShadowSortingOrder;

            SpawnIronOreDeposits(floor, grid);
        }

        private void SpawnIronOreDeposits(FloorGenerator floor, Grid grid)
        {
            if (_depositsRoot != null) Destroy(_depositsRoot);
            _oreDepositCells.Clear();

            _depositsRoot = new GameObject("UI_IronOreDeposits");
            _depositsRoot.transform.SetParent(transform, false);

            Sprite richSprite = LoadFirstSprite("Mythryl/Pixel Factory/32px/sage-works/deposits/iron-ore-rich-1");
            Sprite medSprite = LoadFirstSprite("Mythryl/Pixel Factory/32px/sage-works/deposits/iron-ore-medium-1");
            Sprite sparseSprite = LoadFirstSprite("Mythryl/Pixel Factory/32px/sage-works/deposits/iron-ore-sparse-1");
            if (richSprite == null && medSprite == null && sparseSprite == null) return;

            // Three natural ore patches inside the 18x18 clearing (NW rich patch, SE medium patch, NE starter patch near center)
            (int x, int y, int tier)[] depositCoords =
            {
                // Starter patch right near center so player spots it immediately on launch!
                (-3,  2, 2), (-2,  2, 1), (-3,  1, 1), (-2,  1, 0),
                // Southeast rich iron vein
                ( 3, -3, 2), ( 4, -3, 2), ( 3, -4, 1), ( 4, -2, 0),
                // West iron pocket
                (-5, -3, 2), (-6, -3, 1), (-5, -4, 0)
            };

            Vector3 offset = floor.center;
            for (int i = 0; i < depositCoords.Length; i++)
            {
                Vector2Int cell = new Vector2Int(depositCoords[i].x, depositCoords[i].y);
                if (!floor.IsInsideBounds(cell)) continue;

                _oreDepositCells.Add(cell);
                Sprite chosen = depositCoords[i].tier switch
                {
                    2 => richSprite ?? medSprite ?? sparseSprite,
                    1 => medSprite ?? richSprite ?? sparseSprite,
                    _ => sparseSprite ?? medSprite ?? richSprite
                };

                Vector3 pos = grid.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0)) + offset;
                pos.z = 0f;

                var tileGo = new GameObject($"OreDeposit_{cell.x}_{cell.y}");
                tileGo.transform.SetParent(_depositsRoot.transform, false);
                tileGo.transform.position = pos;
                tileGo.transform.localScale = new Vector3(1.45f, 1.45f, 1f);

                var sr = tileGo.AddComponent<SpriteRenderer>();
                sr.sprite = chosen;
                sr.sortingOrder = FloorGenerator.FloorBodySortingOrder + 2;
            }
        }

        private static Sprite LoadFirstSprite(string resourcePath)
        {
            Sprite[] slices = Resources.LoadAll<Sprite>(resourcePath);
            if (slices != null && slices.Length > 0) return slices[0];
            return Resources.Load<Sprite>(resourcePath);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            CleanupTexture();
        }

        private void CleanupTexture()
        {
            if (_meadowSprite != null) { Destroy(_meadowSprite); _meadowSprite = null; }
            if (_meadowTexture != null) { Destroy(_meadowTexture); _meadowTexture = null; }
        }

        private static Color32[] GenerateMeadowPixels(int texW, int texH, float halfW, float halfH)
        {
            var pixels = new Color32[texW * texH];
            float cx = texW * 0.5f;
            float cy = texH * 0.5f;

            // Pass 1: Seamless mowed Clash-of-Clans grass clearing + organic wilderness blend
            for (int py = 0; py < texH; py++)
            {
                // Texture2D y=0 is bottom (positive world Y increases with py!)
                float wy = (py - cy) / PixelsPerUnit;
                int rowOffset = py * texW;

                for (int px = 0; px < texW; px++)
                {
                    float wx = (px - cx) / PixelsPerUnit;
                    float iso = Mathf.Abs(wx) / halfW + Mathf.Abs(wy) / halfH;

                    float nBig = SmoothNoise(px / 44f, py / 28f);
                    float nMid = SmoothNoise(px / 17f + 19.3f, py / 11f + 7.1f);
                    float nFine = SmoothNoise(px / 6.5f + 41.7f, py / 5.5f + 13.2f);
                    float n = nBig * 0.58f + nMid * 0.30f + nFine * 0.12f;

                    float edgeWobble = (SmoothNoise(px / 18f + 3.1f, py / 12f + 9.7f) - 0.5f) * 0.024f;
                    float d = iso + edgeWobble;

                    Color32 col;
                    if (d <= 1.0f)
                    {
                        // Calm, clean, inviting buildable clearing — mostly #5C6146 with gentle sunlit swells
                        if (n > 0.67f) col = ColHi;
                        else if (n > 0.56f) col = ColMidWarm;
                        else if (n < 0.27f) col = ColSh;
                        else if (n < 0.36f) col = ColMidShade;
                        else col = ColBase;

                        // Subtle bright sunlit lawn edge just inside the buildable clearing perimeter
                        if (d > 0.972f && n > 0.36f) col = ColHi;
                    }
                    else if (d <= 1.028f)
                    {
                        // Soft natural mowed-grass transition rim
                        col = n > 0.52f ? ColSh : ColOuterDk;
                    }
                    else
                    {
                        // Seamless outer wilderness fading naturally into #3B402E (no hard outer rectangle/diamond!)
                        float fade = Mathf.Clamp01((d - 1.04f) / 0.56f);
                        float forestNoise = n - fade * 0.55f;
                        if (forestNoise > 0.48f) col = ColSh;
                        else if (forestNoise > 0.28f) col = ColOuter;
                        else if (forestNoise > 0.10f) col = ColOuterDk;
                        else col = ColOuterRim;
                    }

                    pixels[rowOffset + px] = col;
                }
            }

            // Pass 2: Subtle organic pixel grass blades, pebbles, and rare tiny wildflowers
            int tuftCount = Mathf.RoundToInt(texW * texH / 1250f);
            for (int i = 0; i < tuftCount; i++)
            {
                int rx = Mathf.FloorToInt(Hash2(i, 11) * (texW - 16)) + 8;
                int ry = Mathf.FloorToInt(Hash2(i, 23) * (texH - 16)) + 8;
                float wx = (rx - cx) / PixelsPerUnit;
                float wy = (ry - cy) / PixelsPerUnit;
                float iso = Mathf.Abs(wx) / halfW + Mathf.Abs(wy) / halfH;
                if (iso > 1.48f) continue;

                float v = Hash2(i, 37);
                if (iso <= 0.965f)
                {
                    if (v < 0.52f)
                    {
                        // Crisp 3-blade grass tuft (note: +Y is UP in Texture2D!)
                        PutPx(pixels, texW, texH, rx, ry, ColSh);
                        PutPx(pixels, texW, texH, rx + 1, ry, ColSh);
                        PutPx(pixels, texW, texH, rx, ry + 1, ColHi);
                        PutPx(pixels, texW, texH, rx + 2, ry + 1, ColHi);
                    }
                    else if (v < 0.86f)
                    {
                        PutPx(pixels, texW, texH, rx, ry, ColMidShade);
                        PutPx(pixels, texW, texH, rx + 1, ry, ColHi);
                        PutPx(pixels, texW, texH, rx + 1, ry + 1, ColHiTip);
                    }
                    else if (v < 0.94f)
                    {
                        PutPx(pixels, texW, texH, rx, ry, ColPebble);
                        PutPx(pixels, texW, texH, rx + 1, ry, ColSh);
                    }
                    else
                    {
                        // Sparse warm meadow flower dot
                        PutPx(pixels, texW, texH, rx, ry, ColSh);
                        PutPx(pixels, texW, texH, rx + 1, ry, ColHi);
                        PutPx(pixels, texW, texH, rx, ry + 1, v > 0.972f ? ColFlower2 : ColFlower);
                    }
                }
                else
                {
                    PutPx(pixels, texW, texH, rx, ry, ColOuterDk);
                    PutPx(pixels, texW, texH, rx, ry + 1, ColSh);
                    PutPx(pixels, texW, texH, rx + 2, ry + 1, ColSh);
                }
            }

            // Pass 3: 4 subtle wooden corner boundary posts right outside the 4 clearing vertices
            int postInset = 6;
            StampArt(pixels, texW, texH, Mathf.RoundToInt(cx) - 2, Mathf.RoundToInt(cy + halfH * PixelsPerUnit) + postInset, PostArt, -1, -1, false);
            StampArt(pixels, texW, texH, Mathf.RoundToInt(cx) - 2, Mathf.RoundToInt(cy - halfH * PixelsPerUnit) - postInset - 6, PostArt, -1, -1, false);
            StampArt(pixels, texW, texH, Mathf.RoundToInt(cx - halfW * PixelsPerUnit) - postInset - 5, Mathf.RoundToInt(cy) - 3, PostArt, -1, -1, false);
            StampArt(pixels, texW, texH, Mathf.RoundToInt(cx + halfW * PixelsPerUnit) + postInset, Mathf.RoundToInt(cy) - 3, PostArt, -1, -1, false);

            // Pass 4: Lush Clash-of-Clans woodland border (pines, oaks, bushes, mossy rocks strictly OUTSIDE clearing!)
            var props = new List<(int x, int y, int kind)>();
            int propAttempts = 460;
            for (int i = 0; i < propAttempts; i++)
            {
                int px = Mathf.FloorToInt(Hash2(i, 101) * (texW - 36)) + 18;
                int py = Mathf.FloorToInt(Hash2(i, 211) * (texH - 36)) + 18;
                float wx = (px - cx) / PixelsPerUnit;
                float wy = (py - cy) / PixelsPerUnit;
                float iso = Mathf.Abs(wx) / halfW + Mathf.Abs(wy) / halfH;

                // Keep clearing 100% clear; populate lush ring around the outside edge
                if (iso < 1.055f || iso > 1.72f) continue;

                // Slightly denser forest near the edge, thinning organically at far corners
                float k = Hash2(i, 307);
                int kind = k < 0.30f ? 0 : (k < 0.58f ? 1 : (k < 0.84f ? 2 : 3));
                props.Add((px, py, kind));
            }

            // Sort top-to-bottom (higher Texture2D py drawn first so lower foreground trees overlap cleanly!)
            props.Sort((a, b) => b.y.CompareTo(a.y));

            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                switch (p.kind)
                {
                    case 0: // Round Oak Tree
                        StampArt(pixels, texW, texH, p.x - 8, p.y - 2, OakTreeArt, 0, 3, false);
                        break;
                    case 1: // Layered Pine Tree
                        StampArt(pixels, texW, texH, p.x - 8, p.y - 2, PineTreeArt, 0, 3, false);
                        break;
                    case 2: // Sage Bush
                        StampArt(pixels, texW, texH, p.x - 5, p.y - 1, BushArt, 0, 2, false);
                        break;
                    default: // Mossy Boulder
                        StampArt(pixels, texW, texH, p.x - 5, p.y - 1, RockArt, 0, 2, true);
                        break;
                }
            }

            return pixels;
        }

        // Stamps an ASCII pixel-art sprite where art[0] is the TOP row and art[h-1] is the BOTTOM row.
        private static void StampArt(Color32[] pixels, int texW, int texH, int ox, int oyBottom, string[] art, int shBottom0, int shBottom1, bool isRock)
        {
            int ah = art.Length;
            int aw = art[0].Length;

            // Ground shadow oval under base
            if (shBottom0 >= 0)
            {
                for (int sy = shBottom0; sy <= shBottom1; sy++)
                {
                    for (int sx = 2; sx < aw - 2; sx++)
                    {
                        PutPx(pixels, texW, texH, ox + sx, oyBottom + sy - 1, ColOuterDk);
                    }
                }
            }

            for (int row = 0; row < ah; row++)
            {
                int py = oyBottom + (ah - 1 - row);
                string line = art[row];
                for (int colIdx = 0; colIdx < aw; colIdx++)
                {
                    char ch = line[colIdx];
                    if (ch == '.') continue;

                    Color32 c = ch switch
                    {
                        'k' => ColInk,
                        'h' => ColHi,
                        'm' => ColBase,
                        's' => ColSh,
                        'd' => isRock ? ColRockDk : ColTreeDeep,
                        't' => ColTrunkMid,
                        'b' => ColTrunkHi,
                        'z' => ColTrunkDk,
                        'r' => ColRockMid,
                        _ => ColInk
                    };
                    PutPx(pixels, texW, texH, ox + colIdx, py, c);
                }
            }
        }

        private static void PutPx(Color32[] pixels, int texW, int texH, int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < texW && y < texH)
                pixels[y * texW + x] = c;
        }

        private static Color32 Hex(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        private static float Hash2(int x, int y)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263);
                n = (n ^ (n >> 13)) * 1274126177u;
                n = n ^ (n >> 16);
                return (n & 0x7FFFFFFFu) / 2147483647f;
            }
        }

        private static float SmoothNoise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            float a = Hash2(ix, iy);
            float b = Hash2(ix + 1, iy);
            float c = Hash2(ix, iy + 1);
            float d = Hash2(ix + 1, iy + 1);

            float ab = a + (b - a) * ux;
            float cd = c + (d - c) * ux;
            return ab + (cd - ab) * uy;
        }
    }
}
