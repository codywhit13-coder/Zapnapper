using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Rain around the camera. The drops hang in the world and wrap round as the camera
    /// moves, so they rush past at speed. Nothing is created or stored while playing.
    /// </summary>
    public sealed class RainView
    {
        private const int Drops = 130;
        private static readonly Vector3 Box = new Vector3(17f, 11f, 22f);
        private static readonly Vector3 Fall = new Vector3(-1.6f, -17f, 0.8f);

        private readonly Effects _effects;
        private readonly Vector3[] _drops = new Vector3[Drops];
        private Vector3 _fallen;

        public RainView(Effects effects)
        {
            _effects = effects;
            var dice = new System.Random(3);
            for (int i = 0; i < Drops; i++)
                _drops[i] = new Vector3((float)dice.NextDouble() * Box.x, (float)dice.NextDouble() * Box.y, (float)dice.NextDouble() * Box.z);
        }

        public void Animate(Transform camera, float dt, bool calm)
        {
            _fallen += Fall * dt;
            _fallen = new Vector3(Mathf.Repeat(_fallen.x, Box.x), Mathf.Repeat(_fallen.y, Box.y), Mathf.Repeat(_fallen.z, Box.z));
            Vector3 ahead = camera.localRotation * Vector3.forward;
            ahead.y = 0f;
            Vector3 corner = camera.localPosition + ahead.normalized * 10f - Box * 0.5f + Vector3.down * 1.5f;
            Vector3 streak = Fall * 0.028f;
            int count = calm ? Drops / 2 : Drops;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = _drops[i] + _fallen - corner;
                p = corner + new Vector3(Mathf.Repeat(p.x, Box.x), Mathf.Repeat(p.y, Box.y), Mathf.Repeat(p.z, Box.z));
                _effects.Streak(p, p - streak, 0.011f, new Color(0.34f, 0.40f, 0.48f, 0f));
            }
        }
    }
}
