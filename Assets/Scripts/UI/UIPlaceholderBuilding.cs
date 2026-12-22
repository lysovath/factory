using System.Collections.Generic;
using UnityEngine;

namespace Factory.UI
{
    public enum SimItemKind
    {
        None = 0,
        IronOre = 1,
        IronPlate = 2
    }

    /// <summary>
    /// Attached to every placed building (both real teammate Building subclasses and runtime placeholders)
    /// so the Machine Inspector, 50% Riel Refund modal, and Account Save system always know its catalog metadata.
    /// </summary>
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

    /// <summary>
    /// Tracks rolling 10-second Riel sales revenue &amp; lifetime account production stats
    /// so the HUD (+៛/s), Milestones, and Factory Ledger stay live.
    /// </summary>
    public static class FactoryIncomeTracker
    {
        private const float WindowSeconds = 10f;
        private static readonly Queue<(float time, long amount)> Sales = new Queue<(float, long)>();
        private static long _windowSum;
        private static float _lastAudioTime = -10f;

        public static long TotalEarnedRiel { get; private set; }
        public static int TotalOreSold { get; private set; }
        public static int TotalPlatesSold { get; private set; }
        public static int TotalItemsSold => TotalOreSold + TotalPlatesSold;

        public static event System.Action<SimItemKind, long> OnItemSold;

        public static void RecordSale(SimItemKind kind, long amountRiel, Vector3 worldPos)
        {
            if (amountRiel <= 0) return;

            float now = Time.time;
            Sales.Enqueue((now, amountRiel));
            _windowSum += amountRiel;

            TotalEarnedRiel += amountRiel;
            if (kind == SimItemKind.IronPlate) TotalPlatesSold++;
            else if (kind == SimItemKind.IronOre) TotalOreSold++;

            EconomyState.AddRiel(amountRiel);
            UIEvents.RaiseRielPopupRequested(worldPos, amountRiel);

            // Throttle coin chime gently so multiple depots feel musical, never noisy
            if (now - _lastAudioTime >= 0.35f)
            {
                _lastAudioTime = now;
                UIAudioManager.Instance?.PlaySfx(UISfxType.Coin, 0.08f);
            }

            RefreshRate(now);
            OnItemSold?.Invoke(kind, amountRiel);
        }

        public static void Tick()
        {
            RefreshRate(Time.time);
        }

        public static void RestoreStats(long totalEarned, int oreSold, int platesSold)
        {
            Sales.Clear();
            _windowSum = 0;
            TotalEarnedRiel = System.Math.Max(0, totalEarned);
            TotalOreSold = System.Math.Max(0, oreSold);
            TotalPlatesSold = System.Math.Max(0, platesSold);
            EconomyState.SetIncomeRate(0);
        }

        public static void Reset()
        {
            RestoreStats(0, 0, 0);
        }

        private static void RefreshRate(float now)
        {
            while (Sales.Count > 0 && now - Sales.Peek().time > WindowSeconds)
            {
                _windowSum -= Sales.Dequeue().amount;
            }

            if (_windowSum < 0) _windowSum = 0;
            long ratePerSec = _windowSum > 0 ? Mathf.Max(1, Mathf.RoundToInt(_windowSum / WindowSeconds)) : 0;
            EconomyState.SetIncomeRate(ratePerSec);
        }
    }

    /// <summary>
    /// Lightweight runtime Building fallback attached only to inactive cloned templates when a
    /// Mythryl 32px prefab does not yet have a teammate Building subclass attached on disk.
    /// Simulates the full GDD core loop (Ore Drill -> Belt/Inserter -> Stone Furnace -> Selling Depot)
    /// with gliding Mythryl pixel item sprites, buffer pauses, and live Riel selling.
    /// Automatically bypassed the moment a prefab has its own teammate Building component.
    /// </summary>
    public class UIPlaceholderBuilding : Building
    {
        public const long RawOreSellRiel = 50;
        public const long IronPlateSellRiel = 160;
        public const int MaxUpgradeLevel = 3;

        public string definitionId;
        public int UpgradeLevel { get; private set; } = 1;

