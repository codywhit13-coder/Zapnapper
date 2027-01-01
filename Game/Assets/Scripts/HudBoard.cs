using UnityEngine;
using UnityEngine.UI;

namespace Runner.Game
{
    /// <summary>The ranks of the week, and the player's account. Only there when the game has a server.</summary>
    public sealed partial class Hud
    {
        private const int BoardRows = 8;
        private const float BoardHigh = 1376f, Inner = Wide - 2f * Edge - 80f;

        private struct BoardRow
        {
            public RectTransform Area;
            public Text Rank, Name, Score;
            public Image Back;
        }

        private Online _online;
        private RectTransform _titleRanks, _endRanks, _boardCard, _boardPanel, _boardSign, _boardName, _boardBad, _boardCheat, _boardBefore, _boardNext, _boardAccount, _boardClose;
        private RectTransform _accountCard, _accountRename, _accountOut, _accountDelete, _accountClose;
        private Text _boardLeft, _boardSay, _accountName, _accountSay, _accountOutWords, _accountDeleteWords;
        private BoardRow[] _board;
        private BoardRow _mine;
        private int _boardFrom, _boardSeen = -1;
        private string _chosen, _timeLeft = "";
        private bool _sureToDelete;

        public bool BoardOpen { get { return _boardCard != null && _boardCard.gameObject.activeSelf; } }
        /// <summary>The ranks or the account behind them.</summary>
        public bool RanksOpen { get { return BoardOpen || AccountOpen; } }
        private bool AccountOpen { get { return _accountCard != null && _accountCard.gameObject.activeSelf; } }

        private void MakeBoard()
        {
            _online.Watched = () => RanksOpen;
            Text words;
            _boardCard = Stretch(_middle, "Ranks");
            _boardPanel = Glass(Centred(_boardCard, "Ranks card", BoardHigh), Edge, 0f, Wide - 2f * Edge, BoardHigh, 1.1f, Cyan, Gold);
            Heading(_boardPanel, "This week", 26f);
            _boardLeft = Small(_boardPanel, 34, 40f, 130f, Inner, 44f);
            _boardLeft.color = Gold;
            _board = new BoardRow[BoardRows];
            for (int i = 0; i < BoardRows; i++) _board[i] = MakeBoardRow(188f + i * 84f);
            _mine = MakeBoardRow(874f);
            _boardSay = Small(_boardPanel, 34, 40f, 968f, Inner, 100f);
            _boardSay.color = Pale;

            // On an iPhone Apple's own button lies exactly here; on a PC this stands in for it.
            _boardSign = Box(_boardPanel, "Sign in", 40f, 1082f, Inner, 118f);
#if UNITY_STANDALONE || UNITY_EDITOR
            Layer(_boardSign, _art.Button.Fill, 0f, Color.white);
            Text sign = Label(_boardSign, _plain, 44, TextAnchor.MiddleCenter);
            sign.text = "Sign in with Apple";
            sign.color = Color.black;
#endif
            _boardName = Button(_boardPanel, "Pick a name", 40f, 1082f, Inner, 118f, out words);
            words.color = Gold;
            float half = Inner * 0.5f - 8f;
            _boardBad = Button(_boardPanel, "Bad name", 40f, 1082f, half, 118f, out words);
            _boardCheat = Button(_boardPanel, "Cheating", 40f + half + 16f, 1082f, half, 118f, out words);

            _boardBefore = Button(_boardPanel, " ", 40f, 1228f, TapHigh, TapHigh, out words);
            _boardNext = Button(_boardPanel, " ", 40f + TapHigh + 16f, 1228f, TapHigh, TapHigh, out words);
            foreach (RectTransform button in new[] { _boardBefore, _boardNext })
                Picture(button, _art.Arrow, 30f, 30f, 52f, 52f, Pale).rectTransform.localRotation = Quaternion.Euler(0f, 0f, button == _boardNext ? 180f : 0f);
            float wide = (Inner - 2f * (TapHigh + 16f) - 16f) * 0.5f;
            _boardAccount = Button(_boardPanel, "Account", 40f + 2f * (TapHigh + 16f), 1228f, wide, TapHigh, out words);
            _boardClose = Button(_boardPanel, "Close", 40f + Inner - wide, 1228f, wide, TapHigh, out words);

            _accountCard = Stretch(_middle, "Account");
            RectTransform account = Glass(Centred(_accountCard, "Account card", 740f), Edge, 0f, Wide - 2f * Edge, 740f, 1.1f, Cyan, Cyan);
            Heading(account, "Account", 30f);
            _accountName = Big(account, 74, 40f, 156f, Inner, 84f);
            Tone(_accountName, Color.white, Gold);
            _accountSay = Small(account, 34, 40f, 252f, Inner, 100f);
            _accountSay.color = Pale;
            _accountRename = Button(account, "Change name", 40f, 362f, Inner, 104f, out words);
            _accountOut = Button(account, "Sign out", 40f, 490f, half, 104f, out _accountOutWords);
            _accountDelete = Button(account, "Delete account", 40f + half + 16f, 490f, half, 104f, out _accountDeleteWords);
            _accountDeleteWords.fontSize = 42;
            _accountClose = Button(account, "Close", 40f, 618f, Inner, 98f, out words);
            _boardCard.gameObject.SetActive(false);
            _accountCard.gameObject.SetActive(false);
        }

