using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Runner.Rules;
using UnityEngine;
using UnityEngine.Networking;

namespace Runner.Game
{
    /// <summary>
    /// Talks to the leaderboard server: this week's course, the ranks, signing in and sending runs. The game never waits
    /// for it. Without an address in Resources/Server.txt all of this is switched off and nothing is ever sent.
    /// Only the swipes of a run are sent; the server works out the score itself.
    /// </summary>
    public sealed class Online
    {
        // The server's answers, field by field.
#pragma warning disable 0649
        [Serializable] public sealed class Line { public string id, name; public int rank, score; public bool isMe; }
        [Serializable] private sealed class Me { public string id, name, below; public int rank, score; public bool isNameHidden, isBanned, isRemoved; }
        [Serializable] private sealed class Page { public long now, week, endsAt; public string rules, seed; public Line[] rows; public Me me; }
        [Serializable] private sealed class Entered { public string token; public Me me; }
        [Serializable] private sealed class Sent { public bool isBest; public int runScore, score, rank; public string below; }
        [Serializable] private sealed class Refused { public string error; }
        // And what we send.
        [Serializable] private sealed class Card { public string card, code, nonce; }
        [Serializable] private sealed class NameWish { public string name; }
        [Serializable] private sealed class Recording { public string run; }
        [Serializable] private sealed class Complaint { public string player, reason; }
#pragma warning restore 0649

        private sealed class Job { public string Method, Path, Body, Token; public Action<int, string> Done; }

        private const string SeedKey = "online-course", RunKey = "online-run", RunScoreKey = "online-run-score", RunOwnerKey = "online-run-owner";
        private const float FreshFor = 20f;

        private readonly string _address, _rules;
        private readonly bool _remember;
        private readonly Queue<Job> _jobs = new Queue<Job>();
        private Job _job;
        private UnityWebRequest _request;
        private readonly Func<long> _phoneClock;
        private long _seedWeek = long.MinValue, _lastWeek = long.MinValue;
        private ulong _seed, _lastSeed;         // this week's course, and the one before it for a run that was under way on Monday
        private string _token, _nonce, _run, _pageToken;
        private string _player = "", _runOwner = "";    // who is signed in, and who was when the waiting run was made; "" = nobody
        private int _runScore;
        private float _pageAt = -1000f, _tryRunAt;
        private bool _pageWanted, _signingIn, _naming, _sending;
        private Me _me;

        /// <summary>Whether the ranks or the account are on show. Only then may a question for a name open.</summary>
        public Func<bool> Watched = () => false;

        /// <summary>Counts up whenever something on show may have changed.</summary>
        public int Version { get; private set; }
        public bool On { get { return _address != null; } }
        /// <summary>How far the phone's clock is behind the server's, in milliseconds.</summary>
        public long ClockError { get; private set; }

        /// <summary>The server has told us which course to run now.</summary>
        public bool CourseKnown { get { return Knows(Weekly.WeekAt(_phoneClock() + ClockError)); } }

        public Line[] Rows { get; private set; }
        /// <summary>The ranks could not be read the last time.</summary>
        public bool Unreachable { get; private set; }
        /// <summary>This version of the game has other rules than the server: it needs an update.</summary>
        public bool Outdated { get; private set; }
        public bool Busy
        {
            get
            {
                foreach (Job job in _jobs) if (job.Method != "GET") return true;
                return _job != null && _job.Method != "GET" || _signingIn || _naming;
            }
        }
        public bool SignedIn { get { return _token != null; } }
        /// <summary>The player's name on the board, or null.</summary>
        public string Name { get { return _me == null || string.IsNullOrEmpty(_me.name) ? null : _me.name; } }
        public bool NameHidden { get { return _me != null && _me.isNameHidden; } }
        public bool Banned { get { return _me != null && _me.isBanned; } }
        public bool RunRemoved { get { return _me != null && _me.isRemoved; } }
        public int Rank { get { return _me == null ? 0 : _me.rank; } }
        public int Score { get { return _me == null ? 0 : _me.score; } }
        /// <summary>Whose name the cloud wears: the player ranked just below. Null if there is none.</summary>
        public string Below { get { return _me == null || string.IsNullOrEmpty(_me.below) ? null : _me.below; } }
        /// <summary>A run that still has to reach the server.</summary>
        public bool RunWaiting { get { return _run != null; } }
        /// <summary>Something to tell the player, or null.</summary>
        public string Note { get; private set; }