        public bool CanUpgrade => !IsDepot && UpgradeLevel < MaxUpgradeLevel;

        public float SpeedMultiplier => UpgradeLevel switch
        {
            2 => 1.55f,
            3 => 2.35f,
            _ => 1.0f
        };

        public long GetNextUpgradeCostRiel(long baseCostRiel)
        {
            if (!CanUpgrade) return 0;
            long baseVal = baseCostRiel > 0 ? baseCostRiel : 400;
            return UpgradeLevel == 1 ? (long)System.Math.Round(baseVal * 1.5) : baseVal * 3;
        }

        public void SetUpgradeLevel(int level)
        {
            UpgradeLevel = Mathf.Clamp(level, 1, MaxUpgradeLevel);
            PlacedBuildingMeta meta = GetComponent<PlacedBuildingMeta>();
            if (meta != null) meta.level = UpgradeLevel;
        }

        private readonly Queue<SimItemKind> _simInput = new Queue<SimItemKind>();
        private readonly Queue<SimItemKind> _simOutput = new Queue<SimItemKind>();

        private const int SimMaxInput = 5;
        private const int SimMaxOutput = 5;

        // Gliding item visual for belts & inserters
        private SimItemKind _transitItem = SimItemKind.None;
        private float _transitProgress;
        private float _workTimer;
        private float _pushCooldown;

        private SpriteRenderer _itemVisualRenderer;

        private static Sprite _cachedOreSprite;
        private static Sprite _cachedPlateSprite;

        public int TotalSoldCount { get; private set; }
        public long TotalEarnedRiel { get; private set; }

        public bool IsDrill => definitionId == "burner_drill";
        public bool IsBelt => definitionId == "conveyor_belt";
        public bool IsInserter => definitionId == "inserter";
        public bool IsFurnace => definitionId == "stone_furnace";
        public bool IsDepot => definitionId == "selling_depot";

        public bool IsOnOreDeposit =>
            IsDrill && MeadowGroundRenderer.Instance != null && MeadowGroundRenderer.Instance.IsOreDeposit(GridPosition);

        public int InputCount => _simInput.Count;
        public int InputCapacity => IsFurnace ? SimMaxInput : 0;
        public int OutputCount => (IsBelt || IsInserter) ? (_transitItem != SimItemKind.None ? 1 : 0) : _simOutput.Count;
        public int OutputCapacity => (IsBelt || IsInserter) ? 1 : (IsDepot ? 0 : SimMaxOutput);

        public bool IsStalledOutputFull => (IsDrill || IsFurnace) && _simOutput.Count >= SimMaxOutput;
        public bool IsStalledNoInput => IsFurnace && _simInput.Count == 0 && _simOutput.Count < SimMaxOutput;

        public float ProgressNormalized
        {
            get
            {
                if (IsDrill)
                {
                    float dur = (IsOnOreDeposit ? 1.25f : 2.2f) / SpeedMultiplier;
                    return Mathf.Clamp01(_workTimer / dur);
                }
                if (IsFurnace)
                {
                    float dur = 2.0f / SpeedMultiplier;
                    return _simInput.Count > 0 ? Mathf.Clamp01(_workTimer / dur) : 0f;
                }
                if (IsBelt || IsInserter)
                {
                    return _transitItem != SimItemKind.None ? Mathf.Clamp01(_transitProgress) : 0f;
                }
                return 0f;
            }
        }

        public void ConfigureFromDefinition(BuildingDefinition def)
        {
            if (def == null) return;
            definitionId = def.id;
            buildingName = def.displayName;
            buildCost = (int)Mathf.Clamp(def.costRiel, 0, int.MaxValue);
            maxOutput = SimMaxOutput;
            processTime = 2.0f;
        }

        public override void Initialize(Vector2Int gridPos, Direction direction)
        {
            base.Initialize(gridPos, direction);
            ApplyFacingAnimation(gameObject, direction);
            EnsureItemSpritesLoaded();
        }