        private BoardRow MakeBoardRow(float top)
        {
            var row = new BoardRow { Area = Box(_boardPanel, "Rank", 40f, top, Inner, 78f) };
            row.Back = Layer(row.Area, _art.Button.Fill, 0f, Color.white);
            row.Rank = Big(row.Area, 46, 14f, 0f, 116f, 78f);
            row.Name = Small(row.Area, 38, 140f, 0f, 480f, 78f, TextAnchor.MiddleLeft);
            row.Score = Big(row.Area, 46, Inner - 270f, 0f, 246f, 78f, TextAnchor.MiddleRight);
            return row;
        }

        // ------------------------------------------------------------ what is on it

        public void OpenBoard()
        {
            if (_card != null) _card.gameObject.SetActive(false);
            _boardCard.gameObject.SetActive(true);
            _boardFrom = 0;
            _chosen = null;
            _boardSeen = -1;
            _online.NoteSeen();
            _online.Refresh();
            WatchBoard();
        }

        private void CloseBoard()
        {
            _boardCard.gameObject.SetActive(false);
            _accountCard.gameObject.SetActive(false);
            Phone.AppleButton(UnityEngine.Rect.zero);
            _online.NoteSeen();
            if (_card != null) _card.gameObject.SetActive(true);
            _closedAt = Time.unscaledTime;
        }

        /// <summary>Call once a frame: shows what has changed, and hears Apple's button.</summary>
        private void WatchBoard()
        {
            if (_online == null || !BoardOpen && !AccountOpen) return;
            if (Phone.AppleButtonTapped()) _online.SignIn();
            if (_boardSeen == _online.Version) return;
            _boardSeen = _online.Version;
            if (AccountOpen && !_online.SignedIn) { _accountCard.gameObject.SetActive(false); _boardCard.gameObject.SetActive(true); }
            FillBoard();
            FillAccount();
        }

