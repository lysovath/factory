using System.Collections.Generic;
using UnityEngine;

namespace Factory.UI
{
    // Displays the baked pixel-art sage meadow ground and spawns Iron Ore deposit patches.
    public class MeadowGroundRenderer : MonoBehaviour
    {
        public static MeadowGroundRenderer Instance { get; private set; }

        private static readonly Color ForestRimColor = new Color32(0x3B, 0x40, 0x2E, 255);

        private GameObject _groundObject;
        private GameObject _depositsRoot;
        private readonly HashSet<Vector2Int> _oreDepositCells = new HashSet<Vector2Int>();

        public bool IsOreDeposit(Vector2Int cell) => _oreDepositCells.Contains(cell);

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void BuildMeadow()
        {
            if (GameManager.Instance == null || GameManager.Instance.FloorGenerator == null || GameManager.Instance.Grid == null)
                return;

            FloorGenerator floor = GameManager.Instance.FloorGenerator;
            Grid grid = GameManager.Instance.Grid;

            // Hide default separated tiles while keeping FloorGenerator bounds working
            for (int i = 0; i < floor.transform.childCount; i++)
                floor.transform.GetChild(i).gameObject.SetActive(false);

            if (Camera.main != null)
                Camera.main.backgroundColor = ForestRimColor;

            // Compute buildable clearing center and size in world space
            Vector3 offset = floor.center;
            Vector3 bottom = grid.CellToWorld(new Vector3Int(floor.MinX, floor.MinY, 0)) + offset;
            Vector3 right  = grid.CellToWorld(new Vector3Int(floor.MaxX + 1, floor.MinY, 0)) + offset;
            Vector3 top    = grid.CellToWorld(new Vector3Int(floor.MaxX + 1, floor.MaxY + 1, 0)) + offset;
            Vector3 left   = grid.CellToWorld(new Vector3Int(floor.MinX, floor.MaxY + 1, 0)) + offset;

            Vector3 centerWorld = new Vector3((left.x + right.x) * 0.5f, (bottom.y + top.y) * 0.5f, 0f);
            float halfW = Mathf.Max(4f, Mathf.Abs(right.x - left.x) * 0.5f);
            float halfH = Mathf.Max(2f, Mathf.Abs(top.y - bottom.y) * 0.5f);

            Sprite meadowSprite = LoadMeadowSprite();
            if (meadowSprite != null)
            {
                if (_groundObject == null)
                {
                    _groundObject = new GameObject("UI_MeadowGround");
                    _groundObject.transform.SetParent(transform, false);
                }

                SpriteRenderer sr = _groundObject.GetComponent<SpriteRenderer>();
                if (sr == null) sr = _groundObject.AddComponent<SpriteRenderer>();
                sr.sprite = meadowSprite;
                sr.sortingOrder = FloorGenerator.FloorShadowSortingOrder;

                // Match baked clearing size cleanly even if grid dimensions or sprite PPU change
                float targetW = (halfW + 15f) * 2f;
                float targetH = (halfH + 9.5f) * 2f;
                Vector2 spriteSize = meadowSprite.bounds.size;
                _groundObject.transform.position = centerWorld;
                _groundObject.transform.localScale = new Vector3(
                    spriteSize.x > 0.01f ? targetW / spriteSize.x : 1f,
                    spriteSize.y > 0.01f ? targetH / spriteSize.y : 1f,
                    1f);
            }

            SpawnOreDeposits(floor, grid);
        }

        private void SpawnOreDeposits(FloorGenerator floor, Grid grid)
        {
            if (_depositsRoot != null) Destroy(_depositsRoot);
            _oreDepositCells.Clear();

            _depositsRoot = new GameObject("UI_IronOreDeposits");
            _depositsRoot.transform.SetParent(transform, false);

            Sprite rich   = LoadFirstSprite("Mythryl/Pixel Factory/32px/sage-works/deposits/iron-ore-rich-1");
            Sprite medium = LoadFirstSprite("Mythryl/Pixel Factory/32px/sage-works/deposits/iron-ore-medium-1");
            Sprite sparse = LoadFirstSprite("Mythryl/Pixel Factory/32px/sage-works/deposits/iron-ore-sparse-1");
            if (rich == null && medium == null && sparse == null) return;

            // Three natural iron ore clusters on the meadow (x, y, richness 0..2)
            int[,] patches = {
                { -3,  2, 2 }, { -2,  2, 1 }, { -3,  1, 1 }, { -2,  1, 0 },
                {  3, -3, 2 }, {  4, -3, 2 }, {  3, -4, 1 }, {  4, -2, 0 },
                { -5, -3, 2 }, { -6, -3, 1 }, { -5, -4, 0 }
            };

            for (int i = 0; i < patches.GetLength(0); i++)
            {
                Vector2Int cell = new Vector2Int(patches[i, 0], patches[i, 1]);
                if (!floor.IsInsideBounds(cell)) continue;

                _oreDepositCells.Add(cell);
                int tier = patches[i, 2];
                Sprite sprite = tier == 2 ? FirstValid(rich, medium, sparse)
                              : tier == 1 ? FirstValid(medium, rich, sparse)
                              : FirstValid(sparse, medium, rich);

                Vector3 pos = grid.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0)) + floor.center;
                pos.z = 0f;

                var tile = new GameObject($"OreDeposit_{cell.x}_{cell.y}");
                tile.transform.SetParent(_depositsRoot.transform, false);
                tile.transform.position = pos;
                tile.transform.localScale = new Vector3(1.45f, 1.45f, 1f);

                SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = FloorGenerator.FloorBodySortingOrder + 2;
            }
        }

        private static Sprite LoadMeadowSprite()
        {
            Sprite sprite = Resources.Load<Sprite>("UI/Sprites/meadow_ground");
            if (sprite != null) return sprite;

            // Fallback if PNG hasn't been imported as Sprite yet
            Texture2D tex = Resources.Load<Texture2D>("UI/Sprites/meadow_ground");
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 16f);
        }

        private static Sprite FirstValid(Sprite a, Sprite b, Sprite c)
        {
            if (a != null) return a;
            if (b != null) return b;
            return c;
        }

        private static Sprite LoadFirstSprite(string path)
        {
            Sprite[] slices = Resources.LoadAll<Sprite>(path);
            return (slices != null && slices.Length > 0) ? slices[0] : Resources.Load<Sprite>(path);
        }
    }
}
