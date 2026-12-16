using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory.UI
{
    public enum BuildingCategory
    {
        All,
        Extraction,
        Transport,
        Processing,
        Selling
    }

    [Serializable]
    public class BuildingDefinition
    {
        public string id;
        public string displayName;
        public BuildingCategory category;
        public string description;
        public long costRiel;
        public string iconResourcePath;
        public string prefabResourcePath;

        [NonSerialized] private Sprite _cachedIcon;

        public Sprite LoadIcon()
        {
            if (_cachedIcon != null) return _cachedIcon;
            if (string.IsNullOrEmpty(iconResourcePath)) return null;

            Sprite[] slices = Resources.LoadAll<Sprite>(iconResourcePath);
            if (slices != null && slices.Length > 0)
            {
                _cachedIcon = slices[0];
                return _cachedIcon;
            }

            _cachedIcon = Resources.Load<Sprite>(iconResourcePath);
            return _cachedIcon;
        }

        public GameObject LoadPrefab()
        {
            if (string.IsNullOrEmpty(prefabResourcePath)) return null;
            return Resources.Load<GameObject>(prefabResourcePath);
        }
    }

    /// <summary>
    /// Default Phase 1 building catalog mapped directly to the Mythryl Studio
    /// 2D Isometric Pixel Factory Free assets inside Assets/Resources/Mythryl/Pixel Factory.
    /// </summary>
    public static class BuildingCatalog
    {
        private const string MythrylBase = "Mythryl/Pixel Factory/32px/sage-works";

        public static List<BuildingDefinition> CreateDefaultCatalog()
        {
            return new List<BuildingDefinition>
            {
                new BuildingDefinition
                {
                    id = "burner_drill",
                    displayName = "Ore Drill",
                    category = BuildingCategory.Extraction,
                    description = "Extracts raw iron ore minerals from deposits.",
                    costRiel = 600,
                    iconResourcePath = $"{MythrylBase}/mining/burner-drill",
                    prefabResourcePath = $"{MythrylBase}/mining/burner-drill/burner-drill"
                },
                new BuildingDefinition
                {
                    id = "conveyor_belt",
                    displayName = "Conveyor Belt",
                    category = BuildingCategory.Transport,
                    description = "Connects buildings and transports items along tracks.",
                    costRiel = 100,
                    iconResourcePath = $"{MythrylBase}/belts/belt",
                    prefabResourcePath = $"{MythrylBase}/belts/belt/belt"
                },
                new BuildingDefinition
                {
                    id = "stone_furnace",
                    displayName = "Stone Furnace",
                    category = BuildingCategory.Processing,
                    description = "Smelts raw ore into valuable metal bars.",
                    costRiel = 1200,
                    iconResourcePath = $"{MythrylBase}/smelting/stone-furnace",
                    prefabResourcePath = $"{MythrylBase}/smelting/stone-furnace/stone-furnace"
                },
                new BuildingDefinition
                {
                    id = "selling_depot",
                    displayName = "Selling Depot",
                    category = BuildingCategory.Selling,
                    description = "Collects and sells finished items for Riel.",
                    costRiel = 800,
                    iconResourcePath = $"{MythrylBase}/logistics/chest-wood",
                    prefabResourcePath = $"{MythrylBase}/logistics/chest-wood/chest-wood"
                },
                new BuildingDefinition
                {
                    id = "inserter",
                    displayName = "Inserter Arm",
                    category = BuildingCategory.Transport,
                    description = "Moves items cleanly between belts and machines.",
                    costRiel = 400,
                    iconResourcePath = $"{MythrylBase}/logistics/inserter",
                    prefabResourcePath = $"{MythrylBase}/logistics/inserter/inserter"
                }
            };
        }
    }
}
