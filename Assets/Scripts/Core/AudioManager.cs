using System;
using System.Collections.Generic;
using UnityEngine;

namespace Perimeter.Core
{
    /// <summary>
    /// Global Audio Manager & Procedural Sound Engine for Perimeter.
    /// Provides diegetic sound effects (axe chops, gunshots, trap snaps, alarm bells, mutant growls, footsteps)
    /// synthesized procedurally at runtime and manages 2D / 3D spatial playback.
    /// Ported directly from Godot's AudioManager.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private readonly Dictionary<string, AudioClip> soundCache = new Dictionary<string, AudioClip>();

        [Header("Audio Settings")]
        [SerializeField] private float masterVolume = 1.0f;
        [SerializeField] private float sfxVolume = 1.0f;
        [SerializeField] private float musicVolume = 0.8f;

        private AudioSource audioSource2D;
        private AudioSource ambienceSource;

        // Reusable 3D voices. Creating a GameObject + AudioSource per footstep,
        // shot or hit caused a steady stream of GC allocations and instantiate
        // spikes (especially painful on WebGL).
        private const int SfxPoolSize = 24;
        private AudioSource[] sfxPool;
        private int nextSfxIndex;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            audioSource2D = gameObject.AddComponent<AudioSource>();
            audioSource2D.spatialBlend = 0f; // 2D
            audioSource2D.playOnAwake = false;

