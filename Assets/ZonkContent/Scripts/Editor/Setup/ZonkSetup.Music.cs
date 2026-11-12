using UnityEditor;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Zonk.Configs;
using Zonk.Presentation;

namespace Zonk.Editor.Setup
{
    /// <summary>
    /// Фоновая музыка: трек каждой локации (выбор автора 12.11, страница Tools/Audio/listen_music.html).
    /// Файлы — паки Asset Store в Assets/AddedAssets/Music, в игру попадает только то, на что ссылается локация.
    /// Трек ставится в PrefabPayload.Music, только если там пусто: ручные правки (другой трек, громкость) не затираются.
    /// Каждый трек — свой пакет Addressables (группа MusicGroup): грузится вместе с локацией.
    /// Новый трек — строка в MusicDefaults, затем меню Zonk/Setup/Music.
    /// </summary>
    public static partial class ZonkSetup
    {
        public const string MusicPacksFolder = "Assets/AddedAssets/Music";
        public const string MusicGroup = "Zonk Audio";

        /// <summary>Запись грома: грузится вместе с грозой (LightningEffect.Thunder), а не со всеми звуками.</summary>
        public const string ThunderFile = SfxFolder + "/weather_thunder.wav";

        /// <summary>
        /// ID локации -> файл в AddedAssets/Music и громкость трека. Громкость выравнивает паки между собой
        /// по замеру RMS (самый тихий, Adventure Inn, — 1), общая — SoundConfig.MusicVolume.
        /// Ночные варианты — трек дневной локации (решение автора 11.11).
        /// </summary>
        private static readonly (string Location, string File, float Volume)[] MusicDefaults =
        {
            ("env_tavern", Tavern, 0.23f),
            ("env_tavern_night", Tavern, 0.23f),
            ("env_ship", "FC Pirate Music Pack Lite/Music/Adventure Inn Full Mix.wav", 1f),
            ("env_home", "Casual & Relaxing Game Music/Happy.wav", 0.35f),
            ("env_home_midnight", "Casual & Relaxing Game Music/Happy.wav", 0.35f),
            ("env_beach", "Fantasy Music FREE Pack/WAV/Town 1.wav", 0.32f),
            ("env_beach_sunset", "Fantasy Music FREE Pack/WAV/Town 1.wav", 0.32f),
            ("env_garden", "Casual & Relaxing Game Music/Forest.wav", 0.58f),
            ("env_attic", "Casual & Relaxing Game Music/Mystery.wav", 0.5f),
            ("env_basement", "Casual & Relaxing Game Music/Darkness.wav", 0.78f),
        };

        private const string Tavern = "Fantasy Tavern Music Pack/ChrisGruchacz_Fantasy_Tavern_Music_Pack/Music/Reveler's_Dance_60_second_loop.wav";

        /// <summary>Музыка тише на время важных звуков партии, чтобы их было слышно (доля громкости).</summary>
        private static readonly (Sfx Sound, float Duck)[] MusicDuckDefaults =
        {
            (Sfx.Zonk, 0.35f),
            (Sfx.Win, 0.3f),
            (Sfx.Lose, 0.3f),
            (Sfx.LevelUp, 0.4f),
        };

        [MenuItem("Zonk/Setup/Music", priority = 8)]
        public static void BuildMusicMenu()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigsFolder + "/Game/GameConfig.asset");
            if (config == null || config.Sound == null)
            {
                Debug.LogError("[Zonk] GameConfig or Sound not found: run Zonk/Setup/Build Everything");
                return;
            }

