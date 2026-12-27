using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using System.Collections;
using UnityEngine;

namespace TestMod
{
    /// <summary>
    /// Port of the old CustomBow behaviour. Instead of replacing the game's Bow component
    /// with a copy-pasted script, we keep the native game Bow on the cloned object and
    /// hook its Fire method to spawn the three additional "ghost" arrows.
    /// </summary>
    [HarmonyPatch(typeof(Bow), "Fire")]
    public static class CustomBowPatch
    {
        private const float FireDelay = 1f;
        private const float ShotInterval = 0.1f;
        private const int ExtraArrows = 3;

        public static bool IsCustomBow(Bow bow)
        {
            if (bow == null)
            {
                return false;
            }
            GameObject go = bow.gameObject;
            return go != null && go.name == "CustomBow";
        }

        static void Prefix(Bow __instance, int arrowsCount)
        {
            if (!IsCustomBow(__instance))
            {
                return;
            }
            MelonCoroutines.Start(FireAdditional(__instance, arrowsCount));
        }

        private static IEnumerator FireAdditional(Bow bow, int arrowsCount)
        {
            yield return new WaitForSeconds(FireDelay);
            for (int i = 0; i < ExtraArrows; i++)
            {
                yield return new WaitForSeconds(ShotInterval);
                if (bow == null)
                {
                    yield break;
                }
                GameObject bowObject = bow.bowObject;
                if (bowObject == null)
                {
                    yield break;
                }
                Transform bowTransform = bowObject.transform;
                GameObject prefab = UnityEngine.Object.Instantiate<GameObject>(bow.arrow, bowTransform.position, bowTransform.rotation);
                if (prefab == null)
                {
                    continue;
                }

                var trailRenderer = prefab.GetComponentInChildren<TrailRenderer>();
                int colorType = i % 3;
                if (trailRenderer != null)
                {
                    Color color = colorType == 0 ? Color.red : (colorType == 1 ? Color.green : Color.blue);
                    trailRenderer.startColor = color;
                    trailRenderer.endColor = color;
                }

                ItemMotor motor = prefab.GetComponent<ItemMotor>();
                if (motor != null)
                {
                    float force = bow.force + bow.attributes[InvStat.Identifier.BowForce].maxValue * 0.25f + i * 2;
                    motor.velocity = Camera.main.transform.forward * force;
                }
            }
        }
    }
}
