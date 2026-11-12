using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Zonk.Configs;
using Zonk.Presentation;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Звуки: ассет SoundConfig со звуками, выбранными автором (файлы — Art/Audio/Sfx, делает Tools/Audio/zonk_sfx.py).
    /// Строка события добавляется, только если её нет: ручные правки (клипы, громкость) не затираются.
    /// Новый выбранный звук — строка в SoundDefaults и файл в Sfx, затем меню Zonk/Setup/Sounds.
    /// </summary>
    public static partial class ZonkSetup
    {
        public const string SfxFolder = Root + "/Art/Audio/Sfx";

        /// <summary>Событие -> файлы в Art/Audio/Sfx (без .wav) и громкость. Выбор автора по прослушиванию.</summary>
        private static readonly (Sfx Sound, string[] Files, float Volume)[] SoundDefaults =
        {
            (Sfx.Click, new[] { "ui_click" }, 0.8f),                                 // 11.11: один щелчок (синтез «пластик»)
            (Sfx.WindowOpen, new[] { "ui_window_open" }, 0.7f),                     // 11.11
            (Sfx.Coin, new[] { "ui_coin" }, 1f),                                     // 11.11
            (Sfx.Tab, new[] { "ui_tab" }, 0.8f),                                     // 11.11: вкладка B2 (шелест)
            (Sfx.LevelUp, new[] { "reward_levelup" }, 0.9f),                         // 11.11: Magic Score 5
            (Sfx.Badge, new[] { "reward_badge" }, 0.9f),                             // 11.11: Shimmery Reward 5
            (Sfx.ChestOpen, new[] { "reward_chest" }, 0.9f),                         // 11.11: Kenney: защёлка, скрип, крышка + Bell Star
            (Sfx.ChestShake, new[] { "reward_chest_shake" }, 0.9f),                  // 11.11: Kenney Impact: доска и монеты
            // Гром (11.11: Thunder Sound Set Vol 1, запись 3) — не здесь: грузится с грозой (ZonkSetup.MoveThunderToStorms).
            (Sfx.ItemUnlocked, new[] { "reward_unlock" }, 0.9f),                     // 11.11: Retro Star 2
            (Sfx.Zonk, new[] { "match_zonk" }, 1f),                                  // 11.11: Casual Game Sounds 25
            (Sfx.Bank, new[] { "match_bank" }, 0.9f),                                // 11.11: Score Point 2
            (Sfx.Win, new[] { "match_win" }, 1f),                                    // 11.11: синтез «фанфара»
            (Sfx.Lose, new[] { "match_lose" }, 1f),                                  // 11.11: Casual Game Sounds 48
            (Sfx.HotDice, new[] { "match_hot" }, 1f),                                // 11.11: синтез «огонь» (временно, можно лучше)
            (Sfx.DiceRattle, new[] { "dice_rattle" }, 1f),                           // 11.11: Kenney dice-shake-2 (подложка, громкость — MatchFeelConfig)
            (Sfx.CupHit, Numbered("dice_cuphit", 8), 1f),                            // 11.11: удары из тряски, приглушённые
            (Sfx.DiceClack, Numbered("dice_table", 5), 1f),                          // 11.11: удары костей о стол
            (Sfx.DiceKeep, new[] { "dice_keep" }, 1f),                               // 11.11: мягкий удар кости
            (Sfx.Thud, new[] { "match_slam" }, 1f),                                  // 11.11: синтез «деревянный бум»
            (Sfx.Whoosh, new[] { "dice_whoosh" }, 1f),                               // 11.11: Kenney card-slide-5
        };

        /// <summary>Набор ударов: имя_1 … имя_count.</summary>
        private static string[] Numbered(string name, int count)
        {
            var files = new string[count];
            for (var i = 0; i < count; i++)
                files[i] = name + "_" + (i + 1);
            return files;
        }

        [MenuItem("Zonk/Setup/Sounds", priority = 7)]
        public static void BuildSoundMenu()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigsFolder + "/Game/GameConfig.asset");
            if (config == null)
            {
                Debug.LogError("[Zonk] GameConfig not found: run Zonk/Setup/Build Everything");
                return;
            }

            BuildSound(config);
            AssetDatabase.SaveAssets();
        }

        private static void BuildSound(GameConfig config)
        {
            var sound = Asset<SoundConfig>(ConfigsFolder + "/Game/Sound.asset", s => { });
            var added = new List<string>();
            foreach (var (sfx, files, volume) in SoundDefaults)
            {
                if (sound.Find(sfx) != null)
                    continue;

                var clips = new List<AudioClip>();
                foreach (var file in files)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "/" + file + ".wav");
                    if (clip != null)
                        clips.Add(clip);
                    else
                        Debug.LogWarning($"[Zonk] Sound file missing: {SfxFolder}/{file}.wav (Tools/Audio/zonk_sfx.py)");
                }

                if (clips.Count == 0)
                    continue;

                sound.Sounds.Add(new SoundConfig.Entry { Sound = sfx, Clips = clips.ToArray(), Volume = volume });
                added.Add(sfx.ToString());
            }

            if (added.Count > 0)
            {
                EditorUtility.SetDirty(sound);
                Debug.Log("[Zonk] Sounds added: " + string.Join(", ", added));
            }

            if (config.Sound == null)
            {
                config.Sound = sound;
                EditorUtility.SetDirty(config);
            }

            BuildMusic(sound);
        }
    }

    /// <summary>
    /// Импорт звуков игры (Art/Audio) под телефоны и браузер: моно, распаковка при загрузке (короткие звуки без задержки),
    /// Vorbis 70%. В WebGL Unity всё равно перекодирует в AAC. Музыке (длинной) потом нужен Streaming — отдельной папкой.
    /// Только при первом импорте файла: ручные правки в инспекторе (например, качество грома 30%) не затираются.
    /// </summary>
    public sealed class ZonkAudioImport : AssetPostprocessor
    {
        /// <summary>
        /// «Низкие» звуки без высоких частот (гром, стук, тряска, кулак, Зонк, поражение, шелест вкладки): 22 кГц —
        /// на слух то же, память и вес на Android вдвое меньше. Звонкое (монеты, награды, щелчок) — 44 кГц.
        /// В браузере выигрыш только в весе скачивания: WebAudio раскодирует под свою частоту.
        /// </summary>
        public static readonly string[] LowRate =
        {
            "weather_thunder", "match_slam", "match_zonk", "match_lose", "dice_cuphit", "dice_rattle", "dice_table",
            "dice_keep", "dice_whoosh", "ui_tab", "reward_chest_shake",
        };

        /// <summary>Длинные редкие звуки: на Android хранятся сжатыми и раскодируются при проигрывании (память ×10 меньше).</summary>
        public static readonly string[] CompressedInMemoryOnAndroid = { "weather_thunder" };

        public const int LowSampleRate = 22050;

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(ZonkSetup.Root + "/Art/Audio/") || !assetImporter.importSettingsMissing)
                return;

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            importer.loadInBackground = false;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            ApplyRules(importer, assetPath);
        }

        /// <summary>Частота и хранение на Android по имени файла. Качество сжатия не трогает (ручные правки остаются).</summary>
        public static bool ApplyRules(AudioImporter importer, string path)
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(path);
            var changed = false;
            var settings = importer.defaultSampleSettings;
            if (Matches(name, LowRate) && (settings.sampleRateSetting != AudioSampleRateSetting.OverrideSampleRate ||
                                           settings.sampleRateOverride != LowSampleRate))
            {
                settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                settings.sampleRateOverride = LowSampleRate;
                importer.defaultSampleSettings = settings;
                changed = true;
            }

            if (Matches(name, CompressedInMemoryOnAndroid))
            {
                var android = importer.ContainsSampleSettingsOverride("Android")
                    ? importer.GetOverrideSampleSettings("Android")
                    : importer.defaultSampleSettings;
                if (android.loadType != AudioClipLoadType.CompressedInMemory)
                {
                    android.loadType = AudioClipLoadType.CompressedInMemory;
                    importer.SetOverrideSampleSettings("Android", android);
                    changed = true;
                }
            }

            return changed;
        }

        private static bool Matches(string name, string[] prefixes)
        {
            foreach (var prefix in prefixes)
            {
                if (name.StartsWith(prefix))
                    return true;
            }

            return false;
        }

        /// <summary>Правила частоты и хранения для уже импортированных звуков игры (Art/Audio/Sfx).</summary>
        [MenuItem("Zonk/Setup/Optimize Sound Import", priority = 8)]
        public static void OptimizeMenu()
        {
            var count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { ZonkSetup.SfxFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is AudioImporter importer && ApplyRules(importer, path))
                {
                    importer.SaveAndReimport();
                    count++;
                }
            }

            Debug.Log($"[Zonk] Sound import optimized: {count} clips");
        }
    }
}