        protected override void Update()
        {
            if (GameManager.Instance == null) return;

            if (IsDrill) UpdateDrill();
            else if (IsFurnace) UpdateFurnace();
            else if (IsBelt) UpdateBelt();
            else if (IsInserter) UpdateInserter();
        }

        private void UpdateDrill()
        {
            float cycle = (IsOnOreDeposit ? 1.25f : 2.2f) / SpeedMultiplier;
            if (_simOutput.Count < SimMaxOutput)
            {
                _workTimer += Time.deltaTime;
                if (_workTimer >= cycle)
                {
                    _workTimer -= cycle;
                    _simOutput.Enqueue(SimItemKind.IronOre);
                }
            }
            else
            {
                _workTimer = 0f;
            }

            TryPushSimOutput();
        }

        private void UpdateFurnace()
        {
            float smeltDur = 2.0f / SpeedMultiplier;
            if (_simInput.Count > 0 && _simOutput.Count < SimMaxOutput)
            {
                _workTimer += Time.deltaTime;
                if (_workTimer >= smeltDur)
                {
                    _workTimer = 0f;
                    _simInput.Dequeue();
                    _simOutput.Enqueue(SimItemKind.IronPlate);
                }
            }
            else if (_simInput.Count == 0)
            {
                _workTimer = 0f;
            }

            TryPushSimOutput();
        }

        private void UpdateBelt()
        {
            if (_transitItem == SimItemKind.None)
            {
                UpdateTransitVisual();
                return;
            }

            float travelDur = 0.65f / SpeedMultiplier;
            _transitProgress = Mathf.Min(1f, _transitProgress + Time.deltaTime / travelDur);
            UpdateTransitVisual();

            if (_transitProgress >= 1f)
            {
                Vector2Int targetPos = GridPosition + GetForwardOffset();
                if (TryDeliverToCell(targetPos, _transitItem))
                {
                    _transitItem = SimItemKind.None;
                    _transitProgress = 0f;
                    UpdateTransitVisual();
                }
            }
        }

        private void UpdateInserter()
        {
            if (_transitItem == SimItemKind.None)
            {
                // Pull one item from the building behind this inserter
                Vector2Int sourcePos = GridPosition - GetForwardOffset();
                Building source = GameManager.Instance.GetBuildingAt(sourcePos);
                if (source is UIPlaceholderBuilding simSource && simSource.TryPopOutputItem(out SimItemKind pulled))
                {
                    _transitItem = pulled;
                    _transitProgress = 0f;
                    UpdateTransitVisual();
                }
                return;
            }

            float swingDur = 0.75f / SpeedMultiplier;
            _transitProgress = Mathf.Min(1f, _transitProgress + Time.deltaTime / swingDur);
            UpdateTransitVisual();

            if (_transitProgress >= 1f)
            {
                Vector2Int targetPos = GridPosition + GetForwardOffset();
                if (TryDeliverToCell(targetPos, _transitItem))
                {
                    _transitItem = SimItemKind.None;
                    _transitProgress = 0f;
                    UpdateTransitVisual();
                }
            }
        }

        private void TryPushSimOutput()
        {
            if (_simOutput.Count == 0) return;

            _pushCooldown -= Time.deltaTime;
            if (_pushCooldown > 0f) return;

            Vector2Int targetPos = GridPosition + GetForwardOffset();
            SimItemKind next = _simOutput.Peek();
            if (TryDeliverToCell(targetPos, next))
            {
                _simOutput.Dequeue();
                _pushCooldown = 0.25f;
            }
        }

        private bool TryDeliverToCell(Vector2Int targetPos, SimItemKind item)
        {
            if (GameManager.Instance == null || item == SimItemKind.None) return false;
            Building neighbor = GameManager.Instance.GetBuildingAt(targetPos);
            if (neighbor is UIPlaceholderBuilding simNeighbor)
            {
                return simNeighbor.TryAcceptSimItem(item);
            }
            return false;
        }

        public bool TryAcceptSimItem(SimItemKind item)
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

            if (IsFurnace)
            {
                if (item != SimItemKind.IronOre || _simInput.Count >= SimMaxInput) return false;
                _simInput.Enqueue(item);
                return true;
            }

