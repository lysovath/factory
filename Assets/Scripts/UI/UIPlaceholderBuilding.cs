using UnityEngine;

namespace Factory.UI
{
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

        public void Configure(BuildingDefinition def)
        {
            if (def == null) return;
            definitionId = def.id;
            displayName = def.displayName;
            category = def.category;
            costRiel = def.costRiel;
        }
    }

    /// <summary>
    /// Lightweight runtime Building fallback attached only to inactive cloned templates when a
    /// Mythryl 32px prefab does not yet have a teammate Building subclass attached on disk.
    /// Automatically bypassed the moment a prefab has its own Building component.
    /// </summary>
    public class UIPlaceholderBuilding : Building
    {
        public string definitionId;

        public void ConfigureFromDefinition(BuildingDefinition def)
        {
            if (def == null) return;
            definitionId = def.id;
            buildingName = def.displayName;
            buildCost = (int)Mathf.Clamp(def.costRiel, 0, int.MaxValue);
            maxOutput = 5;
            processTime = 1.5f;
        }

        public override void Initialize(Vector2Int gridPos, Direction direction)
        {
            base.Initialize(gridPos, direction);
            ApplyFacingAnimation(gameObject, direction);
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
