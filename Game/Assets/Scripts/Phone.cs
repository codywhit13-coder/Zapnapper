#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Runner.Game
{
    public enum Tap { Light = 0, Medium = 1, Heavy = 2, Soft = 3, Tick = 4, Success = 5, Failure = 6 }

    /// <summary>The iPhone's vibration and its Reduce Motion setting. Does nothing on a PC.</summary>
    public static class Phone
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void RunnerTap(int kind);
        [DllImport("__Internal")] private static extern void RunnerPrepare();
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] private static extern bool RunnerLessMotion();

        /// <summary>Wakes the vibration motor up early, so its first use does not cause a hitch.</summary>
        public static void Prepare() { RunnerPrepare(); }

        public static bool PrefersLessMotion { get { return RunnerLessMotion(); } }

        public static void Vibrate(Tap kind) { if (Choices.Vibration) RunnerTap((int)kind); }
#else
        public static bool PrefersLessMotion { get { return false; } }

        public static void Prepare() { }

        public static void Vibrate(Tap kind) { }
#endif
    }
}
