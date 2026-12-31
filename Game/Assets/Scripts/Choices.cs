using UnityEngine;

namespace Runner.Game
{
    /// <summary>What the player has switched on or off. Remembered on the phone.</summary>
    public static class Choices
    {
        public static bool Music { get { return Get("music", true); } set { Set("music", value); } }
        public static bool Sound { get { return Get("sound", true); } set { Set("sound", value); } }
        public static bool Vibration { get { return Get("vibration", true); } set { Set("vibration", value); } }

        /// <summary>The first lesson has been played or skipped.</summary>
        public static bool Learned { get { return Get("learned", false); } set { Set("learned", value); } }

        /// <summary>No shaking, swooping or flickering. Starts as the iPhone's own Reduce Motion setting.</summary>
        public static bool Calm { get { return Get("calm", Phone.PrefersLessMotion); } set { Set("calm", value); } }

        private static readonly System.Collections.Generic.Dictionary<string, bool> Known = new System.Collections.Generic.Dictionary<string, bool>();

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: starts from a new phone's settings, and nothing it switches is remembered.</summary>
        public static void Forget(bool calm) { _remember = false; Known.Clear(); Known["calm"] = calm; }
#endif

        private static bool _remember = true;

        private static bool Get(string name, bool usual)
        {
            bool value;
            if (Known.TryGetValue(name, out value)) return value;
            value = _remember ? PlayerPrefs.GetInt(name, usual ? 1 : 0) != 0 : usual;
            Known[name] = value;
            return value;
        }

        private static void Set(string name, bool value)
        {
            Known[name] = value;
            if (!_remember) return;
            PlayerPrefs.SetInt(name, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