        /// <summary>With "remember" off nothing is read or saved, for checks on a PC.</summary>
        public Online(Settings settings, bool remember, string address, Func<long> phoneClock)
        {
            _address = string.IsNullOrWhiteSpace(address) ? null : address.Trim().TrimEnd('/') + "/v1/zapnapper/";
            _rules = settings.Fingerprint.ToString("x16", CultureInfo.InvariantCulture);
            _remember = remember;
            _phoneClock = phoneClock;
            if (!On || !remember) return;
            _token = Phone.Recall("token");
            _player = _token == null ? "" : Phone.Recall("player") ?? "";
            _run = PlayerPrefs.GetString(RunKey, "");
            // A run by the rules of an older version is of no use any more.
            if (!_run.Contains("|" + _rules + "|")) _run = null;
            _runOwner = PlayerPrefs.GetString(RunOwnerKey, "");
            _runScore = PlayerPrefs.GetInt(RunScoreKey, 0);
            string[] saved = PlayerPrefs.GetString(SeedKey, "").Split('|');
            if (saved.Length == 2 && ulong.TryParse(saved[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _seed))
                long.TryParse(saved[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _seedWeek);
        }

        // ------------------------------------------------ this week's course

        /// <summary>True if the server has told us the course of this week, so that a run on it can be ranked.</summary>
        public bool Knows(long week) { return On && _seedWeek == week; }

        /// <summary>The week's course. Until the server has said which one it is, a course of the phone's own, which is never ranked.</summary>
        public ulong SeedOf(long week) { return Knows(week) ? _seed : Weekly.Seed(week); }

        // ------------------------------------------------ what the player does

        /// <summary>Reads the ranks again, unless that has just been done.</summary>
        public void Refresh(bool now = false)
        {
            if (!On || !now && Time.unscaledTime - _pageAt < FreshFor) return;
            _pageAt = Time.unscaledTime;
            _pageWanted = true;
        }

        public void SignIn()
        {
            if (!On || Busy) return;
            var bytes = new byte[16];
            using (RandomNumberGenerator dice = RandomNumberGenerator.Create()) dice.GetBytes(bytes);
            _nonce = Hex(bytes);
            using (SHA256 sha = SHA256.Create()) Phone.SignIn(Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(_nonce))));
            _signingIn = true;
            Say(null);
        }

        public void PickName(string say = null)
        {
            if (!SignedIn || Busy) return;
            _naming = true;
            Phone.AskName(say ?? "3 to 14 letters. Everyone can see it, so don't use your real name.", Name ?? "");
            Say(null);
        }

        public void SignOut()
        {
            if (!SignedIn || Busy) return;
            Send("POST", "sign-out", null, (code, text) => { });
            Forget();
            Say("You're signed out.");
        }

        /// <summary>Removes the player and all their runs from the server for good.</summary>
        public void DeleteAccount()
        {
            if (!SignedIn || Busy) return;
            Send("DELETE", "me", null, (code, text) =>
            {
                if (code != 200 && code != 401) { Say(Words(code, text)); return; }
                KeepRun(null, 0);
                Forget();
                Say("Your account and all your runs are deleted.");
            });
        }

        public void Report(string player, string reason)
        {
            if (!SignedIn || Busy) return;
            Send("POST", "reports", JsonUtility.ToJson(new Complaint { player = player, reason = reason }), (code, text) =>
            {
                Say(code == 200 ? "Thanks. We'll look at it." : Words(code, text));
                if (code == 200) Refresh(true);
            });
        }

        /// <summary>A weekly run is over. The best one of the week waits here until the server has it, also without a connection.</summary>
        public void RunOver(long week, Run run, Settings settings)
        {
            bool current = Knows(week) && run.Seed == _seed, late = week == _lastWeek && run.Seed == _lastSeed;
            if (!On || !current && !late || run.Score <= 0 || current && run.Score <= Score) return;
            if (_run != null && run.Score <= _runScore && _runOwner == _player && IsOn(_run, run.Seed)) return;
            _runOwner = _player;
            KeepRun(Replay.From(run, settings).ToText(), run.Score);
            _tryRunAt = 0f;
            Changed();
        }

        private static bool IsOn(string run, ulong seed) { return run.Contains("|" + seed.ToString("x16", CultureInfo.InvariantCulture) + "|"); }

        // ------------------------------------------------ under the bonnet