        private void FillBoard()
        {
            Online.Line[] lines = _online.Rows ?? new Online.Line[0];
            if (_boardFrom >= lines.Length) _boardFrom = 0;
            bool listed = false;
            Online.Line chosen = null;
            for (int i = 0; i < BoardRows; i++)
            {
                bool full = _boardFrom + i < lines.Length;
                _board[i].Area.gameObject.SetActive(full);
                if (!full) continue;
                Online.Line line = lines[_boardFrom + i];
                if (line.id == _chosen) chosen = line;
                listed |= line.isMe;
                FillRow(_board[i], line.rank, line.name, line.score, line.isMe, line.id == _chosen);
            }
            if (chosen == null) _chosen = null;
            bool mine = _online.SignedIn && _online.Rank > 0 && !listed;
            _mine.Area.gameObject.SetActive(mine);
            if (mine) FillRow(_mine, _online.Rank, _online.Name ?? "You", _online.Score, true, false);

            bool sign = !_online.SignedIn, name = _online.SignedIn && !_online.Banned && (_online.Name == null || _online.NameHidden);
            _boardSign.gameObject.SetActive(sign);
            _boardName.gameObject.SetActive(name);
            _boardBad.gameObject.SetActive(!sign && !name && chosen != null);
            _boardCheat.gameObject.SetActive(!sign && !name && chosen != null);
            _boardAccount.gameObject.SetActive(!sign);
            _boardBefore.gameObject.SetActive(_boardFrom > 0);
            _boardNext.gameObject.SetActive(_boardFrom + BoardRows < lines.Length);
            Phone.AppleButton(sign && BoardOpen && !_online.Busy ? OnScreen(_boardSign) : UnityEngine.Rect.zero);

            _boardLeft.text = _timeLeft.Length > 0 ? "New course in " + _timeLeft : "";
            _boardSay.text = _online.Note ?? (
                _online.Busy ? "One moment..."
                : _online.Outdated ? "Update the game to be ranked."
                : _online.Unreachable ? _online.RunWaiting ? "No connection. Your best run is kept and sent later."
                    : _online.CourseKnown ? "No connection. Runs on this course still count later." : "No connection. Runs can't be ranked until you're online."
                : _online.Rows == null ? "Loading..."
                : sign ? (_online.RunWaiting ? "Your best run is ready to go on the board. " : "") + "Only the name you pick is shown to others."
                : _online.Banned ? "This player can't take part in the ranks."
                : _online.NameHidden ? "Your name was reported and is hidden. Pick another one."
                : name ? "Pick a name to go on the board."
                : chosen != null ? "Report " + chosen.name + "?"
                : _online.RunRemoved ? "Your run this week was removed."
                : _online.RunWaiting ? "Sending your best run..."
                : lines.Length == 0 ? "Nobody is on the board yet. Be the first!"
                : _online.Rank == 0 ? "Finish a run on the weekly course to be ranked."
                : lines.Length > 1 ? "Tap a player to report a name or cheating." : "");
        }

        private static void FillRow(BoardRow row, int rank, string name, int score, bool me, bool chosen)
        {
            row.Rank.text = rank.ToString();
            row.Rank.fontSize = rank < 1000 ? 46 : 34;
            Fit(row.Name, name, 38);
            row.Score.text = score + " m";
            row.Rank.color = rank == 1 || me ? Gold : Ice;
            row.Name.color = row.Score.color = me ? Gold : Color.white;
            row.Back.color = chosen ? new Color(0.74f, 0.58f, 1f, 0.34f) : me ? new Color(1f, 0.80f, 0.36f, 0.16f) : new Color(0.62f, 0.80f, 1f, 0.075f);
        }

        /// <summary>A very wide name is written smaller, so that all of it can be read.</summary>
        private static void Fit(Text text, string words, int size)
        {
            text.fontSize = size;
            text.text = words;
            float room = text.rectTransform.rect.width, needs = text.preferredWidth;
            if (needs > room) text.fontSize = Mathf.FloorToInt(size * room / needs * 0.98f);
        }

        private void FillAccount()
        {
            Fit(_accountName, (_online.Name ?? "No name yet").ToUpperInvariant(), 74);
            _accountSay.text = _sureToDelete ? "Delete your name and all your runs from the server? This can't be undone."
                : _online.Note ?? (_online.Busy ? "One moment..." : "You're signed in with Apple. We don't have your real name or email.");
            // The two change sides, so that a quick double tap never deletes anything.
            var red = new Color(1f, 0.62f, 0.62f);
            _accountOutWords.text = _sureToDelete ? "YES, DELETE" : "SIGN OUT";
            _accountDeleteWords.text = _sureToDelete ? "KEEP IT" : "DELETE ACCOUNT";
            _accountOutWords.color = _sureToDelete ? red : Pale;
            _accountDeleteWords.color = _sureToDelete ? Pale : red;
            _accountRename.gameObject.SetActive(!_sureToDelete && !_online.Banned);
        }

