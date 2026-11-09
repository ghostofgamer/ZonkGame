using NUnit.Framework;
using UnityEditor;
using Zonk.Progress;

namespace Zonk.Tests
{
    /// <summary>
    /// Читы редактора (Zonk/Tools/Cheats: «Открыть всё», «Без покупок») хранятся в EditorPrefs и действуют и на тесты:
    /// с включённым «Открыть всё» кампания и уровни считают всё открытым, и проверки «закрыто» падают. На время тестов
    /// читы выключаются, после — возвращаются как были.
    /// </summary>
    [SetUpFixture]
    public sealed class CheatsOffFixture
    {
        private bool _unlockAll;
        private bool _noPurchases;

        [OneTimeSetUp]
        public void TurnCheatsOff()
        {
            _unlockAll = EditorPrefs.GetBool(DebugCheats.UnlockAllKey, false);
            _noPurchases = EditorPrefs.GetBool(DebugCheats.NoPurchasesKey, false);
            EditorPrefs.SetBool(DebugCheats.UnlockAllKey, false);
            EditorPrefs.SetBool(DebugCheats.NoPurchasesKey, false);
        }

        [OneTimeTearDown]
        public void RestoreCheats()
        {
            EditorPrefs.SetBool(DebugCheats.UnlockAllKey, _unlockAll);
            EditorPrefs.SetBool(DebugCheats.NoPurchasesKey, _noPurchases);
        }
    }
}