        /// <summary>Call once a frame.</summary>
        public void Tick()
        {
            if (!On) return;
            WatchPhone();
            if (_job != null)
            {
                if (!_request.isDone) return;
                Job job = _job;
                int code = _request.result == UnityWebRequest.Result.ConnectionError || _request.result == UnityWebRequest.Result.DataProcessingError ? 0 : (int)_request.responseCode;
                string text = _request.downloadHandler == null ? "" : _request.downloadHandler.text;
                _request.Dispose();
                _request = null;
                _job = null;
                if (code == 401 && job.Path != "sign-in" && job.Token != null && job.Token == _token) { Forget(); Say("Please sign in again."); }
                job.Done(code, text);
                Changed();
            }
            if (_jobs.Count == 0)
            {
                // The game was opened without a connection: find out who is signed in, or the run could not be sent.
                if (_run != null && SignedIn && _me == null) Refresh();
                if (_run != null && SignedIn && Name != null && !Banned && !_sending && Time.unscaledTime >= _tryRunAt) SendRun();
                else if (_pageWanted) { _pageWanted = false; _pageToken = _token; Send("GET", "board", null, ReadPage); }
            }
            if (_jobs.Count > 0) Begin(_jobs.Dequeue());
        }

        private void Send(string method, string path, string body, Action<int, string> done)
        {
            // It keeps the key it was made with, because the key may be forgotten before its turn comes.
            _jobs.Enqueue(new Job { Method = method, Path = path, Body = body, Token = _token, Done = done });
            if (_job == null) Begin(_jobs.Dequeue());
        }

        private void Begin(Job job)
        {
            _job = job;
            _request = new UnityWebRequest(_address + job.Path, job.Method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 15 };
            if (job.Body != null) _request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(job.Body)) { contentType = "application/json" };
            if (job.Token != null) _request.SetRequestHeader("Authorization", "Bearer " + job.Token);
            _request.redirectLimit = 0;
            _request.SendWebRequest();
            Changed();
        }

        private void ReadPage(int code, string text)
        {
            Page page = code == 200 ? Read<Page>(text) : null;
            Unreachable = page == null;
            if (page == null) return;
            ClockError = page.now - _phoneClock();
            Outdated = page.rules != _rules;
            Rows = page.rows ?? new Line[0];
            bool known = page.me != null && !string.IsNullOrEmpty(page.me.id);
            if (SignedIn && known) _me = page.me;
            // Signed out from elsewhere, or deleted on another phone.
            else if (SignedIn && _job == null && _pageToken == _token) Forget();
            ulong seed;
            if (Outdated || !ulong.TryParse(page.seed, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out seed) || seed == _seed && page.week == _seedWeek) return;
            if (page.week != _seedWeek) { _lastWeek = _seedWeek; _lastSeed = _seed; }
            _seed = seed;
            _seedWeek = page.week;
            if (_remember) { PlayerPrefs.SetString(SeedKey, page.week.ToString(CultureInfo.InvariantCulture) + "|" + page.seed); PlayerPrefs.Save(); }
        }

        private static readonly string[] FinalNo = { "other_week", "week_is_over", "run_not_valid", "run_used", "other_version", "banned", "too_long" };

        private void SendRun()
        {
            string run = _run;
            _sending = true;
            Send("POST", "runs", JsonUtility.ToJson(new Recording { run = run }), (code, text) =>
            {
                _sending = false;
                Sent sent = code == 200 ? Read<Sent>(text) : null;
                string error = code >= 400 && code < 500 ? Error(text) : null;
                // Only a clear no is the end of it. A busy, absent or broken server gets it later.
                if (sent == null && Array.IndexOf(FinalNo, error) < 0) { _tryRunAt = Time.unscaledTime + 30f; return; }
                if (_run == run) KeepRun(null, 0);
                if (sent == null)
                {
                    if (error != "other_week" && error != "week_is_over") Say(Words(code, text));
                    return;
                }
                if (_me != null && IsOn(run, _seed)) { _me.score = sent.score; _me.rank = sent.rank; _me.below = sent.below; }
                Refresh(true);
            });
        }

