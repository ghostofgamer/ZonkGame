using UnityEditor;
using Zonk.Configs;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Стаканы соперников: у каждого свой из стаканов магазина (новых моделей нет), по характеру, в одной главе
    /// без повторов. Раньше у всех, кроме Бо и Капитана, был стакан по умолчанию. Ставится только пустым
    /// (ручной выбор в ассете не затирается); грозная версия босса берёт стакан босса.
    /// </summary>
    public static partial class ZonkSetup
    {
        private static readonly (string opponent, string cup)[] OpponentCups =
        {
            // Глава 1, дом.
            ("vitya", "cup_wicker"), ("klava", "cup_clay"), ("petrovich", "cup_barrel"), ("semenych", "cup_leather"),
            ("agafya", "cup_stone"),
            // Глава 2, таверна (у Бо — деревянный, задан раньше).
            ("lutik", "cup_horn"), ("gustav", "cup_copper"), ("irma", "cup_bone"), ("zhora", "cup_goblet"),
            ("bo", "cup_wood"),
            // Глава 3, пляж.
            ("stepan", "cup_wicker"), ("zina", "cup_clay"), ("max", "cup_coconut"), ("efim", "cup_leather"),
            ("claw", "cup_crystal"),
            // Глава 4, корабль (у Капитана — золотой).
            ("pit", "cup_leather"), ("bart", "cup_barrel"), ("greta", "cup_crystal"), ("hook", "cup_horn"),
            ("captain", "cup_gold"),
            // Глава 5, сад.
            ("foma", "cup_clay"), ("miron", "cup_wicker"), ("lili", "cup_crystal"), ("alfred", "cup_copper"),
            ("rose", "cup_goblet"),
            // Глава 6, чердак.
            ("barsik", "cup_wicker"), ("agrippina", "cup_bone"), ("karl", "cup_copper"), ("serafim", "cup_wood"),
            ("tikhon", "cup_stone"),
            // Глава 7, подвал.
            ("twins", "cup_barrel"), ("glyba", "cup_stone"), ("voldemar", "cup_goblet"), ("nina", "cup_leather"),
            ("krot", "cup_clay"),
            // Глава 8, таверна ночью.
            ("erofey", "cup_leather"), ("aglaya", "cup_crystal"), ("gordeev", "cup_horn"), ("stavkin", "cup_gold"),
            ("madame", "cup_bone"),
            // Глава 9, бухта на закате.
            ("vetrov", "cup_horn"), ("zhemchugov", "cup_gold"), ("marta", "cup_barrel"), ("strogiy", "cup_stone"),
            ("sych", "cup_coconut"),
            // Глава 10, дом в полночь.
            ("jester", "cup_wicker"), ("karr", "cup_bone"), ("sudba", "cup_crystal"), ("arkhip", "cup_wood"),
            ("fortuna", "cup_gold"),
        };

        private static void AssignOpponentCups()
        {
            foreach (var (opponentId, cupId) in OpponentCups)
            {
                var cup = AssetDatabase.LoadAssetAtPath<CosmeticItemConfig>(ConfigsFolder + "/Cosmetics/Items/" + cupId + ".asset");
                if (cup == null)
                    continue;

                SetCupIfEmpty(OpponentAt(opponentId), cup);
                // Грозная версия босса — тем же стаканом.
                SetCupIfEmpty(OpponentAt(opponentId + "_dread"), cup);
            }

            AssetDatabase.SaveAssets();
        }

        private static void SetCupIfEmpty(OpponentConfig opponent, CosmeticItemConfig cup)
        {
            if (opponent == null || opponent.Cup != null)
                return;

            opponent.Cup = cup;
            EditorUtility.SetDirty(opponent);
        }
    }
}
