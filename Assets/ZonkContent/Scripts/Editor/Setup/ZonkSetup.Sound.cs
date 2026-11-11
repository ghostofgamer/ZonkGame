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
            (Sfx.Thunder, new[] { "weather_thunder" }, 1f),                          // 11.11: Thunder Sound Set Vol 1, запись 3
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
        }
    }

    /// <summary>
    /// Импорт звуков игры (Art/Audio) под телефоны и браузер: моно, распаковка при загрузке (короткие звуки без задержки),
    /// Vorbis 70%. В WebGL Unity всё равно перекодирует в AAC. Музыке (длинной) потом нужен Streaming — отдельной папкой.
    /// </summary>
    public sealed class ZonkAudioImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(ZonkSetup.Root + "/Art/Audio/"))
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
        }
    }
}
