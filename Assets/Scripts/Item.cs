using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Factory/Item")]
public class Item : ScriptableObject
{
    public string itemName;
    public long price;
    public Sprite icon;
    public GameObject prefab;
}
