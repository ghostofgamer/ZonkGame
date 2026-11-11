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
        }

        [Tooltip("Один и тот же звук не повторяется чаще (секунды): кнопка и код окна не дают двойной щелчок")]
        [Range(0f, 0.2f)] public float RepeatGuard = 0.06f;

        public List<Entry> Sounds = new List<Entry>();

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
