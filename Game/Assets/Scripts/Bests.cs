using System.Globalization;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// The longest runs on this phone: one for practice, and one for the week of the latest weekly run.
    /// The weekly one also belongs to the course and the settings it was run with, because it means nothing on another.
    /// </summary>
    public sealed class Bests
    {
        private const string PracticeKey = "best-metres", WeekKey = "week-best", WeekNameKey = "week-best-of", WeekPlaceKey = "week-best-place";

        private readonly string _rules;
        private readonly bool _remember;
        private string _weekName;
        private int _week, _weekPlace;

        public int Practice { get; private set; }

        /// <summary>With "remember" off nothing is read or saved, for checks on a PC.</summary>
        public Bests(Settings settings, bool remember)
        {
            _rules = settings.Fingerprint.ToString("x16", CultureInfo.InvariantCulture);
            _remember = remember;
            if (!remember) return;
            Practice = PlayerPrefs.GetInt(PracticeKey, 0);
            _week = PlayerPrefs.GetInt(WeekKey, 0);
            _weekPlace = PlayerPrefs.GetInt(WeekPlaceKey, 0);
            _weekName = PlayerPrefs.GetString(WeekNameKey, "");
        }

        /// <summary>The best run of a week, or 0 if there is none yet.</summary>
        public int Week(long week, ulong seed) { return _weekName == Name(week, seed) ? _week : 0; }

        /// <summary>How far along the course the week's best run ended, without its ring metres. 0 if there is none.</summary>
        public int WeekPlace(long week, ulong seed) { return _weekName == Name(week, seed) ? _weekPlace : 0; }

        /// <summary>Notes a finished weekly run and where it ended. True if it is the best of its week.</summary>
        public bool TryWeek(long week, ulong seed, int metres, int place)
        {
            if (metres <= Week(week, seed)) return false;
            _week = metres;
            _weekPlace = place;
            _weekName = Name(week, seed);
            if (!_remember) return true;
            PlayerPrefs.SetInt(WeekKey, _week);
            PlayerPrefs.SetInt(WeekPlaceKey, _weekPlace);
            PlayerPrefs.SetString(WeekNameKey, _weekName);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Notes a finished practice run. True if it is the best so far.</summary>
        public bool TryPractice(int metres)
        {
            if (metres <= Practice) return false;
            Practice = metres;
            if (!_remember) return true;
            PlayerPrefs.SetInt(PracticeKey, metres);
            PlayerPrefs.Save();
            return true;
        }

        private string Name(long week, ulong seed)
        {
            string name = week.ToString(CultureInfo.InvariantCulture) + "|" + _rules;
            return seed == Weekly.Seed(week) ? name : name + "|" + seed.ToString("x16", CultureInfo.InvariantCulture);
        }
    }
}