            BuildSfxPool();
            InitProceduralSoundLibrary();
        }

        private void Start()
        {
            BuildAmbience();

            if (SettingsManager.Instance != null)
            {
                SetSfxVolume(SettingsManager.Instance.SFXVolume);
                SetMusicVolume(SettingsManager.Instance.MusicVolume);
            }
        }

        public void SetSfxVolume(float value)
        {
            sfxVolume = Mathf.Clamp01(value);
        }

        public void SetMusicVolume(float value)
        {
            musicVolume = Mathf.Clamp01(value);
            if (ambienceSource != null)
            {
                ambienceSource.volume = musicVolume * 0.22f;
            }
        }

        private void BuildAmbience()
        {
            GameObject ambience = new GameObject("AmbienceLoop");
            ambience.transform.SetParent(transform, false);

            ambienceSource = ambience.AddComponent<AudioSource>();
            ambienceSource.playOnAwake = false;
            ambienceSource.loop = true;
            ambienceSource.spatialBlend = 0f;
            ambienceSource.volume = musicVolume * 0.22f;
            ambienceSource.clip = SynthAmbientLoop();
            ambienceSource.Play();
        }

        private void BuildSfxPool()
        {
            sfxPool = new AudioSource[SfxPoolSize];

            var poolRoot = new GameObject("SFX3DPool");
            poolRoot.transform.SetParent(transform, false);
            poolRoot.hideFlags = HideFlags.DontSave;

            for (int i = 0; i < SfxPoolSize; i++)
            {
                var sourceGo = new GameObject($"SFX3D_{i:00}");
                sourceGo.transform.SetParent(poolRoot.transform, false);
                sourceGo.hideFlags = HideFlags.DontSave;

                var source = sourceGo.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.minDistance = 3f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.dopplerLevel = 0f;
                sfxPool[i] = source;
            }
        }

        public void PlaySFX3D(string soundName, Vector3 worldPos, float volume = 1.0f, float maxDistance = 35.0f)
        {
            // Audio sources cannot auto-destroy in edit mode and would leave
            // SFX_* objects in the scene. They are only meaningful in play.
            if (!Application.isPlaying) return;

            if (!soundCache.TryGetValue(soundName, out AudioClip clip))
                return;

            AudioSource source = TakeSfxVoice();
            if (source == null) return;

            source.Stop();
            source.transform.position = worldPos;
            source.clip = clip;
            source.volume = volume * sfxVolume * masterVolume;
            source.maxDistance = Mathf.Max(1f, maxDistance);
            source.pitch = 0.94f + UnityEngine.Random.value * 0.12f;
            source.Play();
        }

        private AudioSource TakeSfxVoice()
        {
            if (sfxPool == null) return null;

            // Prefer a free voice; if the mix is saturated, steal the oldest
            // slot in the ring so a raid can never go silent.
            for (int i = 0; i < SfxPoolSize; i++)
            {
                int index = (nextSfxIndex + i) % SfxPoolSize;
                AudioSource candidate = sfxPool[index];
                if (candidate != null && !candidate.isPlaying)
                {
                    nextSfxIndex = (index + 1) % SfxPoolSize;
                    return candidate;
                }
            }

            AudioSource fallback = sfxPool[nextSfxIndex];
            nextSfxIndex = (nextSfxIndex + 1) % SfxPoolSize;
            return fallback;
        }

        public void PlaySFX2D(string soundName, float volume = 1.0f)
        {
            if (!soundCache.TryGetValue(soundName, out AudioClip clip))
                return;

            audioSource2D.PlayOneShot(clip, volume * sfxVolume * masterVolume);
        }

        public AudioClip GetClip(string soundName)
        {
            soundCache.TryGetValue(soundName, out AudioClip clip);
            return clip;
        }

        #region Procedural Audio Synthesizer
        private void InitProceduralSoundLibrary()
        {
            soundCache["chop"] = SynthAxeChop();
            soundCache["gunshot"] = SynthGunshot();
            soundCache["trap_snap"] = SynthTrapSnap();
            soundCache["alarm_bell"] = SynthAlarmBell();
            soundCache["mutant_growl"] = SynthMutantGrowl();
            soundCache["footstep"] = SynthFootstep();

            RegisterEquipmentSounds();

            Debug.Log($"[AudioManager] Procedural sound library initialized ({soundCache.Count} audio effects synthesized).");
        }

        private void RegisterEquipmentSounds()
        {
            AddSynth("swing", 0.20f, t =>
            {
                float env = Mathf.Exp(-t * 26f);
                return (UnityEngine.Random.value * 2f - 1f) * env * 0.32f;
            });

            AddSynth("player_hurt", 0.38f, t =>
            {
                float env = Mathf.Exp(-t * 9f);
                float thud = Mathf.Sin(t * Mathf.PI * 2f * (115f - t * 55f)) * 0.45f;
                float grit = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 34f) * 0.35f;
                return (thud + grit) * env;
            });

            AddSynth("swing_heavy", 0.30f, t =>
            {
                float env = Mathf.Exp(-t * 14f);
                float low = Mathf.Sin(t * Mathf.PI * 2f * 90f) * 0.4f;
                return (low + (UnityEngine.Random.value * 2f - 1f) * 0.25f) * env;
            });

            AddSynth("bow_draw", 0.55f, t =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.55f) * Mathf.PI);
                float creak = Mathf.Sin(t * Mathf.PI * 2f * (110f + t * 30f)) * 0.18f;
                float scrape = (UnityEngine.Random.value * 2f - 1f) * 0.09f;
                return (creak + scrape) * env;
            });

            AddSynth("bow_release", 0.32f, t =>
            {
                float env = Mathf.Exp(-t * 18f);
                float twang = Mathf.Sin(t * Mathf.PI * 2f * 190f) * 0.55f +
                              Mathf.Sin(t * Mathf.PI * 2f * 380f) * 0.25f;
                float whoosh = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 30f) * 0.4f;
                return (twang + whoosh) * env;
            });

            AddSynth("bow_empty", 0.12f, t =>
            {
                float env = Mathf.Exp(-t * 55f);
                return (UnityEngine.Random.value * 2f - 1f) * env * 0.3f;
            });

            AddSynth("arrow_stick", 0.18f, t =>
            {
                float env = Mathf.Exp(-t * 36f);
                float thud = Mathf.Sin(t * Mathf.PI * 2f * 140f) * 0.6f;
                float crack = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 80f) * 0.7f;
                return (thud + crack) * env;
            });

            AddSynth("bolt_stick", 0.18f, t =>
            {
                float env = Mathf.Exp(-t * 30f);
                float thud = Mathf.Sin(t * Mathf.PI * 2f * 95f) * 0.8f;
                return thud * env;
            });

            AddSynth("arrow_pick", 0.22f, t =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.22f) * Mathf.PI);
                return (UnityEngine.Random.value * 2f - 1f) * env * 0.22f +
                       Mathf.Sin(t * Mathf.PI * 2f * 260f) * env * 0.15f;
            });

            AddSynth("arrow_ricochet", 0.20f, t =>
            {
                float env = Mathf.Exp(-t * 26f);
                float ping = Mathf.Sin(t * Mathf.PI * 2f * 1150f) * 0.35f +
                             Mathf.Sin(t * Mathf.PI * 2f * 1720f) * 0.20f;
                float tick = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 70f) * 0.55f;
                return (ping + tick) * env;
            });

            AddSynth("crossbow_fire", 0.55f, t =>
            {
                float env = Mathf.Exp(-t * 11f);
                float thump = Mathf.Sin(t * Mathf.PI * 2f * (90f - t * 50f)) * 0.8f;
                float snap = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 55f) * 0.9f;
                return (thump + snap) * env;
            });

            AddSynth("crossbow_crank", 0.75f, t =>
            {
                float click = 0f;
                for (int i = 0; i < 5; i++)
                {
                    float start = i * 0.13f;
                    if (t >= start && t < start + 0.05f)
                        click += Mathf.Sin((t - start) * Mathf.PI * 2f * 700f) * Mathf.Exp(-(t - start) * 60f);
                }
                return click * 0.5f;
            });

            AddSynth("crossbow_load", 0.14f, t =>
            {
                float env = Mathf.Exp(-t * 45f);
                return Mathf.Sin(t * Mathf.PI * 2f * 420f) * env * 0.5f;
            });

            AddSynth("crossbow_ready", 0.16f, t =>
            {
                float env = Mathf.Exp(-t * 30f);
                return (Mathf.Sin(t * Mathf.PI * 2f * 620f) * 0.4f +
                        (UnityEngine.Random.value * 2f - 1f) * 0.15f) * env;
            });

            AddSynth("crossbow_empty", 0.12f, t =>
            {
                float env = Mathf.Exp(-t * 55f);
                return (UnityEngine.Random.value * 2f - 1f) * env * 0.3f;
            });

            AddSynth("fishing_cast", 0.34f, t =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.34f) * Mathf.PI);
                return (UnityEngine.Random.value * 2f - 1f) * env * 0.25f;
            });

            AddSynth("splash", 0.55f, t =>
            {
                float env = Mathf.Exp(-t * 7f);
                float water = (UnityEngine.Random.value * 2f - 1f) * 0.55f;
                float bloop = Mathf.Sin(t * Mathf.PI * 2f * (180f - t * 80f)) * 0.25f;
                return (water + bloop) * env;
            });

            AddSynth("fish_bite", 0.26f, t =>
            {
                float env = Mathf.Exp(-t * 18f);
                float plop = Mathf.Sin(t * Mathf.PI * 2f * 140f) * 0.5f;
                float splash = (UnityEngine.Random.value * 2f - 1f) * 0.2f;
                return (plop + splash) * env;
            });

            AddSynth("fish_hook", 0.34f, t =>
            {
                float env = Mathf.Exp(-t * 9f);
                float line = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 40f) * 0.7f;
                float plop = Mathf.Sin(t * Mathf.PI * 2f * 110f) * 0.3f;
                return (line + plop) * env;
            });

            AddSynth("fishing_reel", 0.16f, t =>
            {
                float env = Mathf.Exp(-t * 40f);
                return Mathf.Sin(t * Mathf.PI * 2f * 900f) * env * 0.2f;
            });

            AddSynth("fish_catch", 0.85f, t =>
            {
                float env = Mathf.Exp(-t * 3.2f);
                float thrash = (UnityEngine.Random.value * 2f - 1f) * 0.3f;
                float chime = Mathf.Sin(t * Mathf.PI * 2f * 620f) * 0.18f +
                              Mathf.Sin(t * Mathf.PI * 2f * 930f) * 0.12f;
                return (thrash + chime) * env;
            });

            AddSynth("fish_nibble", 0.11f, t =>
            {
                float env = Mathf.Exp(-t * 36f);
                float plop = Mathf.Sin(t * Mathf.PI * 2f * (210f - t * 90f)) * 0.35f;
                float tick = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 90f) * 0.25f;
                return (plop + tick) * env;
            });

            AddSynth("fish_struggle", 0.48f, t =>
            {
                float env = Mathf.Exp(-t * 6f);
                float thrash = (UnityEngine.Random.value * 2f - 1f) * 0.55f;
                float slap = Mathf.Sin(t * Mathf.PI * 2f * (95f + Mathf.Sin(t * 40f) * 25f)) * 0.35f;
                return (thrash + slap) * env * 0.7f;
            });

            AddSynth("line_snap", 0.30f, t =>
            {
                float env = Mathf.Exp(-t * 22f);
                float twang = Mathf.Sin(t * Mathf.PI * 2f * (330f - t * 220f)) * 0.7f;
                float crack = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 80f) * 0.6f;
                return (twang + crack) * env;
            });

            AddSynth("fish_trophy", 1.35f, t =>
            {
                // Rising four-note arpeggio with a soft bell tail.
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                float sum = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float start = i * 0.16f;
                    if (t < start) continue;
                    float local = t - start;
                    float env = Mathf.Exp(-local * 3.6f) * Mathf.Clamp01(local * 40f);
                    sum += Mathf.Sin(local * Mathf.PI * 2f * notes[i]) * env * 0.22f;
                }
                return sum;
            });

            AddSynth("tree_fall", 0.95f, t =>
            {
                float env = Mathf.Exp(-t * 2.2f);
                float creak = Mathf.Sin(t * Mathf.PI * 2f * (70f - t * 30f)) * 0.4f +
                              (UnityEngine.Random.value * 2f - 1f) * 0.25f;
                return creak * env;
            });

            AddSynth("tree_crash", 1.1f, t =>
            {
                float env = Mathf.Exp(-t * 4.0f);
                float boom = Mathf.Sin(t * Mathf.PI * 2f * (55f - t * 20f)) * 0.8f;
                float leaves = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 9f) * 0.35f;
                return (boom + leaves) * env;
            });

            AddSynth("bird_chirp", 0.42f, t =>
            {
                float env = Mathf.Exp(-t * 4f);
                float f = 2200f + Mathf.Sin(t * 45f) * 600f;
                return Mathf.Sin(t * Mathf.PI * 2f * f) * env * 0.22f;
            });
        }

        private AudioClip SynthAmbientLoop()
        {
            const int rate = 22050;
            const float duration = 20f;
            int totalSamples = (int)(rate * duration);
            float[] data = new float[totalSamples];

            float filteredNoise = 0f;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / rate;

                // Filtered noise reads as distant wind; the low sines add a
                // cold taiga drone without masking the gameplay SFX.
                filteredNoise = Mathf.Lerp(
                    filteredNoise,
                    UnityEngine.Random.value * 2f - 1f,
                    0.012f);

                float wind = filteredNoise * (0.20f + 0.05f * Mathf.Sin(t * 0.37f));
                float drone = Mathf.Sin(t * Mathf.PI * 2f * 55f) * 0.05f +
                              Mathf.Sin(t * Mathf.PI * 2f * 82.5f) * 0.025f;

                float fade = Mathf.Clamp01(t / 1.2f) *
                             Mathf.Clamp01((duration - t) / 1.2f);

                data[i] = Mathf.Clamp((wind + drone) * fade * 0.6f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("ambience_taiga", totalSamples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void AddSynth(string name, float duration, Func<float, float> generator)
        {
            int rate = 22050;
            int totalSamples = Mathf.Max(1, (int)(rate * duration));
            float[] data = new float[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / rate;
                data[i] = Mathf.Clamp(generator(t), -1.0f, 1.0f);
            }

            AudioClip clip = AudioClip.Create(name, totalSamples, 1, rate, false);
            clip.SetData(data, 0);
            soundCache[name] = clip;
        }

        private AudioClip SynthAxeChop()
        {
            int rate = 22050;
            float dur = 0.28f;
            int totalSamples = (int)(rate * dur);
            float[] data = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Exp(-t * 22.0f);
                float tone = Mathf.Sin(t * Mathf.PI * 2f * 110.0f) * 0.6f + Mathf.Sin(t * Mathf.PI * 2f * 220.0f) * 0.4f;
                float click = (UnityEngine.Random.value * 2.0f - 1.0f) * Mathf.Exp(-t * 80.0f) * 0.5f;
                data[i] = Mathf.Clamp((tone * 0.6f + click) * env, -1.0f, 1.0f);
            }

            AudioClip clip = AudioClip.Create("chop", totalSamples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthGunshot()
        {
            int rate = 22050;
            float dur = 0.65f;
            int totalSamples = (int)(rate * dur);
            float[] data = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / rate;
                float noise = UnityEngine.Random.value * 2.0f - 1.0f;
                float boom = Mathf.Sin(t * Mathf.PI * 2f * (80.0f - t * 60.0f));
                float env = Mathf.Exp(-t * 8.0f);
                float crack = Mathf.Exp(-t * 45.0f) * 1.5f;
                data[i] = Mathf.Clamp((noise * crack + boom * 0.7f) * env, -1.0f, 1.0f);
            }

            AudioClip clip = AudioClip.Create("gunshot", totalSamples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthTrapSnap()
        {
            int rate = 22050;
            float dur = 0.35f;
            int totalSamples = (int)(rate * dur);
            float[] data = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / rate;
                float ping = Mathf.Sin(t * Mathf.PI * 2f * 780.0f) * Mathf.Exp(-t * 14.0f) +
                             Mathf.Sin(t * Mathf.PI * 2f * 1420.0f) * Mathf.Exp(-t * 28.0f);
                float slam = (UnityEngine.Random.value * 2.0f - 1.0f) * Mathf.Exp(-t * 60.0f);
                data[i] = Mathf.Clamp(ping * 0.65f + slam * 0.6f, -1.0f, 1.0f);
            }

            AudioClip clip = AudioClip.Create("trap_snap", totalSamples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthAlarmBell()
        {
            int rate = 22050;
            float dur = 1.8f;
            int totalSamples = (int)(rate * dur);
            float[] data = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / rate;
                float strike = Mathf.Exp(-t * 2.8f);
                float chime = Mathf.Sin(t * Mathf.PI * 2f * 440.0f) * 0.5f +
                              Mathf.Sin(t * Mathf.PI * 2f * 880.0f) * 0.3f +
                              Mathf.Sin(t * Mathf.PI * 2f * 1320.0f) * 0.2f;
                data[i] = Mathf.Clamp(chime * strike, -1.0f, 1.0f);
            }

            AudioClip clip = AudioClip.Create("alarm_bell", totalSamples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthMutantGrowl()
        {
            int rate = 22050;
            float dur = 0.95f;
            int totalSamples = (int)(rate * dur);
            float[] data = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Sin(t / dur * Mathf.PI);
                float basePitch = 75.0f + Mathf.Sin(t * 18.0f) * 25.0f;
                float sub = Mathf.Sin(t * Mathf.PI * 2f * basePitch);
                float rasp = (UnityEngine.Random.value * 2.0f - 1.0f) * 0.35f;
                data[i] = Mathf.Clamp((sub * 0.7f + rasp) * env, -1.0f, 1.0f);
            }

            AudioClip clip = AudioClip.Create("mutant_growl", totalSamples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip SynthFootstep()
        {
            int rate = 22050;
            float dur = 0.14f;
            int totalSamples = (int)(rate * dur);
            float[] data = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Exp(-t * 32.0f);
                float rustle = (UnityEngine.Random.value * 2.0f - 1.0f) * env * 0.4f;
                data[i] = Mathf.Clamp(rustle, -1.0f, 1.0f);
            }

            AudioClip clip = AudioClip.Create("footstep", totalSamples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
        #endregion
    }
}
