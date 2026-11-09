#if UNITY_EDITOR
namespace Zonk.Utils
{
    /// <summary>
    /// Только редактор: снимки игры без человека (меню <c>Zonk/Debug/Capture Shots</c>). Включено — за местного игрока
    /// партии ходит ИИ с профилем по умолчанию. В сборку не попадает.
    /// </summary>
    public static class DebugAutopilot
    {
        public static bool Enabled;
    }
}
#endif
