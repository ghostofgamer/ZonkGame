using System;
using System.Collections.Generic;
using UnityEngine;
using Zonk.Presentation;

namespace Zonk.Configs
{
    /// <summary>
    /// Звуки игры: на каждое событие (Sfx) — один или несколько клипов и громкость. Несколько клипов играют
    /// вразнобой (не одинаковый щелчок подряд). Событие без строки или без клипов звучит синтезом из кода
    /// (ProceduralSounds) — заглушка, пока свой звук не выбран. Пробные варианты — Art/Audio/Trial, выбранные — Art/Audio/Sfx.
    /// </summary>
    [CreateAssetMenu(menuName = "Zonk/Sound Config", fileName = "Sound")]
    public sealed class SoundConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public Sfx Sound;

            [Tooltip("Клипы события. Несколько — играют вразнобой, без повтора подряд")]
            public AudioClip[] Clips = new AudioClip[0];

            [Tooltip("Громкость события (умножается на громкость в месте вызова)")]
            [Range(0f, 1f)] public float Volume = 1f;

            [Tooltip("Музыка на время звука: 1 — не трогать, 0.3 — тише до 30% (Зонк, победа, новый уровень)")]
            [Range(0f, 1f)] public float MusicDuck = 1f;
        }

        [Tooltip("Один и тот же звук не повторяется чаще (секунды): кнопка и код окна не дают двойной щелчок")]
        [Range(0f, 0.2f)] public float RepeatGuard = 0.06f;

        public List<Entry> Sounds = new List<Entry>();

        [Tooltip("Ползунок громкости -> громкость: ползунок в степени этого числа. 2 — середина ползунка на слух как половина " +
                 "(слух логарифмический), 1 — как есть")]
        [Range(1f, 3f)] public float VolumeCurve = 2f;

        /// <summary>Положение ползунка (0…1) -> множитель громкости.</summary>
        public float Curve(float slider) => slider <= 0f ? 0f : slider >= 1f ? 1f : Mathf.Pow(slider, VolumeCurve);

        [Header("Музыка (трек — у локации: PrefabPayload.Music)")]
        [Tooltip("Общая громкость музыки: тише звуков, чтобы не мешала")]
        [Range(0f, 1f)] public float MusicVolume = 0.45f;

        [Tooltip("Общая громкость фона окружения (очаг, волны, птицы, дождь): тише музыки. Ползунок — тот же, «Музыка»")]
        [Range(0f, 1f)] public float AmbienceVolume = 0.3f;

        [Tooltip("Переход между треками при смене локации (секунды)")]
        [Range(0f, 5f)] public float MusicCrossfade = 1.5f;

        [Tooltip("Первый трек после запуска нарастает (секунды)")]
        [Range(0f, 5f)] public float MusicFadeIn = 2.5f;

        [Tooltip("Как быстро музыка стихает под звук (секунды)")]
        [Range(0f, 1f)] public float MusicDuckAttack = 0.12f;

        [Tooltip("Как быстро музыка возвращается после звука (секунды)")]
        [Range(0f, 3f)] public float MusicDuckRelease = 1.2f;

        /// <summary>Генератор выставил приглушение музыки событиям (один раз, ручные правки не затираются).</summary>
        [HideInInspector] public bool MusicDuckDefaultsApplied;

        /// <summary>Генератор перенёс запись грома в грозы локаций (LightningEffect.Thunder): строка Thunder без клипов.</summary>
        [HideInInspector] public bool ThunderMovedToStorms;

        /// <summary>Строка события; нет — null. Без выделения памяти.</summary>
        public Entry Find(Sfx sound)
        {
            for (var i = 0; i < Sounds.Count; i++)
            {
                if (Sounds[i] != null && Sounds[i].Sound == sound)
                    return Sounds[i];
            }

            return null;
        }
    }
}
