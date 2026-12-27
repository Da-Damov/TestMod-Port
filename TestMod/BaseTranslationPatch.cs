using HarmonyLib;
using MelonLoader;
using Il2Cppcom.mindblocks.i18n;
using Il2CppDict = Il2CppSystem.Collections.Generic.Dictionary<Il2Cppcom.mindblocks.i18n.SheetTitle, Il2CppSystem.Collections.Generic.Dictionary<string, string>>;

namespace TestMod
{
    [HarmonyPatch(typeof(BaseTranslation), "createSheets")]
    public static class BaseTranslationPatch
    {
        // Prefix method (runs before the original method)
        static void Prefix(LanguageCode lang, ref Il2CppDict entries)
        {
            Melon<Test>.Logger.Msg("Enter createSheets with language " + lang);
            // Modify 'entries' or log data before execution
        }

        // Postfix method (runs after the original method)
        static void Postfix(LanguageCode lang, ref Il2CppDict entries)
        {
            Melon<Test>.Logger.Msg("Exit createSheets with language " + lang);
            if (lang == LanguageCode.RU)
            {
                AddTranslation(entries, SheetTitle.ItemNames, "CustomBow", "Эльфийский Зеркальный Лук");
                AddTranslation(entries, SheetTitle.ItemNames, "MirrorOfElves", "Зеркало Эльфов");
                AddTranslation(entries, SheetTitle.ItemNames, "Amogus", "[FF0000]АМОГУС[-]");
                AddTranslation(entries, SheetTitle.ItemNames, "ExperiencePotion", "Зелье Опыта");
                AddTranslation(entries, SheetTitle.ItemNames, "RainbowRod", "[FF0000]Р[-][FF7F00]а[-][FFFF00]д[-][00FF00]у[-][00FFFF]ж[-][0000FF]н[-][8B00FF]ы[-][FF0000]й[-] [FF7F00]Ж[-][FFFF00]е[-][00FF00]з[-][00FFFF]л[-]");
                AddTranslation(entries, SheetTitle.ItemNames, "RainbowOre", "Радужный Минерал");
                AddTranslation(entries, SheetTitle.ItemNames, "SusSword", "Нож Предателя");

                AddTranslation(entries, SheetTitle.Items, "CustomBow", "Этот лук соджержит в себе частицу запретной магии [FF0000]Эльфийских Зеркал[-].\n\nПри выстреле из этого лука выбранная стрела копируется через небольшой промежуток времени три раза.");
                AddTranslation(entries, SheetTitle.Items, "MirrorOfElves", "Странный артефакт прошлого из далёких земель. По слухам, люди смотревшие на своё отражение в этом зеркале слишком долго, теряли рассудок.");
                AddTranslation(entries, SheetTitle.Items, "Amogus", "Among Us (с англ. — «Среди нас») — многопользовательская компьютерная игра, разработанная американской игровой студией Innersloth и выпущенная для устройств под управлением iOS и Android 15 июня 2018 года, а затем для компьютеров Windows 16 ноября 2018 года.");
                AddTranslation(entries, SheetTitle.Items, "ExperiencePotion", "Осторожно, концентрированный [FFFF00]ОПЫТ[-]!");
                AddTranslation(entries, SheetTitle.Items, "RainbowRod", "Этот посох обладает силой всех магических стихий!");
                AddTranslation(entries, SheetTitle.Items, "RainbowOre", "Необычный минерал, от него так и веет магией.");
                AddTranslation(entries, SheetTitle.Items, "SusSword", "[FF0000]You're SUS![-]");

                AddTranslation(entries, SheetTitle.ItemEffects, "Experience", "[FFFF00]+{0} Опыт[-]");
            }
            else
            {
                AddTranslation(entries, SheetTitle.ItemNames, "CustomBow", "Elven Mirror Bow");
                AddTranslation(entries, SheetTitle.ItemNames, "MirrorOfElves", "Elven Mirror");
                AddTranslation(entries, SheetTitle.ItemNames, "Amogus", "[FF0000]AMOGUS[-]");
                AddTranslation(entries, SheetTitle.ItemNames, "ExperiencePotion", "Experience Potion");
                AddTranslation(entries, SheetTitle.ItemNames, "RainbowRod", "[FF0000] R[-][FF7F00]a[-][FFFF00]i[-][00FF00]n[-][00FFFF]b[-][0000FF]o[-][8B00FF]w[-] [FF0000]R[-][FF7F00]o[-][FFFF00]d[-]");
                AddTranslation(entries, SheetTitle.ItemNames, "RainbowOre", "Rainbow Mineral");
                AddTranslation(entries, SheetTitle.ItemNames, "SusSword", "Imposter's Knife");

                AddTranslation(entries, SheetTitle.Items, "CustomBow", "This bow contains a fragment of the forbidden magic of the [FF0000]Elven Mirrors[-].\n\nWhen shooting, the selected arrow is copied three times in a short intervals.");
                AddTranslation(entries, SheetTitle.Items, "MirrorOfElves", "A strange ancient artifact from distant lands. Rumor has it that those who stared at their reflection in this mirror for too long lost their sanity.");
                AddTranslation(entries, SheetTitle.Items, "Amogus", "Among Us is a multiplayer video game developed by the American studio Innersloth, released for iOS and Android on June 15, 2018, and for Windows on November 16, 2018.");
                AddTranslation(entries, SheetTitle.Items, "ExperiencePotion", "Caution, concentrated [FFFF00]EXPERIENCE[-]!");
                AddTranslation(entries, SheetTitle.Items, "RainbowRod", "This staff wields the power of all magical elements!");
                AddTranslation(entries, SheetTitle.Items, "RainbowOre", "A peculiar mineral, radiating pure magic.");
                AddTranslation(entries, SheetTitle.Items, "SusSword", "[FF0000]You're SUS![-]");

                AddTranslation(entries, SheetTitle.ItemEffects, "Experience", "[FFFF00]+{0} Exp[-]");
            }
            // Add your custom logic after the method runs
        }

        private static void AddTranslation(Il2CppDict entries, SheetTitle sheet, string key, string value)
        {
            if (entries == null || !entries.TryGetValue(sheet, out var dict) || dict == null || dict.ContainsKey(key))
            {
                return;
            }
            dict.Add(key, value);
        }
    }
}