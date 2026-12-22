using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory.UI
{
    public enum SimItemKind { None = 0, IronOre = 1, IronPlate = 2 }

    // Stores catalog info, total Riel invested, and upgrade level on every placed building.
    public class PlacedBuildingMeta : MonoBehaviour
    {
        public string definitionId;
        public string displayName;
        public BuildingCategory category;
        public long costRiel;
        public int level = 1;

        public void Configure(BuildingDefinition def)
        {
            if (def == null) return;
            definitionId = def.id;
            displayName = def.displayName;
            category = def.category;
            costRiel = def.costRiel;
            if (level < 1) level = 1;
        }
    }

    // Tracks 10-second rolling income rate (+Riel/s) and lifetime sales stats for the HUD & Ledger.
    public static class FactoryIncomeTracker
    {
        private static readonly Queue<(float time, long amount)> RecentSales = new Queue<(float, long)>();
        private static long _windowSum;
        private static float _lastCoinSound = -10f;

        public static long TotalEarnedRiel { get; private set; }
        public static int TotalOreSold { get; private set; }
        public static int TotalPlatesSold { get; private set; }
        public static int TotalItemsSold => TotalOreSold + TotalPlatesSold;

        public static event Action<SimItemKind, long> OnItemSold;

        public static void RecordSale(SimItemKind kind, long amountRiel, Vector3 worldPos)
        {
            if (amountRiel <= 0) return;

            RecentSales.Enqueue((Time.time, amountRiel));
            _windowSum += amountRiel;
            TotalEarnedRiel += amountRiel;
            if (kind == SimItemKind.IronPlate) TotalPlatesSold++;
            else if (kind == SimItemKind.IronOre) TotalOreSold++;

            EconomyState.AddRiel(amountRiel);
            UIEvents.RaiseRielPopupRequested(worldPos, amountRiel);

            if (Time.time - _lastCoinSound >= 0.35f)
            {
                _lastCoinSound = Time.time;
                UIAudioManager.Instance?.PlaySfx(UISfxType.Coin, 0.08f);
            }

            Tick();
            OnItemSold?.Invoke(kind, amountRiel);
        }

        public static void Tick()
        {
            while (RecentSales.Count > 0 && Time.time - RecentSales.Peek().time > 10f)
                _windowSum -= RecentSales.Dequeue().amount;

            if (_windowSum < 0) _windowSum = 0;
            long rate = _windowSum > 0 ? Mathf.Max(1, Mathf.RoundToInt(_windowSum / 10f)) : 0;
            EconomyState.SetIncomeRate(rate);
        }

        public static void RestoreStats(long totalEarned, int oreSold, int platesSold)
        {
            RecentSales.Clear();
            _windowSum = 0;
            TotalEarnedRiel = Math.Max(0, totalEarned);
            TotalOreSold = Math.Max(0, oreSold);
            TotalPlatesSold = Math.Max(0, platesSold);
            EconomyState.SetIncomeRate(0);
        }
    }

    // Runtime fallback Building used when a 32px prefab doesn't have a teammate Building script yet.
    // Simulates Drill -> Belt/Inserter -> Furnace -> Selling Depot with gliding item sprites and Lv.1-3 upgrades.
    public class UIPlaceholderBuilding : Building
    {
        public const long RawOreSellRiel = 50;
        public const long IronPlateSellRiel = 160;
        public const int MaxUpgradeLevel = 3;
        private const int BufferMax = 5;

        public string definitionId;
        public int UpgradeLevel { get; private set; } = 1;
        public int TotalSoldCount { get; private set; }
        public long TotalEarnedRiel { get; private set; }

        public bool IsDrill    => definitionId == "burner_drill";
        public bool IsBelt     => definitionId == "conveyor_belt";
        public bool IsInserter => definitionId == "inserter";
        public bool IsFurnace  => definitionId == "stone_furnace";
        public bool IsDepot    => definitionId == "selling_depot";
        public bool CanUpgrade => !IsDepot && UpgradeLevel < MaxUpgradeLevel;

        public float SpeedMultiplier => UpgradeLevel == 3 ? 2.35f : (UpgradeLevel == 2 ? 1.55f : 1.0f);
        public bool IsOnOreDeposit => IsDrill && MeadowGroundRenderer.Instance != null && MeadowGroundRenderer.Instance.IsOreDeposit(GridPosition);

        public int InputCount     => _input.Count;
        public int InputCapacity  => IsFurnace ? BufferMax : 0;
        public int OutputCount    => (IsBelt || IsInserter) ? (_transitItem != SimItemKind.None ? 1 : 0) : _output.Count;
        public int OutputCapacity => (IsBelt || IsInserter) ? 1 : (IsDepot ? 0 : BufferMax);
        public bool IsStalledOutputFull => (IsDrill || IsFurnace) && _output.Count >= BufferMax;
        public bool IsStalledNoInput    => IsFurnace && _input.Count == 0 && _output.Count < BufferMax;

        public float ProgressNormalized
        {
            get
            {
                if (IsDrill)   return Mathf.Clamp01(_workTimer / ((IsOnOreDeposit ? 1.25f : 2.2f) / SpeedMultiplier));
                if (IsFurnace) return _input.Count > 0 ? Mathf.Clamp01(_workTimer / (2.0f / SpeedMultiplier)) : 0f;
                if (IsBelt || IsInserter) return _transitItem != SimItemKind.None ? Mathf.Clamp01(_transitProgress) : 0f;
                return 0f;
            }
        }

        private readonly Queue<SimItemKind> _input = new Queue<SimItemKind>();
        private readonly Queue<SimItemKind> _output = new Queue<SimItemKind>();
        private SimItemKind _transitItem = SimItemKind.None;
        private float _transitProgress;
        private float _workTimer;
        private float _pushCooldown;
        private SpriteRenderer _itemVisual;

        private static Sprite _oreSprite;
        private static Sprite _plateSprite;

        public long GetNextUpgradeCostRiel(long baseCost)
        {
            if (!CanUpgrade) return 0;
            long cost = baseCost > 0 ? baseCost : 400;
            return UpgradeLevel == 1 ? (long)Math.Round(cost * 1.5) : cost * 3;
        }

        public void SetUpgradeLevel(int level)
        {
            UpgradeLevel = Mathf.Clamp(level, 1, MaxUpgradeLevel);
            PlacedBuildingMeta meta = GetComponent<PlacedBuildingMeta>();
            if (meta != null) meta.level = UpgradeLevel;
        }

        public void ConfigureFromDefinition(BuildingDefinition def)
        {
            if (def == null) return;
            definitionId = def.id;
            buildingName = def.displayName;
            buildCost = (int)Mathf.Clamp(def.costRiel, 0, int.MaxValue);
            maxOutput = BufferMax;
            processTime = 2.0f;
        }

        public override void Initialize(Vector2Int gridPos, Direction direction)
        {
            base.Initialize(gridPos, direction);
            ApplyFacingAnimation(gameObject, direction);
            LoadItemSprites();
        }

        protected override void Update()
        {
            if (GameManager.Instance == null) return;

            if (IsDrill)        TickDrill();
            else if (IsFurnace) TickFurnace();
            else if (IsBelt)    TickTransit(0.65f);
            else if (IsInserter) TickInserter();
        }

        private void TickDrill()
        {
            float cycle = (IsOnOreDeposit ? 1.25f : 2.2f) / SpeedMultiplier;
            if (_output.Count < BufferMax)
            {
                _workTimer += Time.deltaTime;
                if (_workTimer >= cycle) { _workTimer -= cycle; _output.Enqueue(SimItemKind.IronOre); }
            }
            else _workTimer = 0f;
            PushOutput();
        }

        private void TickFurnace()
        {
            float smeltTime = 2.0f / SpeedMultiplier;
            if (_input.Count > 0 && _output.Count < BufferMax)
            {
                _workTimer += Time.deltaTime;
                if (_workTimer >= smeltTime)
                {
                    _workTimer = 0f;
                    _input.Dequeue();
                    _output.Enqueue(SimItemKind.IronPlate);
                }
            }
            else if (_input.Count == 0) _workTimer = 0f;
            PushOutput();
        }

        private void TickInserter()
        {
            if (_transitItem == SimItemKind.None)
            {
                Building behind = GameManager.Instance.GetBuildingAt(GridPosition - GetForwardOffset());
                if (behind is UIPlaceholderBuilding src && src.TryPopOutput(out SimItemKind item))
                {
                    _transitItem = item;
                    _transitProgress = 0f;
                    UpdateItemVisual();
                }
                return;
            }
            TickTransit(0.75f);
        }

        private void TickTransit(float baseDuration)
        {
            if (_transitItem == SimItemKind.None) { UpdateItemVisual(); return; }

            _transitProgress = Mathf.Min(1f, _transitProgress + Time.deltaTime / (baseDuration / SpeedMultiplier));
            UpdateItemVisual();

            if (_transitProgress >= 1f && TryDeliver(GridPosition + GetForwardOffset(), _transitItem))
            {
                _transitItem = SimItemKind.None;
                _transitProgress = 0f;
                UpdateItemVisual();
            }
        }

        private void PushOutput()
        {
            if (_output.Count == 0) return;
            _pushCooldown -= Time.deltaTime;
            if (_pushCooldown > 0f) return;

            if (TryDeliver(GridPosition + GetForwardOffset(), _output.Peek()))
            {
                _output.Dequeue();
                _pushCooldown = 0.25f;
            }
        }

        private static bool TryDeliver(Vector2Int targetCell, SimItemKind item)
        {
            Building neighbor = GameManager.Instance.GetBuildingAt(targetCell);
            return neighbor is UIPlaceholderBuilding sim && sim.TryAcceptItem(item);
        }

        public bool TryAcceptItem(SimItemKind item)
        {
            if (item == SimItemKind.None) return false;
            if (IsDepot)
            {
                long value = item == SimItemKind.IronPlate ? IronPlateSellRiel : RawOreSellRiel;
                TotalSoldCount++;
                TotalEarnedRiel += value;
                FactoryIncomeTracker.RecordSale(item, value, transform.position);
                return true;
            }
            if (IsFurnace && item == SimItemKind.IronOre && _input.Count < BufferMax) { _input.Enqueue(item); return true; }
            if (IsBelt && _transitItem == SimItemKind.None) { _transitItem = item; _transitProgress = 0f; UpdateItemVisual(); return true; }
            return false;
        }

        public bool TryPopOutput(out SimItemKind item)
        {
            item = SimItemKind.None;
            if ((IsDrill || IsFurnace) && _output.Count > 0) { item = _output.Dequeue(); return true; }
            if (IsBelt && _transitItem != SimItemKind.None && _transitProgress >= 0.85f)
            {
                item = _transitItem; _transitItem = SimItemKind.None; _transitProgress = 0f;
                UpdateItemVisual();
                return true;
            }
            return false;
        }

        private void UpdateItemVisual()
        {
            if (_transitItem == SimItemKind.None) { if (_itemVisual != null) _itemVisual.enabled = false; return; }

            LoadItemSprites();
            if (_itemVisual == null)
            {
                var go = new GameObject("TransitItem");
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
                _itemVisual = go.AddComponent<SpriteRenderer>();
            }

            _itemVisual.sprite = _transitItem == SimItemKind.IronPlate ? _plateSprite : _oreSprite;
            _itemVisual.enabled = _itemVisual.sprite != null;
            _itemVisual.sortingOrder = Mathf.Clamp(CalculateDepthOrder(GridPosition) + 5, short.MinValue, short.MaxValue);

            Vector3 dir = GameManager.Instance.GridToWorldCenter(GridPosition + GetForwardOffset())
                        - GameManager.Instance.GridToWorldCenter(GridPosition);
            dir.z = 0f;
            _itemVisual.transform.localPosition = dir * Mathf.Lerp(-0.34f, 0.34f, _transitProgress) + new Vector3(0f, 0.24f, 0f);
        }

        public override void OnDemolish()
        {
            _input.Clear();
            _output.Clear();
            _transitItem = SimItemKind.None;
            if (_itemVisual != null) Destroy(_itemVisual.gameObject);
            base.OnDemolish();
        }

        private static void LoadItemSprites()
        {
            if (_oreSprite == null)   _oreSprite   = LoadFirst("Mythryl/Pixel Factory/32px/sage-works/items/item-iron");
            if (_plateSprite == null) _plateSprite = LoadFirst("Mythryl/Pixel Factory/32px/sage-works/items/item-iron-plate");
        }

        private static Sprite LoadFirst(string path)
        {
            Sprite[] all = Resources.LoadAll<Sprite>(path);
            return (all != null && all.Length > 0) ? all[0] : Resources.Load<Sprite>(path);
        }

        public static void ApplyFacingAnimation(GameObject target, Direction dir)
        {
            if (target == null) return;
            Animator anim = target.GetComponentInChildren<Animator>(true);
            if (anim == null || anim.runtimeAnimatorController == null) return;

            int exact = Animator.StringToHash($"turn_{((int)dir % 4) * 90}");
            if (anim.HasState(0, exact)) { anim.Play(exact, 0, 0f); return; }

            int twoWay = Animator.StringToHash($"turn_{((int)dir % 2) * 90}");
            if (anim.HasState(0, twoWay)) anim.Play(twoWay, 0, 0f);
        }
    }
}
