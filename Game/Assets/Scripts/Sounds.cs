using System.Collections.Generic;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Music in three layers that always play together, plus every sound effect.
    /// The chase and glide layers are only turned up when they are needed.
    /// </summary>
    public sealed class Sounds
    {
        private const float MusicLoudness = 0.62f;

        // Steps up a cheerful scale, for sparks and rings taken one after another.
        private static readonly float[] Ladder = { 1f, 1.1225f, 1.2599f, 1.4983f, 1.6818f, 2f };

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly AudioSource[] _layers = new AudioSource[3];
        private readonly float[] _levels = new float[3];
        private readonly AudioSource[] _voices = new AudioSource[10];
        private readonly AudioSource _hum, _wind, _buttons;
        private int _next, _sparks, _rings, _step;
        private float _sinceSpark;
        private float _tried = -10f;

        /// <summary>For checks that run without a listener.</summary>
        public bool Silent;

        public Sounds(Transform root, Camera ear)
        {
            ear.gameObject.AddComponent<AudioListener>();
            var go = new GameObject("Sounds");
            go.transform.SetParent(root, false);
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Sound")) _clips[clip.name] = clip;
            string[] names = { "music", "music-chase", "music-glide" };
            for (int i = 0; i < 3; i++) _layers[i] = Source(go, names[i], true);
            for (int i = 0; i < _voices.Length; i++) _voices[i] = Source(go, null, false);
            _hum = Source(go, "hum", true);
            _wind = Source(go, "wind", true);
            _buttons = Source(go, null, false);
            _buttons.ignoreListenerPause = true;
        }

        private AudioSource Source(GameObject go, string clip, bool loop)
        {
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = loop;
            source.volume = 0f;
            if (clip != null) source.clip = _clips[clip];
            return source;
        }

        /// <summary>All three start at the same instant, so they stay in time with each other.</summary>
        private void StartMusic()
        {
            double at = AudioSettings.dspTime + 0.12;
            _tried = Time.realtimeSinceStartup;
            foreach (AudioSource layer in _layers)
            {
                layer.Stop();
                layer.PlayScheduled(at);
            }
            _hum.Play();
            _wind.Play();
        }

        public void Play(string name, float loudness = 1f, float pitch = 1f)
        {
            AudioClip clip;
            if (Silent || !Choices.Sound || !_clips.TryGetValue(name, out clip)) return;
            AudioSource voice = _voices[_next];
            _next = (_next + 1) % _voices.Length;
            voice.clip = clip;
            voice.volume = loudness;
            voice.pitch = pitch;
            voice.Play();
        }

        /// <summary>Button clicks are heard even while the game is paused.</summary>
        public void Click()
        {
            if (Silent || !Choices.Sound) return;
            _buttons.volume = 0.7f;
            _buttons.PlayOneShot(_clips["click"]);
        }

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: what is wrong with the sound, or nothing.</summary>
        public string Fault()
        {
            foreach (string name in new[] { "step1", "step2", "lane", "jump", "land", "slide", "spark", "near", "perfect", "full", "glide", "ring", "stumble",
                "grumble", "crash", "fall", "snatch", "gloat", "best", "click", "start", "hum", "wind", "thunder" })
                if (!_clips.ContainsKey(name)) return "sound is missing: " + name;
            foreach (AudioSource layer in _layers)
            {
                if (layer.clip.samples != _layers[0].clip.samples) return "music layers differ in length";
                if (!layer.isPlaying) return "music is not playing: " + layer.clip.name;
                if (Mathf.Abs(layer.timeSamples - _layers[0].timeSamples) > 2048) return "music layers are out of step";
            }
            return null;
        }
#endif

        public void Pause(bool paused) { AudioListener.pause = paused; }

        public void Begin()
        {
            Pause(false);
            _sparks = _rings = 0;
            foreach (AudioSource voice in _voices) voice.Stop();
        }

        public void Footstep(float speed)
        {
            _step ^= 1;
            Play(_step == 0 ? "step1" : "step2", 0.22f, 0.94f + 0.06f * (_step + speed / 20f));
        }

        public void React(StepEvents e)
        {
            if ((e & StepEvents.GlideStarted) != 0) { Play("glide"); _rings = 0; Phone.Vibrate(Tap.Heavy); }
            else if ((e & StepEvents.Jumped) != 0) Play("jump", 0.55f);
            if ((e & StepEvents.LaneChanged) != 0) Play("lane", 0.4f);
            if ((e & StepEvents.TurnAccepted) != 0) Play("lane", 0.6f, 0.75f);
            if ((e & StepEvents.Slid) != 0) Play("slide", 0.6f);
            if ((e & StepEvents.GlideEnded) != 0) { Play("land", 1f, 0.85f); Phone.Vibrate(Tap.Medium); }
            else if ((e & StepEvents.Landed) != 0) { Play("land", 0.55f); Phone.Vibrate(Tap.Soft); }
            if ((e & StepEvents.SparkTaken) != 0)
            {
                _sparks = _sinceSpark < 0.6f ? _sparks + 1 : 0;
                _sinceSpark = 0f;
                bool special = (e & (StepEvents.StormSparkTaken | StepEvents.BigSparkTaken)) != 0;
                Play("spark", special ? 0.8f : 0.5f, Ladder[Mathf.Min(_sparks, Ladder.Length - 1)] * (special ? 1.26f : 1f));
                Phone.Vibrate(special ? Tap.Light : Tap.Tick);
                if ((e & StepEvents.BigSparkTaken) != 0) { Play("ring", 0.9f, 0.8f); Phone.Vibrate(Tap.Success); }
            }
            if ((e & StepEvents.RingTaken) != 0) { Play("ring", 0.8f, Ladder[Mathf.Min(_rings++, Ladder.Length - 1)]); Phone.Vibrate(Tap.Medium); }
            if ((e & StepEvents.NearMiss) != 0) { Play("near", 0.8f); Phone.Vibrate(Tap.Medium); }
            if ((e & StepEvents.PerfectTurn) != 0) { Play("perfect", 0.8f); Phone.Vibrate(Tap.Medium); }
            if ((e & StepEvents.BoltFull) != 0) { Play("full"); Phone.Vibrate(Tap.Success); }
            if ((e & StepEvents.RingsRaised) != 0) { Play("full", 0.9f, 1.19f); Phone.Vibrate(Tap.Success); }
            if ((e & StepEvents.Stumbled) != 0) { Play("stumble"); Play("grumble", 0.8f); Phone.Vibrate(Tap.Heavy); }
        }

        public void Ended(RunEnd end)
        {
            Play(end == RunEnd.Crashed ? "crash" : end == RunEnd.CaughtByCloud ? "stumble" : "fall", 0.9f);
            Phone.Vibrate(Tap.Failure);
        }

        /// <summary>Call every frame. "chase" and "glide" say how much of those layers to hear; charge below 0 = no bolt hum.</summary>
        public void Mix(float music, float chase, float glide, float charge, float speed, float dt)
        {
            if (Silent) return;
            _sinceSpark += dt;
            // Starts the music, and starts it again if unplugging headphones stopped it.
            if (!AudioListener.pause && !_layers[0].isPlaying && Time.realtimeSinceStartup > _tried + 0.6f) StartMusic();
            float full = Choices.Music ? MusicLoudness : 0f;
            Level(_layers, 0, full * music * (1f - 0.35f * glide), dt * 1.5f);
            Level(_layers, 1, full * chase, dt * (chase > 0.1f ? 2.5f : 0.5f));
            Level(_layers, 2, full * glide, dt * 1.6f);
            float sound = Choices.Sound ? 1f : 0f;
            _hum.volume = Mathf.MoveTowards(_hum.volume, charge < 0f ? 0f : sound * Mathf.Lerp(0.0f, 0.17f, charge * charge) * (1f + 0.4f * Mathf.Clamp01(charge - 1f)), dt * 0.8f);
            _hum.pitch = Mathf.Lerp(0.75f, 1.25f, charge) + 0.25f * Mathf.Clamp01(charge - 1f);
            _wind.volume = Mathf.MoveTowards(_wind.volume, sound * (glide > 0.5f ? 0.55f : speed * 0.10f), dt * 1.2f);
            _wind.pitch = glide > 0.5f ? 1.15f : 0.85f + 0.2f * speed;
        }

        private void Level(AudioSource[] layers, int i, float to, float by)
        {
            _levels[i] = Mathf.MoveTowards(_levels[i], to, by);
            layers[i].volume = _levels[i];
        }
    }
}