            if (IsBelt)
            {
                if (_transitItem != SimItemKind.None) return false;
                _transitItem = item;
                _transitProgress = 0f;
                UpdateTransitVisual();
                return true;
            }

            return false;
        }

        public bool TryPopOutputItem(out SimItemKind item)
        {
            item = SimItemKind.None;
            if ((IsDrill || IsFurnace) && _simOutput.Count > 0)
            {
                item = _simOutput.Dequeue();
                return true;
            }
            if (IsBelt && _transitItem != SimItemKind.None && _transitProgress >= 0.85f)
            {
                item = _transitItem;
                _transitItem = SimItemKind.None;
                _transitProgress = 0f;
                UpdateTransitVisual();
                return true;
            }
            return false;
        }

        private void UpdateTransitVisual()
        {
            if (_transitItem == SimItemKind.None)
            {
                if (_itemVisualRenderer != null) _itemVisualRenderer.enabled = false;
                return;
            }

            EnsureItemSpritesLoaded();
            if (_itemVisualRenderer == null)
            {
                var go = new GameObject("TransitItemVisual");
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
                _itemVisualRenderer = go.AddComponent<SpriteRenderer>();
            }

            _itemVisualRenderer.sprite = _transitItem == SimItemKind.IronPlate ? _cachedPlateSprite : _cachedOreSprite;
            _itemVisualRenderer.enabled = _itemVisualRenderer.sprite != null;
            _itemVisualRenderer.sortingOrder = Mathf.Clamp(CalculateDepthOrder(GridPosition) + 5, short.MinValue, short.MaxValue);

            // Slide smoothly along the exact isometric forward vector across the tile!
            Vector3 center = GameManager.Instance.GridToWorldCenter(GridPosition);
            Vector3 nextCenter = GameManager.Instance.GridToWorldCenter(GridPosition + GetForwardOffset());
            Vector3 dirVec = nextCenter - center;
            dirVec.z = 0f;

            Vector3 localOffset = dirVec * Mathf.Lerp(-0.34f, 0.34f, _transitProgress) + new Vector3(0f, 0.24f, 0f);
            _itemVisualRenderer.transform.localPosition = localOffset;
        }

        public override void OnDemolish()
        {
            _simInput.Clear();
            _simOutput.Clear();
            _transitItem = SimItemKind.None;
            if (_itemVisualRenderer != null) Destroy(_itemVisualRenderer.gameObject);
            base.OnDemolish();
        }

        private static void EnsureItemSpritesLoaded()
        {
            if (_cachedOreSprite == null)
                _cachedOreSprite = LoadSprite("Mythryl/Pixel Factory/32px/sage-works/items/item-iron");
            if (_cachedPlateSprite == null)
                _cachedPlateSprite = LoadSprite("Mythryl/Pixel Factory/32px/sage-works/items/item-iron-plate");
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite[] slices = Resources.LoadAll<Sprite>(path);
            if (slices != null && slices.Length > 0) return slices[0];
            return Resources.Load<Sprite>(path);
        }

        /// <summary>
        /// Plays Mythryl Studio's turn_0 / turn_90 / turn_180 / turn_270 Animator states
        /// when present on a building or ghost preview.
        /// </summary>
        public static void ApplyFacingAnimation(GameObject target, Direction direction)
        {
            if (target == null) return;
            Animator anim = target.GetComponentInChildren<Animator>(true);
            if (anim == null || anim.runtimeAnimatorController == null) return;

            int deg = ((int)direction % 4) * 90;
            int exactHash = Animator.StringToHash($"turn_{deg}");
            if (anim.HasState(0, exactHash))
            {
                anim.Play(exactHash, 0, 0f);
                return;
            }

            // 2-way assets (e.g., straight conveyor belt) only define turn_0 and turn_90.
            int twoWayDeg = ((int)direction % 2) * 90;
            int twoWayHash = Animator.StringToHash($"turn_{twoWayDeg}");
            if (anim.HasState(0, twoWayHash))
            {
                anim.Play(twoWayHash, 0, 0f);
            }
        }
    }
}
