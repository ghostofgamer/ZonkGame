using UnityEditor;
using UnityEngine;
using Zenject;
using Zonk.Configs;
using Zonk.Progress;

namespace Zonk.Editor
{
    /// <summary>
    /// Проверка игры в редакторе: меню Zonk/Tools/Cheats. «Открыть всё» — галочка, работает и без игры (вещи магазина,
    /// главы, соперники, режимы открыты; сохранение не меняется). Остальное — во время игры (Play): монеты, энергия,
    /// сундуки, уровень — пишутся в сохранение, как настоящие награды. В сборке игры этого меню нет.
    /// </summary>
    public static class CheatsMenu
    {
        private const string Root = "Zonk/Tools/Cheats/";
        private const string UnlockAllPath = Root + "Unlock Everything";

        [MenuItem(UnlockAllPath, priority = 0)]
        private static void ToggleUnlockAll()
        {
            var value = !EditorPrefs.GetBool(DebugCheats.UnlockAllKey, false);
            EditorPrefs.SetBool(DebugCheats.UnlockAllKey, value);
            Menu.SetChecked(UnlockAllPath, value);
            Debug.Log("[Cheats] Unlock Everything: " + (value ? "ON" : "OFF") + " (reopen the window or menu to refresh)");
        }

        [MenuItem(UnlockAllPath, true)]
        private static bool ValidateUnlockAll()
        {
            Menu.SetChecked(UnlockAllPath, EditorPrefs.GetBool(DebugCheats.UnlockAllKey, false));
            return true;
        }

        private const string NoPurchasesPath = Root + "No Purchases (VK, RuStore)";

        [MenuItem(NoPurchasesPath, priority = 1)]
        private static void ToggleNoPurchases()
        {
            var value = !EditorPrefs.GetBool(DebugCheats.NoPurchasesKey, false);
            EditorPrefs.SetBool(DebugCheats.NoPurchasesKey, value);
            Menu.SetChecked(NoPurchasesPath, value);
            Debug.Log("[Cheats] No Purchases: " + (value ? "ON" : "OFF") + " (reopen the shop to refresh)");
        }

        [MenuItem(NoPurchasesPath, true)]
        private static bool ValidateNoPurchases()
        {
            Menu.SetChecked(NoPurchasesPath, EditorPrefs.GetBool(DebugCheats.NoPurchasesKey, false));
            return true;
        }

        // Горячие клавиши: F7 и F8, когда игра запущена.
        [MenuItem(Root + "Win Current Match _F7", priority = 10)]
        private static void WinMatch()
        {
            DebugCheats.RequestMatchResult(true);
        }

        [MenuItem(Root + "Lose Current Match _F8", priority = 11)]
        private static void LoseMatch()
        {
            DebugCheats.RequestMatchResult(false);
        }

        [MenuItem(Root + "Win Current Match _F7", true)]
        [MenuItem(Root + "Lose Current Match _F8", true)]
        private static bool ValidateMatchResult()
        {
            return Application.isPlaying;
        }

        [MenuItem(Root + "+10000 Coins", priority = 20)]
        private static void AddCoins()
        {
            if (TryResolve(out IWallet wallet, out var config) && config.Coins != null)
                wallet.Add(config.Coins, 10000);
        }

        [MenuItem(Root + "Refill Energy", priority = 21)]
        private static void RefillEnergy()
        {
            if (TryResolve(out IWallet wallet, out var config) && config.Energy != null)
            {
                var missing = wallet.CapOf(config.Energy) - wallet.Get(config.Energy);
                if (missing > 0)
                    wallet.Add(config.Energy, missing);
            }
        }

        [MenuItem(Root + "+5 Chests", priority = 22)]
        private static void AddChests()
        {
            if (!TryResolve(out IChestService chests, out _))
                return;

            for (var i = 0; i < 5 * chests.WinsPerChest; i++)
                chests.AddWin();
        }

        [MenuItem(Root + "+1 Player Level", priority = 23)]
        private static void LevelUp()
        {
            if (!TryResolve(out IPlayerLevel level, out _))
                return;

            level.GetProgress(level.Xp, out _, out var into, out var toNext);
            level.AddXp(toNext - into);
        }

        [MenuItem(Root + "+10 Player Levels", priority = 24)]
        private static void TenLevels()
        {
            for (var i = 0; i < 10; i++)
                LevelUp();
        }

        [MenuItem(Root + "+10000 Coins", true)]
        [MenuItem(Root + "Refill Energy", true)]
        [MenuItem(Root + "+5 Chests", true)]
        [MenuItem(Root + "+1 Player Level", true)]
        [MenuItem(Root + "+10 Player Levels", true)]
        private static bool ValidatePlaying()
        {
            return Application.isPlaying;
        }

        /// <summary>Сервис игры из ProjectContext (только во время игры).</summary>
        private static bool TryResolve<T>(out T service, out GameConfig config) where T : class
        {
            service = null;
            config = null;
            if (!Application.isPlaying || !ProjectContext.HasInstance)
                return false;

            var container = ProjectContext.Instance.Container;
            service = container.TryResolve<T>();
            config = container.TryResolve<GameConfig>();
            if (service == null || config == null)
            {
                Debug.LogWarning("[Cheats] Game services are not ready yet");
                return false;
            }

            return true;
        }
    }
}
