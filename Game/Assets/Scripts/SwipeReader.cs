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

            // Carrying on in the same direction is still the same swipe. A clear
            // change of direction without lifting counts as a new one.
            float along = Vector2.Dot(position - f.Origin, f.LastDirection);
            if (along > 0f) f.Origin += f.LastDirection * along;

            Vector2 moved = position - f.Origin;
            if (moved.magnitude >= Threshold)
            {
                Swipe swipe;
                if (Mathf.Abs(moved.x) > Mathf.Abs(moved.y))
                {
                    swipe = moved.x < 0f ? Swipe.Left : Swipe.Right;
                    f.LastDirection = moved.x < 0f ? Vector2.left : Vector2.right;
                }
                else
                {
                    swipe = moved.y < 0f ? Swipe.Down : Swipe.Up;
                    f.LastDirection = moved.y < 0f ? Vector2.down : Vector2.up;
                }
                Swipes.Add(swipe);
                f.Swiped = true;
                f.Origin = position;
            }
            _fingers[slot] = f;
        }
    }
}
