using System;
using Il2Cpp;
using UnityEngine;

namespace TestMod
{
    /// <summary>
    /// Creates a loot parent GameObject with the loot prefab as its child.
    /// Replaces the old MonoBehaviour version (LootParentHack/LootChildHack).
    /// </summary>
    public static class LootParentHack
    {
        public static GameObject Make(GameObject prefab, string newName)
        {
            GameObject newParent = new GameObject(newName);
            GameObject newChild = UnityEngine.Object.Instantiate(prefab);
            newChild.name = newName;
            Loot loot = newChild.GetComponent<Loot>();
            if (loot != null && loot.sprite != null)
            {
                loot.sprite.mSpriteName = newChild.name;
                loot.sprite.atlas = LoadModResource.IconAtlas;
            }
            newChild.transform.SetParent(newParent.transform, false);
            return newParent;
        }
    }
}