        /// <summary>Looks whether Apple's sign-in or the question for a name has been answered.</summary>
        private void WatchPhone()
        {
            if (_signingIn)
            {
                string answer = Phone.SignInAnswer();
                if (answer == null) return;
                _signingIn = false;
                string[] parts = answer.Split('|');
                if (parts.Length == 3 && parts[0] == "ok")
                    Send("POST", "sign-in", JsonUtility.ToJson(new Card { card = parts[1], code = parts[2], nonce = _nonce }), SignInDone);
                else if (answer != "cancel") Say("Apple couldn't sign you in. Try again.");
                Changed();
            }
            if (_naming)
            {
                string name = Phone.NameAnswer();
                if (name == null) return;
                _naming = false;
                Changed();
                if (name.Length == 0) return;
                Send("PUT", "me/name", JsonUtility.ToJson(new NameWish { name = name }), (code, text) =>
                {
                    Entered done = code == 200 ? Read<Entered>(text) : null;
                    if (done != null) { TakeMe(done.me); Say(null); Refresh(true); return; }
                    if ((code == 400 || code == 409) && Watched()) PickName(Words(code, text));       // asks again, saying why
                    else Say(Words(code, text));
                });
            }
        }

        private void SignInDone(int code, string text)
        {
            Entered done = code == 200 ? Read<Entered>(text) : null;
            if (done == null || string.IsNullOrEmpty(done.token) || done.me == null) { Say(Words(code, text)); return; }
            _token = done.token;
            _player = done.me.id;
            if (_remember) { Phone.Keep("token", _token); Phone.Keep("player", _player); }
            // Somebody else's run stays theirs. One that was made while nobody was signed in goes to whoever joins.
            if (_run != null && _runOwner != "" && _runOwner != _player) KeepRun(null, 0);
            TakeMe(done.me);
            Refresh(true);
            if (Name == null && !Banned && Watched()) PickName();
        }

        private void TakeMe(Me me)
        {
            if (_me != null && me != null) { me.score = _me.score; me.rank = _me.rank; me.below = _me.below; }
            _me = me;
        }

        private void Forget()
        {
            _token = null;
            _me = null;
            _player = "";
            if (_remember) { Phone.Keep("token", null); Phone.Keep("player", null); }
            Refresh(true);
            Changed();
        }

        private void KeepRun(string run, int score)
        {
            _run = run;
            _runScore = score;
            if (!_remember) return;
            PlayerPrefs.SetString(RunKey, run ?? "");
            PlayerPrefs.SetInt(RunScoreKey, score);
            PlayerPrefs.SetString(RunOwnerKey, _runOwner);
            PlayerPrefs.Save();
        }

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: as if the game had been opened again without a connection.</summary>
        public bool Idle { get { return _job == null && _jobs.Count == 0 && !_pageWanted; } }
        public void HurryUp() { _pageAt = -1000f; _tryRunAt = 0f; }
        public void LikeReopened() { _me = null; _pageAt = -1000f; }
#endif

        private void Say(string words) { Note = words; Changed(); }
        public void NoteSeen() { if (Note != null) Say(null); }
        private void Changed() { Version++; }

        private static string Hex(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return text.ToString();
        }

        private static T Read<T>(string text) where T : class { try { return JsonUtility.FromJson<T>(text); } catch (ArgumentException) { return null; } }
        private static string Error(string text) { Refused refused = Read<Refused>(text); return refused == null || string.IsNullOrEmpty(refused.error) ? "" : refused.error; }

        /// <summary>The server's short reasons, in words for the player.</summary>
        private static string Words(int code, string text)
        {
            if (code == 0) return "No connection. Try again later.";
            switch (Error(text))
            {
                case "name_too_short": return "That name is too short. Use at least 3 letters.";
                case "name_too_long": return "That name is too long. Use up to 14 letters.";
                case "name_not_valid": return "Use only the letters A to Z, numbers and single spaces.";
                case "name_too_many_digits": return "Use no more than 4 numbers.";
                case "name_not_allowed": return "That name isn't allowed. Try another.";
                case "name_taken": return "Someone already has that name. Try another.";
                case "renamed_recently": return "You can change your name again in 10 minutes.";
                case "apple_said_no": return "Apple couldn't confirm it's you. Try again.";
                case "banned": return "This player can't take part.";
                case "run_used": return "That run already belongs to another player.";
                case "run_not_valid": return "The server couldn't check that run.";
                case "other_version": return "Update the game to be ranked.";
                case "too_many_reports": return "That's enough reports for today. Thanks!";
                case "player_gone": return "That player has left.";
                case "too_busy": return "The server is busy. Try again in a minute.";
                default: return "That didn't work. Try again later.";
            }
        }
    }
}
