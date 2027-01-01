using UnityEngine;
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

        // Sign in with Apple, a question for a name, and a safe place for the key. The answers are asked for once a frame.
        [DllImport("__Internal")] private static extern void RunnerSignIn(string nonce);
        [DllImport("__Internal")] private static extern string RunnerSignInAnswer();
        [DllImport("__Internal")] private static extern void RunnerAskName(string say, string now);
        [DllImport("__Internal")] private static extern string RunnerNameAnswer();
        [DllImport("__Internal")] private static extern void RunnerKeep(string name, string value);
        [DllImport("__Internal")] private static extern string RunnerRecall(string name);
        [DllImport("__Internal")] private static extern void RunnerAppleButton(float x, float y, float width, float height);
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.I1)] private static extern bool RunnerAppleButtonTapped();

        /// <summary>Opens Apple's own sign-in sheet.</summary>
        public static void SignIn(string nonceHash) { RunnerSignIn(nonceHash); }
        /// <summary>Null while it is open, then "ok|card|code", "cancel" or "failed".</summary>
        public static string SignInAnswer() { return RunnerSignInAnswer(); }
        public static void AskName(string say, string now) { RunnerAskName(say, now); }
        /// <summary>Null while it is open, then the name, or nothing if the player changed their mind.</summary>
        public static string NameAnswer() { return RunnerNameAnswer(); }
        /// <summary>Saves something secret in the iPhone's keychain, or removes it with null.</summary>
        public static void Keep(string name, string value) { RunnerKeep(name, value); }
        public static string Recall(string name) { return RunnerRecall(name); }
        /// <summary>Shows Apple's own button here, in parts of the screen from its upper left corner. No width takes it away.</summary>
        public static void AppleButton(Rect at) { RunnerAppleButton(at.x, at.y, at.width, at.height); }
        public static bool AppleButtonTapped() { return RunnerAppleButtonTapped(); }
#else
        public static bool PrefersLessMotion { get { return false; } }

        public static void Prepare() { }

        public static void Vibrate(Tap kind) { }

        // On a PC a stand-in answers at once, for the checks. The test server knows it is not Apple.
        public static string TestPerson = "pc-player", TestName = "Storm Rider";
        private static string _signIn;
        private static int _codes;
        public static string LastSaid;

        public static void SignIn(string nonceHash) { _signIn = "ok|card:" + TestPerson + ":" + nonceHash + "|code:" + TestPerson + ":" + Time.realtimeSinceStartup + ":" + _codes++; }
        public static string SignInAnswer() { return _signIn; }
        public static void AskName(string say, string now) { LastSaid = say; }
        public static string NameAnswer() { string name = TestName; TestName = ""; return name; }
        public static void Keep(string name, string value) { }
        public static string Recall(string name) { return null; }
        public static void AppleButton(Rect at) { }
        public static bool AppleButtonTapped() { return false; }
#endif
    }
}