        /// <summary>Where something stands, in parts of the screen from its upper left corner.</summary>
        private static Rect OnScreen(RectTransform area)
        {
            var corners = new Vector3[4];
            area.GetWorldCorners(corners);
            return new Rect(corners[0].x / Screen.width, 1f - corners[1].y / Screen.height, (corners[2].x - corners[0].x) / Screen.width, (corners[1].y - corners[0].y) / Screen.height);
        }

        // ------------------------------------------------------------ touching it

        /// <summary>The next or the previous eight, for a swipe up or down.</summary>
        public void Leaf(int pages)
        {
            int from = _boardFrom + pages * BoardRows;
            if (!BoardOpen || from < 0 || _online.Rows == null || from >= _online.Rows.Length) return;
            _boardFrom = from;
            _chosen = null;
            FillBoard();
            if (Changed != null) Changed();
        }

        private bool TapBoard(Vector2 at)
        {
            _boardSeen = -1;
            if (AccountOpen) { TapAccount(at); WatchBoard(); return true; }
            if (On(_boardBefore, at)) { Leaf(-1); return true; }
            if (On(_boardNext, at)) { Leaf(1); return true; }
            if (On(_boardSign, at))
            {
#if UNITY_STANDALONE || UNITY_EDITOR
                _online.SignIn();
#endif
                return true;
            }
            string chosen = _chosen;
            if (On(_boardName, at)) _online.PickName();
            else if (On(_boardBad, at)) { _chosen = null; _online.Report(chosen, "name"); }
            else if (On(_boardCheat, at)) { _chosen = null; _online.Report(chosen, "cheating"); }
            else if (On(_boardAccount, at)) { _sureToDelete = false; _online.NoteSeen(); _boardCard.gameObject.SetActive(false); _accountCard.gameObject.SetActive(true); Phone.AppleButton(UnityEngine.Rect.zero); }
            else if (On(_boardPanel, at, 0f) && !On(_boardClose, at))
            {
                _chosen = null;
                for (int i = 0; i < BoardRows && _online.SignedIn; i++)
                {
                    if (!On(_board[i].Area, at, 2f)) continue;
                    Online.Line line = _online.Rows[_boardFrom + i];
                    if (!line.isMe && line.id != chosen) _chosen = line.id;
                    _online.NoteSeen();
                }
                if (_chosen == chosen) return true;
            }
            else { CloseBoard(); if (Changed != null) Changed(); return true; }
            if (Changed != null) Changed();
            WatchBoard();
            return true;
        }

        private void TapAccount(Vector2 at)
        {
            if (On(_accountRename, at)) _online.PickName();
            else if (On(_accountOut, at)) { if (_sureToDelete) { _sureToDelete = false; _online.DeleteAccount(); } else _online.SignOut(); }
            else if (On(_accountDelete, at)) _sureToDelete = !_sureToDelete;
            else if (On(_accountClose, at)) { _sureToDelete = false; _online.NoteSeen(); _accountCard.gameObject.SetActive(false); _boardCard.gameObject.SetActive(true); }
            else return;
            if (Changed != null) Changed();
        }

        /// <summary>A last word about the run on the end card, such as its rank.</summary>
        public void EndBest(string words) { _endBest.text = words; }

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: taps something on the ranks or the account. "row2" is the second row.</summary>
        public bool PressBoard(string name)
        {
            RectTransform button = name.StartsWith("row") ? _board[name[3] - '1'].Area : null;
            switch (name)
            {
                case "ranks": button = _titleRanks.gameObject.activeInHierarchy ? _titleRanks : _endRanks; break;
                case "sign": button = _boardSign; break;
                case "name": button = _boardName; break;
                case "bad": button = _boardBad; break;
                case "cheat": button = _boardCheat; break;
                case "next": button = _boardNext; break;
                case "account": button = _boardAccount; break;
                case "close": button = AccountOpen ? _accountClose : _boardClose; break;
                case "rename": button = _accountRename; break;
                case "out": button = _accountOut; break;
                case "delete": button = _accountDelete; break;
            }
            _closedAt = -10f;
            return button != null && button.gameObject.activeInHierarchy && Tap(Centre(button));
        }

        public string BoardSays { get { return AccountOpen ? _accountSay.text : _boardSay.text; } }
#endif
    }
}
