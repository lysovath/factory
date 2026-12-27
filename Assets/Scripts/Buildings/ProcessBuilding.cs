using System.Collections.Generic;
using UnityEngine;


[System.Serializable]
public struct Recipe
{
    public Item inputItem;
    public int inputQuantity;
    public Item outputItem;
    public int outputQuantity;
    public float processTime;
}

public class ProcessBuilding : Building
{
    [SerializeField] protected int maxInput = 5;
    [SerializeField] protected List<Recipe> recipes = new List<Recipe>();

    protected Dictionary<Item, Recipe> recipeMap = new Dictionary<Item, Recipe>();
    protected Queue<Item> inputInventory = new Queue<Item>();

    public bool IsInputFull => inputInventory.Count >= maxInput;
    public bool HasInput => inputInventory.Count > 0;

    protected override string GetDefaultCategoryTag() => "SMELTING";

    protected void Awake()
    {
        foreach (Recipe recipe in recipes)
        {
            if (recipe.inputItem != null && !recipeMap.ContainsKey(recipe.inputItem))
            {
                recipeMap.Add(recipe.inputItem, recipe);
            }
        }
    }

    public override bool TryAcceptItem(Item item, Vector2Int fromGridPos)
    {
        if (IsInputFull || !recipeMap.ContainsKey(item)) return false;
        if (HasInput && inputInventory.Peek() != item) return false;

        inputInventory.Enqueue(item);
        return true;
    }

    protected override void ProcessItem()
    {
        if (!HasInput)
        {
            currentTime = 0f;
            return;
        }

        Item currentInput = inputInventory.Peek();
        Recipe activeRecipe = recipeMap[currentInput];

        if (inputInventory.Count < activeRecipe.inputQuantity)
        {
            currentTime = 0f;
            return;
        }

        if (outputInventory.Count + activeRecipe.outputQuantity > maxOutput) return;

        currentTime += Time.deltaTime;
        if (currentTime >= activeRecipe.processTime)
        {
            for (int i = 0; i < activeRecipe.inputQuantity; ++i)
            {
                inputInventory.Dequeue();
            }

            for (int i = 0; i < activeRecipe.outputQuantity; ++i)
            {
                outputInventory.Enqueue(activeRecipe.outputItem);
            }

            currentTime = 0f;
        }
    }

    public override IReadOnlyList<Direction> GetWorldInputDirections(Direction facing)
    {
        Direction[] inputs = new Direction[3];
        for (int i = 0; i < 3; i++)
        {
            inputs[i] = (Direction)(((int)facing + i + 1) % 4);
        }
        return inputs;
    }

    public override void OnDemolish()
    {
        base.OnDemolish();
        inputInventory.Clear();
    }
}
