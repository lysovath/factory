# Factory (Unity 6)

Build and automate a 2D isometric factory on a grid—mine ores, transport them across conveyor belts, smelt them into higher-value ingots, and sell them to earn **Cambodian Riel (`៛`)**.

---

## Goal
Design an efficient production line using drills, conveyor belts, furnaces, and selling depots to generate steady income in Riel (`៛`) and expand your factory.

---

## Rules
* **Build Within the Grid:** Buildings can only be placed on empty tiles inside the generated isometric floor bounds.
* **Manage Your Budget:** Every building costs Riel (`៛`). If you don't have enough funds, the placement ghost turns red, the banner warns you, and your balance flashes red.
* **Match Input & Output Directions:** Hover over any building or hold a placement ghost to view its isometric direction arrows:
  * 🔵 **Cyan (Input):** Points into the sides that accept items.
  * 🟠 **Orange (Output):** Points out of the side that pushes items forward.
* **Sell & Refund:** Entering Sell Mode lets you remove placed buildings for a **50% Riel refund**.
* **Refine for More Value:** Raw ores can be sold directly, or smelted inside a **Stone Furnace** to produce higher-value ingots.

---

## Controls
| Action | Input |
| :--- | :--- |
| **Open / Close Build Catalog** | `B` or `Shop` button |
| **Rotate Building** | `R` or `Rotate` button |
| **Place Building** | `Left Click`, `Enter`, or `Space` |
| **Toggle Sell Mode (50% refund)** | `X` or `Delete` button |
| **Sell Building (in Sell Mode)** | `Left Click` on building |
| **Cancel / Exit Mode / Pause** | `Right Click` or `Esc` |
| **Zoom In / Out** | HUD `+` / `-` buttons |

---

## Setup & Installation

### Clone Source Code
1. Clone or download the repository to your local machine.
2. Open **Unity Hub** and add the project folder using **Unity 6000.3.8f1**.
3. Once the project loads, navigate to `Assets/Scenes` in the Project window.
4. Open the **GameScene** scene and press **Play** in the Unity Editor.

---

### Download Built Game (Only for Windows)
1. Go to our GitHub release
2. Choose the version
3. Download the zip file with the version on it (not source code)
4. Unzip the file
5. Run the game `.exe` (every other file from the zip must remain in the same folder)

---

## Engine & Requirements
* **Unity Version:** `Unity 6000.3.8f1` (Unity 6)
* **Language:** C#
* **Platform:** Windows (Standalone Build)
---

## Member Contributions

### Ngov Lysovath
* **Project Setup & Isometric Grid:** Initialized the Unity project, configured the isometric `Grid` and initial `FloorGenerator` prototype, and updated the concrete floor asset.
* **Core Building Architecture:**
  * `Building`: Implemented the base building class including output queues, directional rotation/animation handling \, depth sorting, and shop metadata (`buildingName`, `description`, `categoryTag`, `icon`).
  * `ProcessBuilding`: Implemented recipe-based processing to convert input ores into higher-value output ingots over time.
  * `SellBuilding`: Implemented the selling depot accepting items from any side, paying Riel (`៛`) into `EconomyState`, and tracking the rolling income rate (`+X ៛/s`).

* **Items, Assets & Prefabs:**
  * Converted `Item` into a `ScriptableObject` (`itemName`, `price`, `icon`, `prefab`) and set up ore and ingot assets (`Iron`, `Copper`, `Silver`, `Gold`).
  * Added custom building/item sprites and prefabs (`Iron`, `Copper`, `Silver`, and `Gold` drills, ores, ingots, furnace, and belt variants) and adjusted sprite pivots and ingot scales.
* **AI Usage:** Used AI assistance for planning the `ScriptableObject` item and `Building Attribute` architecture, dynamic shop card generation, and debugging UI/prefab issues.

### Linh Rath Henry
* **Resource Extraction (`Extraction`):** Implemented the base `Extraction` building class (`Assets/Scripts/Buildings/Extraction.cs`) handling timed ore production cycles (`processTime`), output capacity checks, and pushing extracted ores forward onto belts.
* **Conveyor Belt Mergers (T-Merger & Cross-Merger):**
  * Created 32×32 pixel isometric sprite frames matching the existing conveyor belt style: 4-way animated T-Merger (`turn_0`, `turn_90`, `turn_180`, `turn_270`) and animated Cross-Merger.
  * Configured `t_junction.prefab` (`[S, E] -> [N]`) and `cross_junction.prefab` (`[S, E, W] -> [N]`) under `Assets/Prefebs/Buildings/Transport/Belts/` (`belt-t-merger/` and `belt-cross-merger/`) using the `Root (Animator + Transport) -> Body (SpriteRenderer)` structure, with 4-frame animation loops and Animator controllers, verified in Play Mode with live ore merging.

---

## Reference & Credit
* **2D Pixel Factory (Free Edition v1.0)** by Mythryl Studio (https://mythryl.com)
* **Battambang Font** (Khmer Riel `៛` symbol rendering via TextMeshPro fallback)

---

## Video GamePlay
Gameplay: [Demo Gameplay](https://drive.google.com/file/d/1jjzC9VlQLq2_yq53sqY0hzMH7aOu8RzX/view?usp=sharing)
