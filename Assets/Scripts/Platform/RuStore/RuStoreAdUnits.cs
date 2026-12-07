namespace Base.Platform.RuStore
{
    /// <summary>
    /// Рекламные блоки Яндекс Рекламы для Android-сборки.
    ///
    /// Свои блоки каждой игры вида R-M-XXXXXX-Y из кабинета Рекламной сети Яндекса (partner.yandex.ru):
    /// там заводится приложение и по блоку на каждый формат. В шаблоне GameBase здесь демо-блоки
    /// ("demo-interstitial-yandex", "demo-rewarded-yandex"): они не требуют регистрации и всегда отдают тестовую рекламу.
    /// Блоки ниже — «Зонк: Кости Фортуны» (приложение РСЯ 20451797), в шаблон не переносить.
    /// Пока доступ к приложению в РСЯ не подтверждён, они тоже отдают только тестовую рекламу.
    /// </summary>
    internal static class RuStoreAdUnits
    {
        public const string Interstitial = "R-M-20451797-1";
        public const string Rewarded = "R-M-20451797-2";
    }
}
