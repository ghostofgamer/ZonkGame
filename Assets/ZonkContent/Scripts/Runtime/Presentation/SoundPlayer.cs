using System.Collections.Generic;
using UnityEngine;
using Zenject;
using Zonk.Progress;

namespace Zonk.Presentation
{
    /// <summary>Звуки игры по имени.</summary>
    public enum Sfx
    {
        Click,
        DiceClack,
        DiceRattle,
        DiceKeep,
        Zonk,
        Bank,
        HotDice,
        Win,
        Lose,
        Coin,
        Thud,
        Whoosh,
        Thunder,
        // Новые — только в конец: в конфиге событие хранится числом.
        WindowOpen,
        Tab,
        LevelUp,
        Badge,
        ChestOpen,
        ItemUnlocked,
        CupHit,
        ChestShake,
    }

    /// <summary>
    /// Проигрывает звуки. Клипы и громкость событий — SoundConfig (GameConfig.Sound); событие без клипов
    /// синтезируется в коде (шум, тоны) — заглушка, пока свой звук не выбран. Поля Overrides — старый способ, для сцен.
    /// Один и тот же звук не звучит чаще SoundConfig.RepeatGuard: кнопка (UiPress) и код окна не дают двойной щелчок.
    /// </summary>
    public sealed class SoundPlayer : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Override
        {
            public Sfx Sound;
            public AudioClip Clip;
        }

        [SerializeField] private AudioSource _source;
        [SerializeField] private List<Override> _overrides = new List<Override>();

        [Tooltip("Фоновая музыка: приглушается на время звуков с SoundConfig.Entry.MusicDuck < 1. Пусто — не приглушать")]
        [SerializeField] private MusicPlayer _music;

        [Tooltip("Фон окружения: приглушается вместе с музыкой. Пусто — не приглушать")]
        [SerializeField] private MusicPlayer _ambience;

        private readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        private readonly Dictionary<Sfx, float> _lastPlayed = new Dictionary<Sfx, float>();
        private readonly Dictionary<Sfx, int> _lastClip = new Dictionary<Sfx, int>();
        private IGameSettings _settings;
        private Zonk.Configs.SoundConfig _config;

        private Base.Services.Saves.ISaveStore _saves;

        [Inject]
        public void Construct(IGameSettings settings, [InjectOptional] Zonk.Configs.GameConfig config,
            [InjectOptional] Base.Services.Saves.ISaveStore saves)
        {
            _saves = saves;
            _settings = settings;
            _config = config != null ? config.Sound : null;
        }

#if UNITY_EDITOR
        public void EditorSetup(AudioSource source, MusicPlayer music = null, MusicPlayer ambience = null)
        {
            _source = source;
            _music = music;
            _ambience = ambience;
        }
#endif

        /// <param name="pitch">Высота относительно записи (гром вдали — ниже); сверху добавляется случайный сдвиг pitchJitter.</param>
        public void Play(Sfx sound, float volume = 1f, float pitchJitter = 0.08f, float pitch = 1f)
        {
            var user = UserVolume;
            if (_source == null || user <= 0f)
                return;

            var now = Time.unscaledTime;
            if (_config != null && _config.RepeatGuard > 0f && _lastPlayed.TryGetValue(sound, out var last) &&
                now - last < _config.RepeatGuard)
                return;

            var entry = _config != null ? _config.Find(sound) : null;
            var clip = entry != null ? Pick(sound, entry.Clips) : null;
            if (clip != null)
                volume *= entry.Volume;
            else
                clip = Get(sound);
            if (clip == null)
                return;

            _lastPlayed[sound] = now;
            _source.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
            _source.PlayOneShot(clip, volume * user);
            if (entry != null && entry.MusicDuck < 1f)
                DuckLoops(entry.MusicDuck, clip.length);
        }

        /// <summary>
        /// Свой клип мимо таблицы событий (гром грозовой локации грузится вместе с грозой): громкость ползунка
        /// «Звуки» учитывается, повтор не ограничивается.
        /// </summary>
        public void PlayClip(AudioClip clip, float volume, float pitch = 1f, float musicDuck = 1f)
        {
            var user = UserVolume;
            if (_source == null || clip == null || user <= 0f)
                return;

            _source.pitch = pitch;
            _source.PlayOneShot(clip, volume * user);
            if (musicDuck < 1f)
                DuckLoops(musicDuck, clip.length);
        }

