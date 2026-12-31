using System.Collections.Generic;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Turns touches into swipes. A swipe fires as soon as the finger has moved
    /// far enough, without waiting for it to lift. On a PC, arrow keys and
    /// mouse drags work too.
    /// </summary>
    public sealed class SwipeReader
    {
        private struct Finger
        {
            public bool Down;
            public bool Swiped;
            public Vector2 Origin;
            public Vector2 LastDirection;
        }

        private const int MouseSlot = 10;
        private const float Clear = 1.25f;          // one way counts once it is this much more than the other
        private const float TurnedAside = 1.6f;     // a turn without lifting must go this much further than a fresh swipe
        private readonly Finger[] _fingers = new Finger[MouseSlot + 1];

        public readonly List<Swipe> Swipes = new List<Swipe>();
        public bool Tapped { get; private set; }
        /// <summary>Where the finger came down, so a thumb that rolls off a button still counts for it.</summary>
        public Vector2 TapAt { get; private set; }

        /// <summary>About 4.5 mm of finger travel.</summary>
        private static float Threshold
        {
            get
            {
                float shortSide = Mathf.Min(Screen.width, Screen.height);
                float byInches = Screen.dpi > 0f ? Screen.dpi * 0.18f : shortSide * 0.06f;
                return Mathf.Clamp(byInches, shortSide * 0.03f, shortSide * 0.10f);
            }
        }

        public void Read()
        {
            Swipes.Clear();
            Tapped = false;

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId < 0 || touch.fingerId >= MouseSlot) continue;
                switch (touch.phase)
                {
                    case TouchPhase.Began: Press(touch.fingerId, touch.position); break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary: Drag(touch.fingerId, touch.position); break;
                    case TouchPhase.Ended:
                        Drag(touch.fingerId, touch.position);
                        Lift(touch.fingerId, true);
                        break;
                    case TouchPhase.Canceled: Lift(touch.fingerId, false); break;
                }
            }

            if (Input.touchCount == 0 && !Input.touchSupported)
            {
                Vector2 mouse = Input.mousePosition;
                if (Input.GetMouseButtonDown(0)) Press(MouseSlot, mouse);
                else if (Input.GetMouseButton(0)) Drag(MouseSlot, mouse);
                if (Input.GetMouseButtonUp(0)) Lift(MouseSlot, true);
            }

            if (Input.GetKeyDown(KeyCode.LeftArrow)) Swipes.Add(Swipe.Left);
            if (Input.GetKeyDown(KeyCode.RightArrow)) Swipes.Add(Swipe.Right);
            if (Input.GetKeyDown(KeyCode.UpArrow)) Swipes.Add(Swipe.Up);
            if (Input.GetKeyDown(KeyCode.DownArrow)) Swipes.Add(Swipe.Down);
            if (Input.GetKeyDown(KeyCode.Space)) { Tapped = true; TapAt = new Vector2(-1f, -1f); }
        }

        private void Press(int slot, Vector2 position)
        {
            var finger = new Finger();
            finger.Down = true;
            finger.Origin = position;
            _fingers[slot] = finger;
        }

        private void Lift(int slot, bool canTap)
        {
            if (canTap && _fingers[slot].Down && !_fingers[slot].Swiped) { Tapped = true; TapAt = _fingers[slot].Origin; }
            _fingers[slot].Down = false;
        }

        private void Drag(int slot, Vector2 position)
        {
            Finger f = _fingers[slot];
            if (!f.Down) return;
            Swipe swipe;
            if (Follow(ref f, position, Threshold, out swipe)) Swipes.Add(swipe);
            _fingers[slot] = f;
        }

        /// <summary>
        /// Moves the finger here and says whether that makes a swipe.
        /// A thumb swings in an arc, so a swipe to the side nearly always sinks or climbs on its way. That is
        /// still the same swipe. Only a turn that goes clearly another way, and on for a while, is a new one.
        /// </summary>
        private static bool Follow(ref Finger f, Vector2 position, float threshold, out Swipe swipe)
        {
            swipe = Swipe.Left;
            Vector2 moved = position - f.Origin;
            float x = Mathf.Abs(moved.x), y = Mathf.Abs(moved.y), more = Mathf.Max(x, y), less = Mathf.Min(x, y);
            if (!f.Swiped)
            {
                if (moved.magnitude < threshold) return false;
                // Nearly diagonal: wait a moment to see which way it is really going.
                if (more < less * Clear && moved.magnitude < threshold * 1.7f) return false;
            }
            else
            {
                float ahead = Vector2.Dot(moved, f.LastDirection);
                float aside = Mathf.Abs(moved.x * f.LastDirection.y - moved.y * f.LastDirection.x);
                if (ahead > Mathf.Max(threshold * 0.15f, aside * 0.5f)) { f.Origin = position; return false; }    // still going the same way
                bool back = -ahead > aside;
                if (more < threshold * (back ? 1f : TurnedAside) || more < less * Clear) return false;
            }
            if (x > y)
            {
                swipe = moved.x < 0f ? Swipe.Left : Swipe.Right;
                f.LastDirection = moved.x < 0f ? Vector2.left : Vector2.right;
            }
            else
            {
                swipe = moved.y < 0f ? Swipe.Down : Swipe.Up;
                f.LastDirection = moved.y < 0f ? Vector2.down : Vector2.up;
            }
            f.Swiped = true;
            f.Origin = position;
            return true;
        }

        /// <summary>For the checks: the swipes read from a finger that goes through these points, in mm, in steps this long.</summary>
        public static string Trace(float step, params Vector2[] path)
        {
            const float threshold = 4.57f;      // what it comes to on an iPhone
            var f = new Finger { Down = true, Origin = path[0] };
            string read = "";
            Swipe swipe;
            for (int i = 1; i < path.Length; i++)
            {
                int parts = Mathf.Max(1, Mathf.CeilToInt((path[i] - path[i - 1]).magnitude / step));
                for (int k = 1; k <= parts; k++)
                    if (Follow(ref f, Vector2.Lerp(path[i - 1], path[i], k / (float)parts), threshold, out swipe)) read += swipe.ToString()[0];
            }
            return read;
        }
    }
}
