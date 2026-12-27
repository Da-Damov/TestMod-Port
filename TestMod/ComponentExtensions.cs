using Il2Cpp;
using Il2CppSystem.Collections.Generic;

namespace TestMod
{
    public static class ComponentExtensions
    {
        public static InvBaseItem SetDurability(this InvBaseItem invBaseItem, int durability)
        {
            invBaseItem.durability = durability;
            return invBaseItem;
        }

        public static InvBaseItem SetPrice(this InvBaseItem invBaseItem, int price)
        {
            invBaseItem.price = price;
            return invBaseItem;
        }

        public static InvBaseItem SetEffects(this InvBaseItem invBaseItem, List<InvEffect> effects)
        {
            invBaseItem.effects = effects;
            return invBaseItem;
        }
    }
}