        /// <summary>Музыка и фон окружения тише на время важного звука.</summary>
        private void DuckLoops(float level, float hold)
        {
            if (_music != null)
                _music.Duck(level, hold);
            if (_ambience != null)
                _ambience.Duck(level, hold);
        }

        /// <summary>Громкость ползунка «Звуки» по кривой SoundConfig.VolumeCurve; 0 — звуки выключены.</summary>
        private float UserVolume
        {
            get
            {
                // До загрузки сохранения настроек ещё нет: звуки на полной громкости.
                if (_settings == null || (_saves != null && !_saves.IsLoaded))
                    return 1f;
                var slider = _settings.SoundVolume;
                return _config != null ? _config.Curve(slider) : slider * slider;
            }
        }

        /// <summary>Клип события из конфига: несколько — случайный, но не тот же, что прозвучал прошлым.</summary>
        private AudioClip Pick(Sfx sound, AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
                return null;
            if (clips.Length == 1)
                return clips[0];

            _lastClip.TryGetValue(sound, out var previous);
            var index = Random.Range(0, clips.Length - 1);
            if (index >= previous)
                index++;
            _lastClip[sound] = index;
            return clips[index];
        }

        private AudioClip Get(Sfx sound)
        {
            if (_clips.TryGetValue(sound, out var cached))
                return cached;

            AudioClip clip = null;
            foreach (var item in _overrides)
            {
                if (item.Sound == sound && item.Clip != null)
                    clip = item.Clip;
            }

            if (clip == null)
                clip = ProceduralSounds.Create(sound);

            _clips[sound] = clip;
            return clip;
        }
    }

    /// <summary>Синтез простых звуков. Заглушки до настоящих звуков, но уже дают отклик.</summary>
    public static class ProceduralSounds
    {
        private const int Rate = 22050;

        public static AudioClip Create(Sfx sound)
        {
            switch (sound)
            {
                case Sfx.Click: return Tone("click", 0.05f, 900f, 0.25f, 60f);
                case Sfx.DiceClack: return Noise("clack", 0.06f, 0.6f, 70f, 1);
                case Sfx.DiceRattle: return Noise("rattle", 0.7f, 0.35f, 8f, 14);
                case Sfx.DiceKeep: return Noise("keep", 0.05f, 0.4f, 90f, 1);
                case Sfx.Zonk: return Sweep("zonk", 0.6f, 220f, 70f, 0.6f);
                case Sfx.Bank: return Chord("bank", 0.35f, new[] { 523f, 659f }, 0.35f);
                case Sfx.HotDice: return Chord("hot", 0.5f, new[] { 523f, 659f, 784f, 1046f }, 0.3f);
                case Sfx.Win: return Chord("win", 0.9f, new[] { 523f, 659f, 784f, 1046f, 1318f }, 0.3f);
                case Sfx.Lose: return Sweep("lose", 0.8f, 330f, 150f, 0.4f);
                case Sfx.Coin: return Chord("coin", 0.25f, new[] { 988f, 1318f }, 0.3f);
                case Sfx.Thud: return Sweep("thud", 0.3f, 120f, 40f, 0.8f);
                case Sfx.Whoosh: return Whoosh("whoosh", 0.28f, 0.45f);
                case Sfx.Thunder: return Rumble("thunder", 2.4f, 0.8f);
                case Sfx.WindowOpen: return Whoosh("open", 0.2f, 0.25f);
                case Sfx.Tab: return Tone("tab", 0.04f, 1400f, 0.15f, 80f);
                case Sfx.LevelUp: return Chord("levelup", 0.9f, new[] { 523f, 659f, 784f, 1046f }, 0.3f);
                case Sfx.Badge: return Chord("badge", 0.4f, new[] { 784f, 1046f }, 0.3f);
                case Sfx.ChestOpen: return Chord("chest", 0.8f, new[] { 392f, 523f, 659f, 1046f }, 0.3f);
                case Sfx.ItemUnlocked: return Chord("unlock", 0.5f, new[] { 1046f, 1318f, 1568f }, 0.3f);
                case Sfx.CupHit: return Noise("cuphit", 0.05f, 0.4f, 110f, 1);
                case Sfx.ChestShake: return Noise("chestshake", 0.8f, 0.3f, 6f, 10);
                default: return null;
            }
        }

        private static AudioClip Noise(string name, float duration, float volume, float decay, int bursts)
        {
            var samples = new float[Mathf.CeilToInt(Rate * duration)];
            var random = new System.Random(name.GetHashCode());
            for (var b = 0; b < bursts; b++)
            {
                var start = bursts == 1 ? 0 : (int)(samples.Length * (b / (float)bursts + (float)random.NextDouble() * 0.04f));
                for (var i = start; i < samples.Length; i++)
                {
                    var t = (i - start) / (float)Rate;
                    var envelope = Mathf.Exp(-t * decay * (bursts > 1 ? 6f : 1f));
                    if (envelope < 0.01f)
                        break;
                    samples[i] += ((float)random.NextDouble() * 2f - 1f) * envelope * volume;
                }
            }

            return Build(name, samples);
        }

        /// <summary>Гром: «коричневый» шум (низкий гул) с быстрым нарастанием, раскатами и долгим затуханием.</summary>
        private static AudioClip Rumble(string name, float duration, float volume)
        {
            var samples = new float[Mathf.CeilToInt(Rate * duration)];
            var random = new System.Random(name.GetHashCode());
            var value = 0f;
            var peak = 0.0001f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)Rate;
                value = Mathf.Clamp(value + ((float)random.NextDouble() * 2f - 1f) * 0.05f, -1f, 1f) * 0.995f;
                var attack = Mathf.Clamp01(t / 0.06f);
                var roll = 0.75f + 0.25f * Mathf.Sin(t * 9f + Mathf.Sin(t * 2.3f) * 3f);
                samples[i] = value * attack * roll * Mathf.Exp(-t * 1.6f);
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
            }

            for (var i = 0; i < samples.Length; i++)
                samples[i] = samples[i] / peak * volume;
            return Build(name, samples);
        }

        /// <summary>«Вжух»: шум через простой фильтр, громкость нарастает и спадает, фильтр открывается к середине.</summary>
        private static AudioClip Whoosh(string name, float duration, float volume)
        {
            var samples = new float[Mathf.CeilToInt(Rate * duration)];
            var random = new System.Random(name.GetHashCode());
            var filtered = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)samples.Length;
                var envelope = Mathf.Sin(t * Mathf.PI);
                var cutoff = Mathf.Lerp(0.02f, 0.25f, envelope);
                filtered += (((float)random.NextDouble() * 2f - 1f) - filtered) * cutoff;
                samples[i] = filtered * envelope * volume * 2f;
            }

            return Build(name, samples);
        }

        private static AudioClip Tone(string name, float duration, float frequency, float volume, float decay)
        {
            var samples = new float[Mathf.CeilToInt(Rate * duration)];
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)Rate;
                samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Exp(-t * decay) * volume;
            }

            return Build(name, samples);
        }

        private static AudioClip Sweep(string name, float duration, float from, float to, float volume)
        {
            var samples = new float[Mathf.CeilToInt(Rate * duration)];
            var phase = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)samples.Length;
                phase += 2f * Mathf.PI * Mathf.Lerp(from, to, t) / Rate;
                samples[i] = Mathf.Sin(phase) * (1f - t) * volume;
            }

            return Build(name, samples);
        }

        private static AudioClip Chord(string name, float duration, float[] notes, float volume)
        {
            var samples = new float[Mathf.CeilToInt(Rate * duration)];
            var step = samples.Length / (notes.Length + 1);
            for (var n = 0; n < notes.Length; n++)
            {
                for (var i = n * step; i < samples.Length; i++)
                {
                    var t = (i - n * step) / (float)Rate;
                    samples[i] += Mathf.Sin(2f * Mathf.PI * notes[n] * t) * Mathf.Exp(-t * 5f) * volume / notes.Length * 2f;
                }
            }

            return Build(name, samples);
        }

        private static AudioClip Build(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
