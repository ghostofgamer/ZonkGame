#if GAME_CHEATS
using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;
using Zonk.Progress;

namespace Zonk.Utils
{
    /// <summary>
    /// Только в тестовой сборке (define GAME_CHEATS, меню <c>Base/Build/Cheats/…</c>): мгновенный конец партии, чтобы
    /// проверять итоги, награды и прогресс на телефоне, не играя партию целиком.
    /// Победа — касание тремя пальцами или F7, поражение — четырьмя пальцами или F8. В выпуск не попадает.
    /// Каждый кадр ничего не выделяет.
    /// </summary>
    public sealed class CheatInput : IInitializable, ITickable
    {
        private int _maxFingers;

        public void Initialize()
        {
            Debug.LogWarning("[Zonk] CHEATS BUILD: 3 fingers / F7 — win, 4 fingers / F8 — lose. Not for release.");
        }

        public void Tick()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.f7Key.wasPressedThisFrame)
                    DebugCheats.RequestMatchResult(true);
                else if (keyboard.f8Key.wasPressedThisFrame)
                    DebugCheats.RequestMatchResult(false);
            }

            var touchscreen = Touchscreen.current;
            if (touchscreen == null)
                return;

            var fingers = 0;
            var touches = touchscreen.touches;
            for (var i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.isPressed)
                    fingers++;
            }

            // Решение — когда все пальцы отпущены: по пути к четырём пальцам касание проходит через три.
            if (fingers > _maxFingers)
                _maxFingers = fingers;

            if (fingers == 0 && _maxFingers > 0)
            {
                if (_maxFingers == 3)
                    DebugCheats.RequestMatchResult(true);
                else if (_maxFingers >= 4)
                    DebugCheats.RequestMatchResult(false);
                _maxFingers = 0;
            }
        }
    }
}
#endif
