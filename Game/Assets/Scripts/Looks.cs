using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// What the bolt, the thief and the wing can look like. Reaching goals opens new ones. Only for looks:
    /// nothing here changes how the game plays. The choice is remembered on the phone.
    /// </summary>
    public static class Looks
    {
        public const int Kinds = 3, Each = 5;
        public const int Bolt = 0, Outfit = 1, Wing = 2;
        public static readonly string[] KindNames = { "Bolt", "Outfit", "Wing" };

        public struct Look
        {
            public string Name;
            public int Goals;           // open after this many goals
            public Color Main, Second;  // bolt: its glow and its light. Outfit: coat and scarf. Wing: its two cloths
        }

        private static readonly Look[,] All =
        {
            {
                New("Storm blue", 0, 0x3C9CFF, 0x80BDFF), New("Violet", 2, 0xA24BFF, 0xBD8CFF), New("Emerald", 9, 0x22D68A, 0x74E0A6),
                New("Gold", 19, 0xFFB01E, 0xFFC870), New("Rose", 32, 0xFF4A92, 0xFF8CBF)
            },
            {
                New("Grey and red", 0, 0x5D574D, 0x991F17), New("Forest", 4, 0x35553B, 0xC08A2C), New("Midnight", 12, 0x2C3E68, 0x2E9C96),
                New("Plum", 23, 0x5E3358, 0xA9B2BE), New("Ivory", 38, 0xA39C8A, 0x26262C)
            },
            {
                New("Red sail", 0, 0x80261F, 0x857D6B), New("Teal", 6, 0x1C6E6C, 0x9A927C), New("Night", 15, 0x202C54, 0x9C7A34),
                New("Sunset", 27, 0xA8501E, 0x5C2A60), New("Golden", 45, 0xA87A1E, 0xA59C86)
            }
        };

        private static Look New(string name, int goals, int main, int second) { return new Look { Name = name, Goals = goals, Main = Rgb(main), Second = Rgb(second) }; }
        private static Color Rgb(int hex) { return new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, 1f); }

        private static readonly int[] Worn = { -1, -1, -1 };
        private static bool _remember = true;

        /// <summary>For checks on a PC: nothing is read or saved.</summary>
        public static void Forget() { _remember = false; for (int i = 0; i < Kinds; i++) Worn[i] = 0; }

        public static Look Get(int kind, int number) { return All[kind, number]; }

        /// <summary>The one in use.</summary>
        public static int Chosen(int kind)
        {
            if (Worn[kind] < 0) Worn[kind] = Mathf.Clamp(PlayerPrefs.GetInt("look-" + kind, 0), 0, Each - 1);
            return Worn[kind];
        }

        public static void Choose(int kind, int number)
        {
            Worn[kind] = number;
            if (!_remember) return;
            PlayerPrefs.SetInt("look-" + kind, number);
            PlayerPrefs.Save();
        }

        /// <summary>What opens on going from "before" goals to "after", or null.</summary>
        public static string Opened(int before, int after)
        {
            string names = null;
            for (int kind = 0; kind < Kinds; kind++)
                foreach (int i in new[] { 1, 2, 3, 4 })
                    if (All[kind, i].Goals > before && All[kind, i].Goals <= after)
                        names = (names == null ? "" : names + ", ") + All[kind, i].Name + " " + KindNames[kind].ToLowerInvariant();
            return names;
        }

        /// <summary>Goals still to go until something new opens, or 0 when everything is open.</summary>
        public static int ToGo(int reached)
        {
            int least = int.MaxValue;
            foreach (Look look in All) if (look.Goals > reached) least = Mathf.Min(least, look.Goals - reached);
            return least == int.MaxValue ? 0 : least;
        }
    }
}
