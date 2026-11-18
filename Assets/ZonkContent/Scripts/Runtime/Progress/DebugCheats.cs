namespace Zonk.Progress
{
    /// <summary>
    /// Проверка игры в редакторе (меню Zonk/Tools/Cheats): «Открыть всё» — все вещи магазина, главы, соперники и режимы
    /// считаются открытыми, сохранение игрока не меняется (выключил — всё как было). В сборке игры всегда выключено.
    /// Мгновенный конец партии есть и в тестовой сборке с define GAME_CHEATS (`Base/Build/Cheats/…`, ввод — CheatInput).
    /// </summary>
    public static class DebugCheats
    {
#if UNITY_EDITOR || GAME_CHEATS
        public const string UnlockAllKey = "Zonk.Cheats.UnlockAll";
        public const string NoPurchasesKey = "Zonk.Cheats.NoPurchases";

        /// <summary>Разрыв в очках при мгновенном конце партии: поражение покажет «Не хватило N очков».</summary>
        public const int ForcedMargin = 350;

        /// <summary>Мгновенная победа (true) или поражение текущей партии. Слушает MatchRunner, пока партия идёт.</summary>
        public static event System.Action<bool> MatchResultRequested;

        public static void RequestMatchResult(bool localWins)
        {
            MatchResultRequested?.Invoke(localWins);
        }
#endif

#if UNITY_EDITOR
        /// <summary>
        /// Заданные броски игрока для снимков магазина (ZonkShots -shotRolls): горячие кости и Зонк в кадре.
        /// Берутся, только если у режима нет своих (обучение); null — бросает ГСЧ. Только редактор.
        /// </summary>
        public static System.Collections.Generic.IReadOnlyList<System.Collections.Generic.IReadOnlyList<int>> ShotRolls;
#endif

        public static bool UnlockAll
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(UnlockAllKey, false);
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// «Без покупок» — магазин как на площадке без оплаты (VK, RuStore): вещи только за деньги скрыты, вкладки монет нет.
        /// Заглушка в редакторе покупки разрешает всегда, иначе это не проверить.
        /// </summary>
        public static bool NoPurchases
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(NoPurchasesKey, false);
#else
                return false;
#endif
            }
        }
    }
}