            BuildMusic(config.Sound);
            AssetDatabase.SaveAssets();
        }

        private static void BuildMusic(SoundConfig sound)
        {
            if (!sound.MusicDuckDefaultsApplied)
            {
                foreach (var (sfx, duck) in MusicDuckDefaults)
                {
                    var entry = sound.Find(sfx);
                    if (entry != null)
                        entry.MusicDuck = duck;
                }

                sound.MusicDuckDefaultsApplied = true;
                EditorUtility.SetDirty(sound);
            }

            var settings = AddressableSettings();
            var group = AddressableGroup(settings, MusicGroup);
            var assigned = 0;
            foreach (var item in FindAll<CosmeticItemConfig>(ConfigsFolder))
            {
                if (!(item.Payload is PrefabPayload payload))
                    continue;

                var row = FindMusicRow(item.Id);
                if (row < 0)
                    continue;

                var path = MusicPacksFolder + "/" + MusicDefaults[row].File;
                var guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid))
                {
                    Debug.LogWarning($"[Zonk] Music file missing: {path}");
                    continue;
                }

                if (AssetImporter.GetAtPath(path) is AudioImporter importer && ZonkMusicImport.Apply(importer))
                    importer.SaveAndReimport();

                // Трек в своём пакете: даже уже выставленный руками — чтобы он грузился по требованию.
                var entry = settings.CreateOrMoveEntry(guid, group, false, false);
                entry.address = "music/" + System.IO.Path.GetFileNameWithoutExtension(path);

                if (payload.HasMusic)
                    continue;

                payload.Music = new AssetReferenceT<AudioClip>(guid);
                payload.MusicVolume = MusicDefaults[row].Volume;
                EditorUtility.SetDirty(item);
                assigned++;
            }

            EditorUtility.SetDirty(settings);
            if (assigned > 0)
                Debug.Log($"[Zonk] Music assigned to locations: {assigned}");

            MoveThunderToStorms(sound, settings, group);
            BuildAmbience(settings, group);
        }

        // ---------- Фон окружения ----------

        /// <summary>Фон окружения: выбранные автором петли (zonk_ambience.py, страница listen_ambience.html).</summary>
        public const string AmbienceFolder = Root + "/Art/Audio/Ambience";

        /// <summary>
        /// ID локации -> петля в Art/Audio/Ambience (без .wav) и громкость. Выбор автора 12.11: таверна — очаг и бурчание
        /// разговоров, корабль — волны и редкий скрип, пляж — прибой и чайки, сад — ручей, птицы, лягушка, чердак — ветер
        /// и скрип балок, подвал — гул, капли, крыса, дом — очаг (часы — нет). Ночные: таверна и закат — со сверчками.
        /// </summary>
        private static readonly (string Location, string File, float Volume)[] AmbienceDefaults =
        {
            ("env_tavern", "amb_tavern", 1f),
            ("env_tavern_night", "amb_tavern_night", 1f),
            ("env_ship", "amb_ship", 1f),
            ("env_beach", "amb_beach", 1f),
            ("env_beach_sunset", "amb_beach_sunset", 1f),
            ("env_garden", "amb_garden", 1f),
            ("env_attic", "amb_attic", 1f),
            ("env_basement", "amb_basement", 1f),
            ("env_home", "amb_home", 1f),
            ("env_home_midnight", "amb_home_midnight", 1f),   // очаг и ливень по окну: у полуночи гроза без дождя-частиц
        };

        /// <summary>Профиль света с дождём (RainEffect) -> шум дождя: корабль — палуба, ровный дождь.</summary>
        private static readonly (string Profile, string File)[] RainDefaults =
        {
            ("Lighting_Ship", "amb_rain_ship"),
        };

        private const string DefaultRain = "amb_rain_ship";

        /// <summary>
        /// Петли фона — у локаций (PrefabPayload.Ambience), шум дождя — у дождя грозы (RainEffect.Sound). Ставится, только
        /// если там пусто. Каждая петля — свой пакет Addressables (группа Zonk Audio), импорт как у музыки (моно, Streaming).
        /// </summary>
        private static void BuildAmbience(
            UnityEditor.AddressableAssets.Settings.AddressableAssetSettings settings,
            UnityEditor.AddressableAssets.Settings.AddressableAssetGroup group)
        {
            var assigned = 0;
            foreach (var item in FindAll<CosmeticItemConfig>(ConfigsFolder))
            {
                if (!(item.Payload is PrefabPayload payload) || payload.HasAmbience)
                    continue;

                var row = System.Array.FindIndex(AmbienceDefaults, r => r.Location == item.Id);
                if (row < 0)
                    continue;

                var guid = AmbienceAsset(AmbienceDefaults[row].File, settings, group);
                if (guid == null)
                    continue;

                payload.Ambience = new AssetReferenceT<AudioClip>(guid);
                payload.AmbienceVolume = AmbienceDefaults[row].Volume;
                EditorUtility.SetDirty(item);
                assigned++;
            }

            foreach (var profile in FindAll<LightingProfileConfig>(ConfigsFolder))
            {
                if (profile.Effects == null)
                    continue;

                foreach (var effect in profile.Effects)
                {
                    if (!(effect is RainEffect rain) || (rain.Sound != null && rain.Sound.RuntimeKeyIsValid()))
                        continue;

                    var row = System.Array.FindIndex(RainDefaults, r => r.Profile == profile.name);
                    var guid = AmbienceAsset(row >= 0 ? RainDefaults[row].File : DefaultRain, settings, group);
                    if (guid == null)
                        continue;

                    rain.Sound = new AssetReferenceT<AudioClip>(guid);
                    EditorUtility.SetDirty(profile);
                    assigned++;
                }
            }

            if (assigned > 0)
                Debug.Log($"[Zonk] Ambience assigned: {assigned}");
        }

        /// <summary>Петля фона: настройки импорта, пакет Addressables; GUID или null (файла нет — предупреждение).</summary>
        private static string AmbienceAsset(string file,
            UnityEditor.AddressableAssets.Settings.AddressableAssetSettings settings,
            UnityEditor.AddressableAssets.Settings.AddressableAssetGroup group)
        {
            var path = AmbienceFolder + "/" + file + ".wav";
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(guid) || AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null)
            {
                Debug.LogWarning($"[Zonk] Ambience file missing: {path} (Tools/Audio/zonk_ambience.py --pick)");
                return null;
            }

            if (AssetImporter.GetAtPath(path) is AudioImporter importer && ZonkMusicImport.Apply(importer))
                importer.SaveAndReimport();

            var entry = settings.CreateOrMoveEntry(guid, group, false, false);
            entry.address = "ambience/" + file;
            return guid;
        }

        /// <summary>
        /// Гром — в грозы локаций (LightningEffect.Thunder, Addressables): в памяти только там, где идёт гроза.
        /// Из таблицы звуков (Sound.asset) запись убирается один раз, когда у всех гроз своя ссылка; ручные правки остаются.
        /// </summary>
        private static void MoveThunderToStorms(SoundConfig sound,
            UnityEditor.AddressableAssets.Settings.AddressableAssetSettings settings,
            UnityEditor.AddressableAssets.Settings.AddressableAssetGroup group)
        {
            var guid = AssetDatabase.AssetPathToGUID(ThunderFile);
            if (string.IsNullOrEmpty(guid))
                return;

            var entry = settings.CreateOrMoveEntry(guid, group, false, false);
            entry.address = "sfx/weather_thunder";

            var storms = 0;
            var withThunder = 0;
            foreach (var profile in FindAll<LightingProfileConfig>(ConfigsFolder))
            {
                if (profile.Effects == null)
                    continue;

                foreach (var effect in profile.Effects)
                {
                    if (!(effect is LightningEffect lightning))
                        continue;

                    storms++;
                    if (lightning.Thunder == null || !lightning.Thunder.RuntimeKeyIsValid())
                    {
                        lightning.Thunder = new AssetReferenceT<AudioClip>(guid);
                        EditorUtility.SetDirty(profile);
                    }

                    withThunder++;
                }
            }

            if (sound.ThunderMovedToStorms || storms == 0 || withThunder < storms)
                return;

            var row = sound.Find(Sfx.Thunder);
            if (row != null)
                row.Clips = new AudioClip[0];
            sound.ThunderMovedToStorms = true;
            EditorUtility.SetDirty(sound);
            Debug.Log($"[Zonk] Thunder moved to storms (on-demand loading): {storms}");
        }

        private static int FindMusicRow(string id)
        {
            for (var i = 0; i < MusicDefaults.Length; i++)
            {
                if (MusicDefaults[i].Location == id)
                    return i;
            }

            return -1;
        }
    }

    /// <summary>
    /// Импорт фоновой музыки под телефоны и браузер: моно (вдвое меньше веса и памяти, на динамике телефона разницы нет),
    /// Streaming (на Android в памяти только кусок трека), Vorbis 50%, грузится в фоне и не при запуске.
    /// В браузере Unity перекодирует в AAC. Ставится генератором (Zonk/Setup/Music) на треки, выбранные локациями.
    /// </summary>
    public static class ZonkMusicImport
    {
        public const float Quality = 0.5f;

        /// <summary>Выставить настройки; true — что-то поменялось (нужен reimport).</summary>
        public static bool Apply(AudioImporter importer)
        {
            var changed = false;
            if (!importer.forceToMono)
            {
                importer.forceToMono = true;
                changed = true;
            }

            if (!importer.loadInBackground)
            {
                importer.loadInBackground = true;
                changed = true;
            }

            var settings = importer.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.Streaming || settings.preloadAudioData ||
                settings.compressionFormat != AudioCompressionFormat.Vorbis)
            {
                settings.loadType = AudioClipLoadType.Streaming;
                settings.preloadAudioData = false;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = Quality;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings;
                changed = true;
            }

            return changed;
        }
    }
}
