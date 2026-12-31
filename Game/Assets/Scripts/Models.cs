using System;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>Every model of the course and the scenery, sculpted once when the game starts.</summary>
    public sealed class Models
    {
        public const float TileLength = 5f;
        public const float PathWidth = 7.5f;
        private const float Half = PathWidth / 2f;

        public readonly Mesh[] Tiles = new Mesh[4];
        public readonly Mesh Corner, SignLeft, SignRight, Lip, Bridge, Lantern, Bush, Flag;
        public readonly Mesh Low, High, Block;
        public readonly Mesh SailLow, SailHigh, SailPost, Cargo, CargoBalloon;
        public readonly Mesh Spark, StormSpark, BigSpark, Ring;
        public readonly Mesh[] Villages = new Mesh[3];
        public readonly Mesh Cliff, Mill, Sails, Tree, Balloon, Kite, Islet, Lighthouse, Wreck, Spire, Hulk, Prow, Mast;


        public Models()
        {
            for (int i = 0; i < Tiles.Length; i++) Tiles[i] = Tile(i);
            Corner = CornerPlatform();
            SignLeft = Sign(-1);
            SignRight = Sign(1);
            Lip = EdgeStones();
            Bridge = RopeBridge();
            Lantern = LanternPost();
            Bush = Bushes();
            Flag = Bunting();
            Low = Barrier();
            High = Laundry();
            Block = Shed();
            SailLow = SailArm(true);
            SailHigh = SailArm(false);
            SailPost = SailFoot();
            Cargo = Crate();
            CargoBalloon = Lifter();
            Spark = Star("spark", 1f, Shapes.Spark, Shapes.Edge);
            StormSpark = Star("storm spark", 1.5f, Shapes.Storm, Color.white);
            BigSpark = Star("big spark", 2.3f, Shapes.Spark, Shapes.Edge);
            Ring = new Sculpt().Paint(Shapes.Ring, 0.55f).Hoop(1.3f, 0.045f, 36, 6).Done("ring");
            _worn = true;
            for (int i = 0; i < Villages.Length; i++) Villages[i] = Village(i);
            Cliff = CliffVillage();
            Mill = Windmill();
            Sails = MillSails();
            Tree = TreeIsland();
            Balloon = HotAir();
            Kite = KiteWithTail();
            Islet = Rocks();
            Lighthouse = Beacon();
            Wreck = Airship();
            Spire = Needle();
            Hulk = Adrift();
            Prow = BrokenNose();
            Mast = MooringMast();
            _worn = false;
        }

        private static Color Shade(Color c, float by) { return new Color(c.r * by, c.g * by, c.b * by, 1f); }

        private static bool _worn;      // scenery: colours washed out and darkened by the weather

        private static Color Rgb(int hex)
        {
            var c = new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, 1f);
            if (!_worn) return c;
            float grey = c.grayscale;
            return new Color(Mathf.Lerp(grey, c.r, 0.45f) * 0.62f, Mathf.Lerp(grey, c.g, 0.45f) * 0.65f, Mathf.Lerp(grey, c.b, 0.45f) * 0.70f, 1f);
        }

        // ------------------------------------------------------------ path

        private static Mesh Tile(int kind)
        {
            var s = new Sculpt();
            var dice = new System.Random(100 + kind);

            // Hanging rock, a different lump under each tile.
            int first = s.Count;
            float shift = ((float)dice.NextDouble() - 0.5f) * 1.6f, deep = 4.6f + (float)dice.NextDouble() * 3.4f;
            s.Stuff(Sculpt.Of.Rock).Paint(Shapes.Rock).Loft(new[]
            {
                Sculpt.Rect(0.15f, 0.15f, 0.05f), Sculpt.Rect(1.3f, 1.1f, 0.4f), Sculpt.Rect(2.7f, 2.0f, 0.6f), Sculpt.Rect(3.7f, 2.5f, 0.5f), Sculpt.Rect(4.05f, 2.5f, 0.05f)
            }, new[] { -deep, -deep * 0.72f, -deep * 0.42f, -1.5f, -0.5f });
            s.Roughen(first, 0.32f, -0.8f);
            s.Fade(first, -deep, -0.5f, new Color(0.40f, 0.44f, 0.50f)).Stuff(Sculpt.Of.Plain);

            s.Paint(Shapes.Grout).Box(0f, -0.32f, 0f, PathWidth + 0.5f, 0.5f, TileLength);

            // Worn stones and kerb lines (Art/make_path.py). The pattern is two tiles long, so odd and even tiles follow on.
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Road).Slide(kind % 2 * TileLength).Paint(Shapes.Paving).Box(0f, -0.05f, 0f, PathWidth + 0.26f, 0.1f, TileLength).Slide(0f);

            // Mossy ledges and wind-bent grass along both sides.
            for (int side = -1; side <= 1; side += 2)
            {
                int ledge = s.Count;
                s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Rock).Paint(Shade(Shapes.Grass, 0.95f));
                s.Loft(new[] { Sculpt.Rect(0.22f, 2.5f), Sculpt.Rect(0.36f, 2.5f), Sculpt.Rect(0.30f, 2.5f) }, new[] { -0.75f, -0.25f, 0.03f });
                for (int i = 0; i < 4; i++)
                {
                    float z = -1.9f + i * 1.2f + ((float)dice.NextDouble() - 0.5f) * 0.6f, wide = 0.15f + (float)dice.NextDouble() * 0.17f;
                    int stone = s.Count;
                    s.Stuff(Sculpt.Of.Boulder).Paint(Shade(Shapes.Rock, 1.0f + (float)dice.NextDouble() * 0.4f)).At(0.05f * (i % 2), 0f, z, 0f, i * 40f).Ball(0f, 0f, 0f, wide, wide * 0.62f, wide * 1.35f, 8);
                    s.Roughen(stone, wide * 0.14f, 9f).Rounded(stone);
                }
                s.Shift(ledge, new Vector3(side * (Half + 0.28f), 0f, 0f));
                s.Stuff(Sculpt.Of.Plain);
                for (int i = 0; i < 26; i++)
                {
                    float z = -2.4f + i * 0.19f + ((float)dice.NextDouble() - 0.5f) * 0.3f, tone = 0.8f + (float)dice.NextDouble() * 0.7f;
                    s.Paint(Shade(Shapes.Grass, tone));
                    s.At(side * (Half + 0.12f + (float)dice.NextDouble() * 0.42f), 0f, z, (float)dice.NextDouble() * 50f - 10f, (float)dice.NextDouble() * 360f, side * -12f)
                        .Blade(0.022f + (float)dice.NextDouble() * 0.014f, 0.16f + (float)dice.NextDouble() * 0.26f);
                }
            }
            return s.Done("path");
        }

        private static Mesh CornerPlatform()
        {
            var s = new Sculpt();
            int first = s.Count;
            s.Stuff(Sculpt.Of.Rock).Paint(Shapes.Rock).Loft(new[]
            {
                Sculpt.Rect(0.2f, 0.2f, 0.05f), Sculpt.Rect(1.6f, 1.5f, 0.5f), Sculpt.Rect(3.0f, 2.8f, 0.8f), Sculpt.Rect(3.8f, 3.5f, 0.6f), Sculpt.Rect(4.05f, 3.75f, 0.05f)
            }, new[] { -9f, -6.5f, -3.6f, -1.5f, -0.5f });
            s.Roughen(first, 0.4f, -0.8f);
            s.Fade(first, -9f, -0.5f, new Color(0.40f, 0.44f, 0.50f)).Stuff(Sculpt.Of.Plain);
            s.Paint(Shapes.Grout).Box(0f, -0.32f, 0f, PathWidth + 0.6f, 0.5f, PathWidth);
            s.Stuff(Sculpt.Of.Road).Paint(Shapes.Paving).Box(0f, -0.05f, 0f, PathWidth + 0.26f, 0.1f, PathWidth);
            return s.Done("corner");
        }

        /// <summary>Three glowing arrow heads on a dark board. Turn +1 points right.</summary>
        private static Mesh Sign(int turn)
        {
            var s = new Sculpt();
            s.Paint(Shapes.DarkWood);
            s.Pillar(-2.9f, 0f, 0.12f, 0.13f, 0.11f, 3.9f, 6).Pillar(2.9f, 0f, 0.12f, 0.13f, 0.11f, 3.9f, 6);
            s.Stuff(Sculpt.Of.Boards).Paint(Shapes.Wood).Box(0f, 2.6f, 0.05f, 6.7f, 2.2f, 0.16f);
            s.Stuff(Sculpt.Of.Planks).Paint(Rgb(0x1A1E24)).Box(0f, 2.6f, -0.02f, 6.4f, 1.9f, 0.14f);
            s.Stuff(Sculpt.Of.Iron).Paint(Rgb(0x3A3F46));
            for (int side = -1; side <= 1; side += 2) s.Box(side * 2.9f, 3.3f, -0.05f, 0.34f, 0.12f, 0.2f).Box(side * 2.9f, 1.9f, -0.05f, 0.34f, 0.12f, 0.2f);
            s.Stuff(Sculpt.Of.Plain);
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 2f - turn * 0.35f;
                s.Paint(Rgb(0xFFF1C9), 1f);
                s.Bar(x, 2.6f + 0.62f, x + turn * 0.68f, 2.6f, 0.36f, -0.14f, 0.1f);
                s.Bar(x, 2.6f - 0.62f, x + turn * 0.68f, 2.6f, 0.36f, -0.14f, 0.1f);
            }
            return s.Done("sign");
        }

        /// <summary>Pale stones along the edge of a gap.</summary>
        private static Mesh EdgeStones()
        {
            var s = new Sculpt();
            s.Stuff(Sculpt.Of.Canvas);      // chalky, worn stone
            for (int i = 0; i < 6; i++)
                s.Paint(Shade(Shapes.Edge, i % 3 == 0 ? 0.92f : i % 3 == 1 ? 0.80f : 0.86f), 0.30f).At(-3.35f + i * 1.34f, (i % 2) * 0.02f, (i % 3 - 1) * 0.02f, 0f, (i % 3 - 1) * 1.6f).Box(0f, 0f, 0f, 1.26f, 0.14f, 0.42f, 0.03f);
            return s.Done("edge");
        }

        /// <summary>One metre long; stretched to the length of the gap.</summary>
        private static Mesh RopeBridge()
        {
            var s = new Sculpt();
            const int planks = 9;
            s.Stuff(Sculpt.Of.Boards);
            for (int i = 0; i < planks; i++)
            {
                float z = (i + 0.5f) / planks - 0.5f;
                s.Paint(Shade(Shapes.Wood, i % 3 == 1 ? 0.86f : i % 3 == 2 ? 1.08f : 1f));
                s.Box((i % 2 - 0.5f) * 0.16f, -0.08f, z, PathWidth + 0.1f, 0.16f, 0.085f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                s.Paint(Shapes.DarkWood);
                s.Box(side * 3.95f, 0.45f, -0.49f, 0.2f, 1.3f, 0.03f).Box(side * 3.95f, 0.45f, 0.49f, 0.2f, 1.3f, 0.03f);
                s.Paint(Rgb(0xE6C79A));
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f - 0.5f, b = (i + 1) / 6f - 0.5f;
                    float ya = 0.55f + 1.7f * a * a, yb = 0.55f + 1.7f * b * b;
                    Matrix4x4 was = s.Place;
                    s.Place = Matrix4x4.TRS(new Vector3(side * 3.95f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), Vector3.one);
                    s.Bar(a, ya, b, yb, 0.05f, 0f, 0.07f);
                    s.Place = was;
                }
            }
            return s.Done("bridge");
        }

        private static Mesh LanternPost()
        {
            var s = new Sculpt();
            s.Paint(Shapes.DarkWood).Pillar(0f, -0.2f, 0f, 0.09f, 0.06f, 1.75f, 6);
            s.Box(0.14f, 1.52f, 0f, 0.4f, 0.06f, 0.06f);
            s.Paint(Shapes.Ink).Pillar(0.3f, 1.36f, 0f, 0.17f, 0.03f, 0.14f, 6);
            s.Paint(Shapes.Warm, 1f).Pillar(0.3f, 1.08f, 0f, 0.11f, 0.15f, 0.28f, 6);
            s.Paint(Shapes.Ink).Pillar(0.3f, 1.02f, 0f, 0.1f, 0.13f, 0.07f, 6);
            return s.Done("lantern");
        }

        private static Mesh Bushes()
        {
            // Thorny scrub growing out of a mossy boulder.
            var s = new Sculpt();
            int first = s.Count;
            s.Stuff(Sculpt.Of.Boulder).Paint(Shade(Shapes.Rock, 1.2f)).Ball(0f, 0.08f, 0.1f, 0.36f, 0.24f, 0.42f, 10);
            s.Roughen(first, 0.05f, 9f).Rounded(first).Fade(first, 0f, 0.3f, new Color(0.6f, 0.65f, 0.7f));
            s.Paint(Raw(0x2E2A24));
            var dice = new System.Random(5);
            Branch(s, Matrix4x4.identity, new Vector3(0.05f, 0.15f, -0.12f), new Vector3(0.3f, 1f, -0.2f), 0.34f, 0.035f, 3, dice);
            Branch(s, Matrix4x4.identity, new Vector3(-0.08f, 0.15f, 0.3f), new Vector3(-0.4f, 1f, 0.3f), 0.28f, 0.03f, 2, dice);
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Plain);
            return s.Done("bush");
        }

        /// <summary>A leaning pole with two torn pennants.</summary>
        private static Mesh Bunting()
        {
            var s = new Sculpt();
            s.At(0f, 0f, 0f, 3f, 0f, -4f).Stuff(Sculpt.Of.Boards).Paint(Shapes.DarkWood).Pillar(0f, -0.2f, 0f, 0.05f, 0.035f, 2.35f, 6);
            s.Stuff(Sculpt.Of.Cloth);
            for (int k = 0; k < 2; k++)
            {
                float top = k == 0 ? 2.08f : 1.62f, tall = k == 0 ? 0.40f : 0.30f, length = k == 0 ? 0.85f : 0.62f;
                int salt = k;
                Func<float, float, Vector3> cloth = (a, b) => new Vector3(0.03f + a * length * (1f - 0.12f * Mathf.Abs(Mathf.Sin(b * 9f + salt))),
                    top - tall * (0.5f + (b - 0.5f) * (1f - 0.62f * a)) - 0.16f * a * a, 0.07f * Mathf.Sin(a * 7f + salt) * a);
                s.Paint(k == 0 ? Rgb(0x7A2320) : Rgb(0x59636E));
                s.Sheet(7, 3, cloth, (a, b) => Vector3.back).Sheet(7, 3, cloth, (a, b) => Vector3.forward);
            }
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Plain);
            return s.Done("flag");
        }

        // ------------------------------------------------------------ hazards

        /// <summary>Jump over: a heavy road barricade, old yellow paint with "up" marks. Height 0.9, depth 0.8.</summary>
        private static Mesh Barrier()
        {
            var s = new Sculpt();
            Color dark = Rgb(0x15120F);
            for (int side = -1; side <= 1; side += 2)
            {
                // Trestle legs, braced.
                s.Stuff(Sculpt.Of.Boards).Paint(Shapes.Wood);
                s.At(side * 0.86f, 0f, 0f, 0f, 90f);
                s.Bar(-0.37f, 0f, -0.10f, 0.84f, 0.12f, 0f, 0.13f).Bar(0.37f, 0f, 0.10f, 0.84f, 0.12f, 0f, 0.13f).Bar(-0.30f, 0.2f, 0.30f, 0.2f, 0.09f, 0f, 0.09f);
                s.At(0f, 0f, 0f);
            }
            s.Paint(Shapes.Wood).Box(0f, 0.84f, 0f, 2.24f, 0.12f, 0.20f);
            for (int face = -1; face <= 1; face += 2)
            {
                // Two broad boards on each side, not quite straight.
                s.Stuff(Sculpt.Of.Planks).Paint(Shapes.Low, 0.33f);
                s.At(0f, 0.66f, face * 0.20f, face * 9f, 0f, face * 0.8f).Box(0f, 0f, 0f, 2.26f, 0.30f, 0.07f);
                s.At(0f, 0.35f, face * 0.25f, face * 9f, 0f, face * -0.5f).Box(0f, 0f, 0f, 2.22f, 0.31f, 0.07f);
                s.At(0f, 0.52f, face * 0.228f, face * 9f, 0f, 0f).Stuff(Sculpt.Of.Plain).Paint(dark);
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * 0.70f;
                    s.Bar(x - 0.23f, -0.17f, x, 0.11f, 0.13f, face * 0.075f, 0.03f).Bar(x + 0.23f, -0.17f, x, 0.11f, 0.13f, face * 0.075f, 0.03f);
                }
                if (face < 0)
                {
                    s.Stuff(Sculpt.Of.Canvas).Paint(Rgb(0xE8D9A0), 0.40f);
                    s.At(0f, 0.66f, face * 0.20f, face * 9f, 0f, face * 0.8f).Wear(0f, 0f, -0.041f, 2.26f, 0.30f, 0.034f, 1);
                    s.At(0f, 0.35f, face * 0.25f, face * 9f, 0f, face * -0.5f).Wear(0f, 0f, -0.041f, 2.22f, 0.31f, 0.030f, 2);
                    s.At(0f, 0.52f, face * 0.228f, face * 9f, 0f, 0f);
                }
                s.Stuff(Sculpt.Of.Iron).Paint(Rgb(0x3A3F46));
                for (int side = -1; side <= 1; side += 2) s.Box(side * 1.07f, 0.0f, face * 0.03f, 0.07f, 0.62f, 0.05f);
            }
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Plain);
            return s.Done("barrier");
        }

        /// <summary>Slide under: a sodden blue sailcloth slung over a beam, with "down" marks. From 1.2 to 2.8 high, depth 0.8.</summary>
        private static Mesh Laundry()
        {
            var s = new Sculpt();
            s.Stuff(Sculpt.Of.Boards);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Paint(Shapes.Wood).At(side * 1.16f, 0f, 0f, 0f, 0f, side * -1.5f).Pillar(0f, 0f, 0f, 0.095f, 0.075f, 2.95f, 7);
                s.Paint(Shapes.DarkWood).At(side * 1.14f, 0f, 0f, 0f, 90f);
                s.Bar(-0.40f, 0.03f, 0f, 0.62f, 0.09f, 0f, 0.09f).Bar(0.40f, 0.03f, 0f, 0.62f, 0.09f, 0f, 0.09f);
            }
            s.At(0f, 0f, 0f, 0f, 0f, 90f).Paint(Shapes.Wood).Pillar(2.76f, -1.25f, 0f, 0.07f, 0.07f, 2.5f, 7);
            s.At(0f, 0f, 0f);
            // One sheet: up the front, over the beam and down the back, with folds that deepen towards the hem.
            Func<float, float, Vector3> cloth = (a, b) =>
            {
                float x = (a - 0.5f) * 2.16f, face = b < 0.5f ? -1f : 1f, down = Mathf.Clamp01((Mathf.Abs(b - 0.5f) - 0.06f) / 0.44f);
                float hem = 1.27f + 0.055f * Mathf.Sin(a * 11f + face) + 0.03f * Mathf.Sin(a * 27f);
                float over = Mathf.Clamp01(Mathf.Abs(b - 0.5f) / 0.06f), fold = Mathf.Sin(a * 19f + face * 1.3f) * 0.6f + Mathf.Sin(a * 33f + 2f) * 0.3f;
                return new Vector3(x + 0.02f * down * Mathf.Sin(a * 40f), Mathf.Lerp(2.86f - 0.05f * over * over, hem, down) - 0.05f * Mathf.Sin(a * Mathf.PI) * (1f - down), face * (0.09f * over + 0.21f * Mathf.Sqrt(down) + 0.055f * fold * down));
            };
            s.Stuff(Sculpt.Of.Sail).Paint(Shapes.High, 0.22f);
            s.Sheet(22, 14, cloth, (a, b) => b < 0.42f ? Vector3.back : b > 0.58f ? Vector3.forward : Vector3.up);
            s.Paint(Shade(Shapes.High, 0.45f)).Sheet(11, 14, cloth, (a, b) => b < 0.42f ? Vector3.forward : b > 0.58f ? Vector3.back : Vector3.down);
            s.Stuff(Sculpt.Of.Canvas).Paint(Shapes.Edge, 0.42f);
            for (int face = -1; face <= 1; face += 2)
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * 0.68f, z = face * 0.365f;
                    s.Bar(x - 0.22f, 2.10f, x, 1.78f, 0.13f, z, 0.03f).Bar(x + 0.22f, 2.10f, x, 1.78f, 0.13f, z, 0.03f);
                }
            // Rope lashings.
            s.Stuff(Sculpt.Of.Plain).Paint(Rgb(0x8A7657));
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++) s.At(side * 1.13f, 2.68f + i * 0.055f, 0f, 0f, i * 25f, i * 9f - 9f).Pillar(0f, 0f, 0f, 0.115f, 0.115f, 0.035f, 7);
            s.At(0f, 0f, 0f);
            return s.Done("laundry");
        }

        /// <summary>Go around: a boarded-up cargo hut in rust-red planks. 2.4 high, one metre deep, stretched to length.</summary>
        private static Mesh Shed()
        {
            var s = new Sculpt();
            Color iron = Rgb(0x3A3F46), post = Rgb(0x3A2A20);
            s.Stuff(Sculpt.Of.Planks).Paint(Shapes.Block, 0.31f).Box(0f, 0.97f, 0f, 2.10f, 1.94f, 0.96f);
            // Corner posts and a sill; thin along the hut, because it is stretched.
            s.Stuff(Sculpt.Of.Boards).Paint(post);
            for (int side = -1; side <= 1; side += 2)
                for (int face = -1; face <= 1; face += 2) s.Box(side * 1.05f, 0.98f, face * 0.475f, 0.17f, 1.96f, 0.045f);
            s.Box(0f, 0.09f, 0f, 2.26f, 0.18f, 0.985f).Box(0f, 1.93f, 0f, 2.26f, 0.13f, 0.985f);
            s.Stuff(Sculpt.Of.Iron).Paint(iron);
            for (int k = -1; k <= 1; k += 2)
                for (int side = -1; side <= 1; side += 2) s.Box(side * 1.065f, 1.0f, k * 0.2f, 0.03f, 1.75f, 0.025f);
            // A shallow roof of overlapping rusty sheets, so its length and speed can be read from above.
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 5; i++)
                {
                    s.At(side * 0.60f, 2.20f + (i % 2) * 0.012f, -0.4f + i * 0.2f, 0f, 0f, side * -20f);
                    s.Stuff(Sculpt.Of.Planks).Paint(Shade(Shapes.Block, i % 2 == 0 ? 1.0f : 0.84f), 0.30f).Box(0f, 0f, 0f, 1.34f, 0.045f, 0.205f);
                }
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Iron).Paint(iron).Box(0f, 2.41f, 0f, 0.2f, 0.06f, 1.0f);
            foreach (int face in new[] { -1, 1 })
            {
                // Gable end, a dark doorway in a frame, and boards nailed across: do not even think about it.
                float z = face * 0.485f;
                s.Stuff(Sculpt.Of.Planks).Paint(Shapes.Block, 0.31f).Slab(new[] { new Vector2(-1.1f, 1.96f), new Vector2(1.1f, 1.96f), new Vector2(0f, 2.38f) }, face * 0.475f, 0.02f);
                s.Stuff(Sculpt.Of.Plain).Paint(Shapes.Ink).Box(0f, 0.84f, z, 1.10f, 1.36f, 0.02f);
                s.Stuff(Sculpt.Of.Boards).Paint(post).Box(-0.58f, 0.84f, z, 0.08f, 1.42f, 0.035f).Box(0.58f, 0.84f, z, 0.08f, 1.42f, 0.035f).Box(0f, 1.55f, z, 1.24f, 0.08f, 0.035f);
                s.Stuff(Sculpt.Of.Planks).Paint(Rgb(0xF2E6CE), 0.42f);
                s.Bar(-0.72f, 0.26f, 0.70f, 1.56f, 0.25f, z + face * 0.018f, 0.014f).Bar(-0.70f, 1.58f, 0.72f, 0.24f, 0.25f, z + face * 0.026f, 0.014f);
                s.Stuff(Sculpt.Of.Iron).Paint(iron);
                foreach (int side in new[] { -1, 1 }) s.Box(side * 0.6f, 0.38f, z + face * 0.034f, 0.05f, 0.05f, 0.01f).Box(side * 0.6f, 1.46f, z + face * 0.034f, 0.05f, 0.05f, 0.01f);
            }
            // Paint rubbed off along the front edges, where cargo has scraped past for years.
            s.Stuff(Sculpt.Of.Canvas).Paint(Rgb(0xC99478), 0.30f);
            for (int side = -1; side <= 1; side += 2) s.Wear(side * 1.05f, 0.98f, -0.503f, 0.17f, 1.90f, 0.026f, side + 3);
            s.Strip(new Vector3(-1.13f, 1.995f, -0.498f), Vector3.right * 2.26f, Vector3.down * 0.036f, 5);
            s.Paint(Rgb(0xE0A584), 0.38f);
            for (int side = -1; side <= 1; side += 2)
                s.Strip(new Vector3(side * 1.225f, 1.995f, -0.512f), new Vector3(side * -1.225f, 0.446f, 0f), new Vector3(0f, -0.045f, 0f), side + 9);
            s.Stuff(Sculpt.Of.Plain);
            return s.Done("shed");
        }

        /// <summary>
        /// A windmill's sail across the whole road, from its hub on one side; it faces both ways, because it may be turned round.
        /// Low: 0.15 to 0.9 above the road once it is down, and yellow. High: 1.25 to 2.8, and blue.
        /// </summary>
        private static Mesh SailArm(bool low)
        {
            var s = new Sculpt();
            const float from = 0.75f, to = 8.45f;
            float half = low ? 0.34f : 0.74f, middle = (from + to) / 2f, wide = to - from;
            s.Stuff(Sculpt.Of.Boards).Paint(Shapes.Wood);
            s.Box(to / 2f, low ? half + 0.02f : -half - 0.02f, 0f, to + 0.5f, 0.13f, 0.15f);
            s.Box(middle, low ? -half : half, 0f, wide, 0.09f, 0.10f);
            for (int i = 0; i <= 6; i++) s.Box(from + wide * i / 6f, 0f, 0f, 0.08f, half * 2f, 0.12f);
            for (int face = -1; face <= 1; face += 2)
            {
                if (low) s.Stuff(Sculpt.Of.Planks).Paint(Shapes.Low, 0.33f); else s.Stuff(Sculpt.Of.Sail).Paint(Shapes.High, 0.22f);
                for (int i = 0; i < 6; i++)
                    s.Box(from + wide * (i + 0.5f) / 6f, (i % 2 - 0.5f) * 0.02f, face * 0.07f, wide / 6f - 0.09f, half * 2f - 0.08f, 0.03f);
                if (low) s.Stuff(Sculpt.Of.Plain).Paint(Rgb(0x15120F)); else s.Stuff(Sculpt.Of.Canvas).Paint(Shapes.Edge, 0.42f);
                for (int i = 0; i < 6; i++)
                {
                    float x = from + wide * (i + 0.5f) / 6f, tip = low ? 0.17f : -0.24f, z = face * 0.10f;
                    s.Bar(x - 0.27f, -tip, x, tip, 0.13f, z, 0.03f).Bar(x + 0.27f, -tip, x, tip, 0.13f, z, 0.03f);
                }
            }
            s.Stuff(Sculpt.Of.Iron).Paint(Rgb(0x3A3F46)).Ball(0f, 0f, 0f, 0.30f, 0.30f, 0.24f, 9, false);
            s.Stuff(Sculpt.Of.Plain);
            return s.Done(low ? "sail low" : "sail high");
        }

        /// <summary>The stump the sail hangs from: what is left of a mill beside the road.</summary>
        private static Mesh SailFoot()
        {
            var s = new Sculpt();
            s.Stuff(Sculpt.Of.Stone).Paint(Raw(0x6A6E72)).Loft(new[] { Sculpt.Circle(9, 0.72f, 0.62f, 0.5f), Sculpt.Circle(9, 0.52f, 0.46f, 0.5f) }, new[] { -0.7f, 1.5f });
            s.Stuff(Sculpt.Of.Boards).Paint(Shapes.DarkWood).Pillar(0f, 1.4f, 0f, 0.24f, 0.17f, 1.5f, 7);
            s.Bar(-0.35f, 1.5f, -0.05f, 2.4f, 0.10f, 0f, 0.10f).Bar(0.35f, 1.5f, 0.05f, 2.4f, 0.10f, 0f, 0.10f);
            s.Stuff(Sculpt.Of.Slates).Paint(Raw(0x3E464F)).Loft(new[] { Sculpt.Circle(9, 0.44f, 0.44f, 0.5f), Sculpt.Circle(9, 0.04f, 0.04f, 0.5f) }, new[] { 2.85f, 3.45f });
            s.Stuff(Sculpt.Of.Plain);
            return s.Done("sail post");
        }

        /// <summary>Go around: a crate in a rope net, as rust-red and crossed out as the hut. One metre deep, stretched to length.</summary>
        private static Mesh Crate()
        {
            var s = new Sculpt();
            Color iron = Rgb(0x3A3F46), rope = Rgb(0x8A7657);
            s.Stuff(Sculpt.Of.Planks).Paint(Shapes.Block, 0.31f).Box(0f, 1.02f, 0f, 2.02f, 1.92f, 0.96f);
            s.Stuff(Sculpt.Of.Iron).Paint(iron);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(side * 0.98f, 1.02f, 0f, 0.14f, 2.0f, 1.0f);
                s.Box(0f, 1.02f + side * 0.94f, 0f, 2.10f, 0.14f, 1.0f);
            }
            foreach (int face in new[] { -1, 1 })
            {
                float z = face * 0.49f;
                s.Stuff(Sculpt.Of.Planks).Paint(Rgb(0xF2E6CE), 0.42f);
                s.Bar(-0.80f, 0.24f, 0.80f, 1.80f, 0.25f, z, 0.018f).Bar(-0.80f, 1.80f, 0.80f, 0.24f, 0.25f, z + face * 0.012f, 0.018f);
                s.Stuff(Sculpt.Of.Plain).Paint(rope);
                for (int k = -1; k <= 1; k += 2) s.Box(k * 0.5f, 1.02f, z + face * 0.022f, 0.05f, 2.04f, 0.012f);
            }
            s.Stuff(Sculpt.Of.Plain).Paint(rope);
            for (int k = -1; k <= 1; k += 2) s.Box(k * 0.5f, 2.05f, 0f, 0.05f, 0.05f, 1.02f);
            return s.Done("cargo");
        }

        /// <summary>The torn, patched balloon that carries it, on four ropes. Stands on the same spot as its crate.</summary>
        private static Mesh Lifter()
        {
            var s = new Sculpt();
            s.Paint(Rgb(0x8A7657));
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 * 2 - 1), z = (i / 2 * 2 - 1);
                s.Bar(x * 0.95f, 2.0f, x * 0.32f, 4.35f, 0.045f, z * 0.45f, 0.045f);
            }
            Color[] skin = { Rgb(0x8E3B2A), Rgb(0xB9A88C), Rgb(0x6E5A4A) };
            const int wedges = 10;
            float[] y = { 4.2f, 4.7f, 5.4f, 6.0f, 6.35f, 6.45f }, r = { 0.38f, 0.95f, 1.22f, 1.0f, 0.5f, 0.03f };
            s.Stuff(Sculpt.Of.Cloth);
            for (int i = 0; i < wedges; i++)
            {
                s.Paint(skin[i * 7 % 3], 0.12f);
                var outlines = new Vector2[y.Length][];
                for (int k = 0; k < y.Length; k++)
                {
                    float a = i * Mathf.PI * 2f / wedges, b = (i + 1) * Mathf.PI * 2f / wedges;
                    outlines[k] = new[] { Vector2.zero, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r[k], new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r[k] };
                }
                s.Loft(outlines, y);
            }
            s.Stuff(Sculpt.Of.Plain);
            return s.Done("cargo balloon");
        }

        /// <summary>A splinter of golden lightning, two crooked blades crossed so it shows from every side.</summary>
        private static Mesh Star(string name, float size, Color color, Color core)
        {
            var s = new Sculpt();
            for (int k = 0; k < 2; k++)
            {
                s.At(0f, 0f, 0f, 0f, k * 90f, 0f);
                for (int layer = 0; layer < 2; layer++)
                {
                    s.Paint(layer == 0 ? color : core, layer == 0 ? 0.75f : 1f);
                    float w = layer == 0 ? 1f : 0.45f, z = layer == 0 ? 0.045f : 0.06f;
                    s.Slab(new[] { new Vector2(0.12f - 0.05f * w, 0.42f) * size, new Vector2(0.12f + 0.03f * w, 0.42f) * size, new Vector2(0.10f * w, 0.02f) * size, new Vector2(-0.15f * w, -0.03f * w) * size }, 0f, z * size);
                    s.Slab(new[] { new Vector2(-0.08f * w, 0.05f * w) * size, new Vector2(0.17f * w, 0.05f * w) * size, new Vector2(-0.10f, -0.42f) * size }, 0f, z * size);
                }
            }
            s.At(0f, 0f, 0f);
            return s.Done(name);
        }

        // ------------------------------------------------------------ scenery

        /// <summary>Grass on top, rock hanging below.</summary>
        private static void Ground(Sculpt s, float x, float y, float z, float radius, float depth, int salt)
        {
            s.At(x, y, z, 0f, salt * 37f);
            int first = s.Count;
            s.Stuff(Sculpt.Of.Rock).Paint(Shapes.Rock).Loft(new[]
            {
                Sculpt.Circle(9, radius * 0.08f, radius * 0.08f), Sculpt.Circle(9, radius * 0.34f, radius * 0.3f, 0.5f),
                Sculpt.Circle(9, radius * 0.66f, radius * 0.62f), Sculpt.Circle(9, radius * 0.94f, radius * 0.92f, 0.5f), Sculpt.Circle(9, radius, radius)
            }, new[] { -depth, -depth * 0.7f, -depth * 0.38f, -depth * 0.12f, 0f });
            s.Roughen(first, radius * 0.07f, y - 0.05f);
            s.Fade(first, y - depth, y, new Color(0.42f, 0.46f, 0.52f)).Stuff(Sculpt.Of.Plain);
            s.Paint(Shapes.Grass).Loft(new[] { Sculpt.Circle(12, radius * 1.03f, radius * 1.03f), Sculpt.Circle(12, radius * 1.05f, radius * 1.05f), Sculpt.Circle(12, radius * 0.92f, radius * 0.92f) },
                new[] { -radius * 0.08f, 0f, radius * 0.06f });
        }

        private static Color Raw(int hex) { return new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, 1f); }

        /// <summary>A crooked old house: stone below, timber and plaster above, a steep slate roof.</summary>
        private static void House(Sculpt s, float x, float y, float z, float turn, float size, int salt)
        {
            Color[] walls = { Raw(0xC2B69C), Raw(0xA8A294), Raw(0xC4AE8C), Raw(0x9C9F98) };
            Color[] slates = { Raw(0x66717D), Raw(0x74645A), Raw(0x5C6C67), Raw(0x6C7080) };
            Color stone = Raw(0x868D94), beam = Raw(0x3E3026), wall = walls[salt % 4];
            float w = 1.25f, d = 1.5f, low = 1.15f, h = 2.35f + (salt % 3) * 0.45f, wide = w + 0.13f, deep = d + 0.13f;
            Matrix4x4 place = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(0f, 0f, (salt % 5 - 2) * 0.7f), Vector3.one * size);
            s.Place = place;
            s.Paint(stone).Stuff(Sculpt.Of.Stone).Box(0f, low / 2f - 0.4f, 0f, w * 2f, low + 0.8f, d * 2f);
            // The upper floor leans out over the lower one.
            s.Paint(wall).Stuff(Sculpt.Of.Plaster).Box(0f, (low + h) / 2f, 0f, wide * 2f, h - low, deep * 2f);
            float rise = 1.75f + (salt % 2) * 0.35f;
            foreach (int end in new[] { -1, 1 })
                s.Slab(new[] { new Vector2(-wide, h), new Vector2(wide, h), new Vector2(0f, h + rise) }, end * (deep - 0.05f), 0.1f);

            s.Paint(beam).Stuff(Sculpt.Of.Boards);
            s.Box(0f, low, 0f, wide * 2f + 0.08f, 0.15f, deep * 2f + 0.08f).Box(0f, h, 0f, wide * 2f + 0.08f, 0.13f, deep * 2f + 0.08f);
            float middle = (low + h) / 2f, tall = h - low;
            foreach (int end in new[] { -1, 1 })
            {
                float face = end * (deep + 0.02f);
                foreach (int side in new[] { -1, 1 })
                {
                    s.Box(side * wide, middle, end * deep, 0.15f, tall, 0.15f);
                    s.Bar(side * (wide - 0.05f), low + 0.1f, side * (wide - 0.55f), h - 0.08f, 0.1f, face, 0.05f);
                    s.Bar(side * wide * 0.62f, h + 0.05f, 0f, h + rise * 0.62f, 0.1f, face - end * 0.02f, 0.05f);
                    s.Box(side * (wide + 0.02f), middle, end * deep * 0.36f, 0.05f, tall, 0.1f);
                    // Rafters under the eaves.
                    s.Bar(side * (wide + 0.36f), h - 0.42f, 0f, h + rise + 0.02f, 0.13f, end * (deep + 0.33f), 0.07f);
                }
                s.Box(0f, h + rise * 0.31f, face, 0.1f, rise * 0.62f, 0.05f);
            }

            // Two slopes of slate in overlapping courses, a little uneven.
            float run = wide + 0.40f, pitch = Mathf.Atan2(rise + 0.44f, run) * Mathf.Rad2Deg, slope = Mathf.Sqrt(run * run + (rise + 0.44f) * (rise + 0.44f));
            const int courses = 5;
            foreach (int side in new[] { -1, 1 })
            {
                s.Paint(slates[(salt / 2 + salt) % 4]).Stuff(Sculpt.Of.Slates);
                for (int k = 0; k < courses; k++)
                {
                    float at = (k + 0.5f) / courses;
                    var middleOf = new Vector3(side * run * (1f - at), h - 0.40f + (rise + 0.44f) * at, 0f);
                    s.Place = place * Matrix4x4.TRS(middleOf, Quaternion.Euler(0f, 0f, -side * (pitch - 2.5f)), Vector3.one);
                    s.Box(0f, 0.05f, ((salt + k) % 3 - 1) * 0.02f, slope / courses + 0.10f, 0.055f, deep * 2f + 0.62f - (k % 2) * 0.04f);
                }
            }
            s.Place = place;
            s.Paint(Shade(beam, 1.3f)).Stuff(Sculpt.Of.Stone).Box(0f, h + rise + 0.09f, 0f, 0.24f, 0.12f, deep * 2f + 0.6f, 0.03f);
            s.Paint(Shade(stone, 0.8f)).Box(wide * 0.52f, h + rise * 0.75f, d * 0.42f, 0.46f, 1.9f, 0.46f);
            s.Paint(Shade(stone, 0.6f)).Box(wide * 0.52f, h + rise * 0.75f + 0.98f, d * 0.42f, 0.58f, 0.12f, 0.58f);
            s.Stuff(Sculpt.Of.Plain).Pillar(wide * 0.52f, h + rise * 0.75f + 1.02f, d * 0.42f, 0.12f, 0.09f, 0.3f, 6);

            // Windows: some lit, some dark, with crossed bars, a sill and shutters.
            int lit = salt;
            foreach (int end in new[] { -1, 1 })
            {
                Window(s, place, new Vector3(-0.52f, middle, end * deep), end < 0 ? 0f : 180f, 0.42f, 0.58f, lit++ % 4 != 1);
                Window(s, place, new Vector3(0.52f, middle, end * deep), end < 0 ? 0f : 180f, 0.42f, 0.58f, lit++ % 3 != 1);
                Window(s, place, new Vector3(0f, h + rise * 0.27f, end * (deep + 0.02f)), end < 0 ? 0f : 180f, 0.30f, 0.36f, lit++ % 3 == 1);
                Window(s, place, new Vector3(end * wide, middle, -0.02f), end < 0 ? 90f : -90f, 0.46f, 0.58f, lit++ % 5 != 2);
                Window(s, place, new Vector3(end * w, low * 0.52f, 0.72f), end < 0 ? 90f : -90f, 0.36f, 0.40f, lit++ % 2 == 0);
            }
            s.Place = place;
            s.Paint(beam).Stuff(Sculpt.Of.Boards).Box(0.1f, 0.42f, -d - 0.01f, 0.74f, 1.06f, 0.08f);
            s.Paint(Shade(beam, 1.5f)).Box(0.1f, 0.40f, -d - 0.05f, 0.56f, 0.94f, 0.05f);
            s.Paint(stone).Stuff(Sculpt.Of.Stone).Box(0.1f, -0.10f, -d - 0.22f, 0.95f, 0.14f, 0.45f);
            s.Stuff(Sculpt.Of.Plain);
        }

        /// <summary>Faces along -z before turning.</summary>
        private static void Window(Sculpt s, Matrix4x4 house, Vector3 at, float turn, float wide, float tall, bool lit)
        {
            Color frame = Raw(0x2A211A);
            s.Place = house * Matrix4x4.TRS(at, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            s.Stuff(Sculpt.Of.Plain).Paint(frame).Box(0f, 0f, 0f, wide + 0.13f, tall + 0.13f, 0.09f);
            if (lit) s.Paint(Shapes.Warm, 0.72f); else s.Paint(Raw(0x10151B));
            s.Panel(0f, 0f, -0.055f, wide, tall);
            s.Paint(frame).Panel(0f, 0f, -0.068f, 0.035f, tall).Panel(0f, tall * 0.12f, -0.068f, wide, 0.035f);
            s.Box(0f, -tall / 2f - 0.07f, -0.08f, wide + 0.22f, 0.055f, 0.14f);
            if (wide < 0.4f) return;
            s.Paint(Raw(0x36403F)).Stuff(Sculpt.Of.Boards);
            s.Panel(-wide / 2f - 0.19f, 0f, -0.06f, 0.22f, tall + 0.06f).Panel(wide / 2f + 0.19f, 0f, -0.06f, 0.22f, tall + 0.06f);
        }

        /// <summary>A bare tree, bent by years of wind.</summary>
        private static void PlantTree(Sculpt s, float x, float y, float z, float size, int salt)
        {
            Matrix4x4 place = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, salt * 50f, 0f), Vector3.one * size);
            s.Paint(Raw(0x2B2621)).Stuff(Sculpt.Of.Rock);
            Branch(s, place, new Vector3(0f, -0.2f, 0f), new Vector3(0.12f, 1f, 0.05f), 1.3f, 0.17f, 3, new System.Random(70 + salt));
            s.Place = Matrix4x4.identity;
            s.Stuff(Sculpt.Of.Plain);
        }

        private static void Branch(Sculpt s, Matrix4x4 place, Vector3 from, Vector3 way, float length, float thick, int left, System.Random dice)
        {
            way.Normalize();
            s.Place = place * Matrix4x4.TRS(from, Quaternion.FromToRotation(Vector3.up, way), Vector3.one);
            s.Pillar(0f, 0f, 0f, thick, thick * 0.62f, length * 1.03f, left > 1 ? 5 : 3, true);
            if (left == 0) return;
            Vector3 end = from + way * length;
            int count = left > 1 ? 3 : 2;
            float spin = (float)dice.NextDouble() * 6.28f;
            for (int i = 0; i < count; i++)
            {
                float a = spin + i * 6.28f / count + (float)dice.NextDouble() * 0.7f, out_ = 0.55f + (float)dice.NextDouble() * 0.45f;
                Vector3 next = way * 0.85f + new Vector3(Mathf.Cos(a) * out_ + 0.28f, 0.22f, Mathf.Sin(a) * out_);
                Branch(s, place, end - way * (length * 0.04f * i), next, length * (0.62f + 0.16f * (float)dice.NextDouble()), thick * 0.55f, left - 1, dice);
            }
        }

        private static Mesh Village(int kind)
        {
            var s = new Sculpt();
            var dice = new System.Random(40 + kind);
            float r = 6.5f + kind * 1.2f;
            Ground(s, 0f, 0f, 0f, r, r * 1.15f, kind + 1);
            int houses = 4 + kind;
            for (int i = 0; i < houses; i++)
            {
                float a = (i + (float)dice.NextDouble() * 0.4f) * Mathf.PI * 2f / houses;
                float d = r * 0.58f;
                House(s, Mathf.Cos(a) * d, r * 0.06f, Mathf.Sin(a) * d, -a * Mathf.Rad2Deg + 90f, 0.85f + (float)dice.NextDouble() * 0.35f, i + kind * 3);
            }
            House(s, 0f, r * 0.06f, 0f, 20f * kind, 1.35f, kind + 5);
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 2f;
                PlantTree(s, Mathf.Cos(a) * r * 0.82f, r * 0.05f, Mathf.Sin(a) * r * 0.82f, 0.7f + (float)dice.NextDouble() * 0.4f, i + kind);
            }
            return s.Done("village");
        }

        /// <summary>Houses clinging to ledges of a tall rock.</summary>
        private static Mesh CliffVillage()
        {
            var s = new Sculpt();
            int first = s.Count;
            s.Stuff(Sculpt.Of.Rock).Paint(Shapes.Rock).Loft(new[]
            {
                Sculpt.Circle(9, 0.6f, 0.6f), Sculpt.Circle(9, 4.5f, 4.2f, 0.5f), Sculpt.Circle(9, 8f, 7.5f), Sculpt.Circle(9, 7.4f, 7f, 0.5f),
                Sculpt.Circle(9, 5.6f, 5.2f), Sculpt.Circle(9, 4.4f, 4.2f, 0.5f)
            }, new[] { -16f, -9f, -1f, 6f, 12f, 17f });
            s.Roughen(first, 0.7f, 16.5f);
            s.Fade(first, -16f, 14f, new Color(0.40f, 0.44f, 0.50f)).Stuff(Sculpt.Of.Plain);
            s.At(0f, 0f, 0f).Paint(Shapes.Grass).Loft(new[] { Sculpt.Circle(10, 4.7f, 4.4f), Sculpt.Circle(10, 4.2f, 4f) }, new[] { 16.6f, 17.3f });
            for (int i = 0; i < 11; i++)
            {
                float a = i * 2.05f, y = -1.5f + i * 1.45f;
                float r = Mathf.Lerp(8.1f, 5.3f, i / 10f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                s.At(x, y, z, 0f, -a * Mathf.Rad2Deg + 90f).Paint(Shapes.Grass).Box(0f, -0.25f, 0f, 4.2f, 0.5f, 3.4f, 0.12f);
                House(s, x, y, z, -a * Mathf.Rad2Deg + 90f, 0.9f, i);
            }
            House(s, 0f, 17.2f, 0f, 15f, 1.3f, 2);
            PlantTree(s, 2.6f, 17.2f, 1.6f, 1f, 1);
            return s.Done("cliff");
        }

        private static Mesh Windmill()
        {
            var s = new Sculpt();
            Ground(s, 0f, 0f, 0f, 4.2f, 5.6f, 2);
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Stone).Paint(Raw(0x6A6E72)).Loft(new[] { Sculpt.Circle(12, 1.7f, 1.7f, 0.5f), Sculpt.Circle(12, 1.1f, 1.1f, 0.5f) }, new[] { 0.1f, 5.6f });
            s.Stuff(Sculpt.Of.Slates).Paint(Raw(0x3E464F)).Loft(new[] { Sculpt.Circle(12, 1.35f, 1.35f, 0.5f), Sculpt.Circle(12, 0.08f, 0.08f, 0.5f) }, new[] { 5.5f, 7.3f }).Stuff(Sculpt.Of.Plain);
            s.Paint(Shapes.Warm, 1f).Box(0f, 1.4f, -1.52f, 0.7f, 1.3f, 0.2f).Box(0f, 3.7f, -1.3f, 0.5f, 0.7f, 0.15f);
            s.Box(1.35f, 2.8f, 0f, 0.15f, 0.7f, 0.5f).Box(-1.35f, 2.8f, 0f, 0.15f, 0.7f, 0.5f);
            s.Paint(Shapes.DarkWood).Box(0f, 5.4f, -1.3f, 0.3f, 0.3f, 0.9f);
            House(s, 2.6f, 0.2f, 1.2f, 30f, 0.6f, 1);
            PlantTree(s, -2.7f, 0.2f, 0.6f, 0.8f, 1);
            return s.Done("mill");
        }

        /// <summary>Turns around its own middle, facing along -z.</summary>
        private static Mesh MillSails()
        {
            var s = new Sculpt();
            for (int i = 0; i < 4; i++)
            {
                s.At(0f, 0f, 0f, 0f, 0f, i * 90f + 12f);
                s.Paint(Shapes.DarkWood).Box(0f, 1.9f, 0f, 0.13f, 3.8f, 0.1f);
                s.Paint(Rgb(0xEAD9EE)).Box(0.45f, 2.3f, 0.02f, 0.75f, 2.7f, 0.05f);
                s.Paint(Rgb(0x7A2E2C)).Box(0.45f, 3.3f, 0f, 0.77f, 0.5f, 0.06f).Box(0.45f, 1.5f, 0f, 0.77f, 0.4f, 0.06f);
            }
            s.At(0f, 0f, 0f).Paint(Shapes.Ink).Ball(0f, 0f, -0.06f, 0.25f, 0.25f, 0.2f, 7, false);
            return s.Done("sails");
        }

        private static Mesh TreeIsland()
        {
            var s = new Sculpt();
            Ground(s, 0f, 0f, 0f, 2.8f, 4.2f, 3);
            PlantTree(s, -0.7f, 0.15f, 0.3f, 1.35f, 0);
            PlantTree(s, 1.2f, 0.15f, -0.5f, 1f, 3);
            s.At(0f, 0f, 0f).Paint(Shapes.Rock).Ball(0.4f, 0.3f, 1.3f, 0.6f, 0.5f, 0.5f, 6, false);
            return s.Done("trees");
        }

        private static Mesh HotAir()
        {
            var s = new Sculpt();
            // Two-coloured envelope, made in wedges.
            Color[] stripes = { Rgb(0xD9598C), Rgb(0xF3D3E4) };
            const int wedges = 12;
            int skin = s.Count;
            s.Stuff(Sculpt.Of.Cloth);
            float[] y = { -2.5f, -1.5f, 0f, 1.5f, 2.5f, 2.9f };
            float[] r = { 0.55f, 1.65f, 2.6f, 2.35f, 1.25f, 0.05f };
            for (int i = 0; i < wedges; i++)
            {
                s.Paint(stripes[i % 2], 0.3f);
                var outlines = new Vector2[y.Length][];
                for (int k = 0; k < y.Length; k++)
                {
                    float a = i * Mathf.PI * 2f / wedges, b = (i + 1) * Mathf.PI * 2f / wedges;
                    outlines[k] = new[] { Vector2.zero, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r[k], new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r[k] };
                }
                s.Loft(outlines, y);
            }
            s.LitFrom(skin, -2.6f, 2.4f, new Color(1f, 0.72f, 0.42f), 0.66f, 0.12f).Stuff(Sculpt.Of.Plain);
            s.Paint(Shapes.Warm, 1f).Pillar(0f, -2.62f, 0f, 0.4f, 0.52f, 0.14f, 8);
            s.Paint(Rgb(0xE6C79A));
            for (int i = 0; i < 4; i++) s.At((i % 2 - 0.5f) * 0.8f, -3.2f, (i / 2 - 0.5f) * 0.8f).Box(0f, 0f, 0f, 0.05f, 1.3f, 0.05f);
            s.At(0f, 0f, 0f).Paint(Shapes.Wood).Box(0f, -4.1f, 0f, 1.05f, 0.75f, 1.05f, 0.1f);
            s.Paint(Shapes.DarkWood).Box(0f, -3.72f, 0f, 1.15f, 0.12f, 1.15f);
            return s.Done("balloon");
        }

        private static Mesh KiteWithTail()
        {
            var s = new Sculpt();
            Color a = Rgb(0xE8699B), b = Rgb(0x8FD8D2);
            s.Paint(a, 0.25f).Slab(new[] { new Vector2(0f, 1.2f), new Vector2(-0.8f, 0.2f), new Vector2(0f, 0.2f) }, 0f, 0.05f);
            s.Paint(b, 0.25f).Slab(new[] { new Vector2(0f, 1.2f), new Vector2(0.8f, 0.2f), new Vector2(0f, 0.2f) }, 0f, 0.05f);
            s.Paint(b, 0.25f).Slab(new[] { new Vector2(0f, -1.3f), new Vector2(-0.8f, 0.2f), new Vector2(0f, 0.2f) }, 0f, 0.05f);
            s.Paint(a, 0.25f).Slab(new[] { new Vector2(0f, -1.3f), new Vector2(0.8f, 0.2f), new Vector2(0f, 0.2f) }, 0f, 0.05f);
            for (int i = 0; i < 5; i++)
            {
                float y = -1.5f - i * 0.55f, x = Mathf.Sin(i * 1.3f) * 0.28f;
                s.Paint(Shapes.Edge).Bar(x, y + 0.2f, Mathf.Sin((i + 1) * 1.3f) * 0.28f, y - 0.35f, 0.04f, 0f, 0.03f);
                s.Paint(i % 2 == 0 ? a : b, 0.25f);
                s.Slab(new[] { new Vector2(x, y), new Vector2(x - 0.26f, y + 0.14f), new Vector2(x - 0.26f, y - 0.14f) }, 0f, 0.04f);
                s.Slab(new[] { new Vector2(x, y), new Vector2(x + 0.26f, y + 0.14f), new Vector2(x + 0.26f, y - 0.14f) }, 0f, 0.04f);
            }
            return s.Done("kite");
        }

        private static Mesh Rocks()
        {
            var s = new Sculpt();
            Ground(s, 0f, 0f, 0f, 1.6f, 2.6f, 4);
            Ground(s, 2.6f, -1.3f, 0.8f, 0.8f, 1.4f, 5);
            Ground(s, -2.1f, 0.9f, -0.6f, 0.6f, 1.1f, 6);
            return s.Done("rocks");
        }

        /// <summary>What is left of an airship: bare ribs, torn cloth and a broken cabin, come down across an island.</summary>
        private static Mesh Airship()
        {
            var s = new Sculpt();
            Ground(s, 0f, 0f, 0f, 5.2f, 5.5f, 9);
            Color rib = Raw(0x4A4038), cloth = Rgb(0x8A5A48), cloth2 = Rgb(0x9C9284);
            const int hoops = 9, around = 12;
            var tilt = Matrix4x4.TRS(new Vector3(0f, 2.2f, 0f), Quaternion.Euler(-9f, 0f, 7f), Vector3.one);
            Func<int, float> radius = h => 3.1f * Mathf.Sqrt(Mathf.Max(0.04f, 1f - Mathf.Pow((h - 3.6f) / 5.4f, 2f)));
            Func<int, int, Vector3> at = (h, a) =>
            {
                float angle = a * Mathf.PI * 2f / around, r = radius(h) * (1f - 0.12f * Mathf.Max(0f, Mathf.Sin(angle * 2f + h)));
                return new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, (h - 4f) * 2.1f);
            };
            for (int h = 0; h < hoops; h++)
                for (int a = 0; a < around; a++)
                {
                    bool broken = (h * 7 + a * 5) % 11 == 0 || h > 6 && a > 1 && a < 5;
                    s.Stuff(Sculpt.Of.Iron).Paint(rib);
                    if (!broken) Rod(s, tilt, at(h, a), at(h, a + 1), 0.13f);
                    if (h == hoops - 1) continue;
                    if (a % 2 == 0 && !broken) Rod(s, tilt, at(h, a), at(h + 1, a), 0.10f);
                    // Cloth is still stretched over some of it.
                    if ((h * 5 + a * 3) % 7 > 4 || h > 6) continue;
                    s.Place = tilt;
                    s.Stuff(Sculpt.Of.Canvas).Paint((h + a) % 3 == 0 ? cloth2 : cloth);
                    int hh = h, aa = a;
                    Func<float, float, Vector3> patch = (u, v) =>
                    {
                        Vector3 p = Vector3.Lerp(Vector3.Lerp(at(hh, aa), at(hh, aa + 1), u), Vector3.Lerp(at(hh + 1, aa), at(hh + 1, aa + 1), u), v * (0.82f + 0.18f * Mathf.Sin(u * 9f + hh)));
                        return p * 1.015f - Vector3.up * (0.22f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI));
                    };
                    s.Sheet(3, 2, patch, (u, v) => Vector3.up).Sheet(3, 2, patch, (u, v) => Vector3.down);
                }
            // The cabin, half off, one lamp still burning.
            s.At(0.6f, 0.75f, -2.2f, 6f, 8f, -12f).Stuff(Sculpt.Of.Boards).Paint(Raw(0x4E3A2C)).Box(0f, 0f, 0f, 1.7f, 1.3f, 4.2f, 0.1f);
            s.Stuff(Sculpt.Of.Plain).Paint(Shapes.Warm, 0.8f);
            for (int side = -1; side <= 1; side += 2) s.Box(side * 0.86f, 0.15f, -0.9f, 0.03f, 0.4f, 0.55f);
            s.Paint(Raw(0x10151B));
            for (int side = -1; side <= 1; side += 2) s.Box(side * 0.86f, 0.15f, 0.4f, 0.03f, 0.4f, 0.55f);
            s.At(-2.9f, 0.3f, 1.6f, 0f, 24f, 9f).Stuff(Sculpt.Of.Planks).Paint(Shade(Shapes.Block, 0.7f)).Box(0f, 0.4f, 0f, 1.1f, 0.9f, 1.1f);
            s.At(2.9f, 0.2f, 2.2f, 0f, -31f, 0f).Paint(Raw(0x6A5642)).Box(0f, 0.35f, 0f, 0.9f, 0.8f, 0.9f);
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Plain);
            return s.Done("wreck");
        }

        /// <summary>
        /// An airship's hull along y: cloth on rings of the given sizes. Where the cloth is torn its ribs show, and
        /// where it is broken not even those are left.
        /// </summary>
        private static void Hull(Sculpt s, Matrix4x4 place, float[] size, float each, Func<int, int, bool> torn, Func<int, int, bool> broken, Color cloth, Color band)
        {
            const int around = 12;
            Func<int, int, Vector3> at = (h, a) =>
            {
                float angle = a * Mathf.PI * 2f / around;
                return new Vector3(Mathf.Cos(angle) * size[h], h * each, Mathf.Sin(angle) * size[h]);
            };
            Func<int, int, bool> open = (h, a) => h < 0 || h >= size.Length - 1 || torn(h, (a + around) % around);
            for (int h = 0; h < size.Length; h++)
                for (int a = 0; a < around; a++)
                {
                    s.Stuff(Sculpt.Of.Iron).Paint(Raw(0x4A4038));
                    bool gone = broken(h, a);
                    if (!gone && size[h] > 0.3f && (open(h, a) || open(h - 1, a))) Rod(s, place, at(h, a), at(h, a + 1), 0.13f);
                    if (h == size.Length - 1) continue;
                    if (!gone && a % 2 == 0 && (open(h, a) || open(h, a - 1))) Rod(s, place, at(h, a), at(h + 1, a), 0.11f);
                    if (torn(h, a)) continue;
                    s.Place = place;
                    s.Stuff(Sculpt.Of.Canvas).Paint(a % 4 == 0 ? band : cloth);
                    int hh = h, aa = a;
                    // The cloth sags between the ribs, and its loose edges are ragged.
                    bool loose = open(h + 1, a);
                    Func<float, float, Vector3> patch = (u, v) =>
                    {
                        float far = loose ? v * (0.80f + 0.20f * Mathf.Sin(u * 11f + aa * 2.3f)) : v;
                        Vector3 p = Vector3.Lerp(Vector3.Lerp(at(hh, aa), at(hh, aa + 1), u), Vector3.Lerp(at(hh + 1, aa), at(hh + 1, aa + 1), u), far);
                        float sag = 1f - 0.035f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI);
                        return new Vector3(p.x * sag, p.y, p.z * sag);
                    };
                    float mid = (a + 0.5f) * Mathf.PI * 2f / around;
                    Vector3 outwards = new Vector3(Mathf.Cos(mid), 0f, Mathf.Sin(mid));
                    s.Sheet(2, 2, patch, (u, v) => outwards);
                    if (open(h, a + 1) || open(h, a - 1) || loose || open(h - 1, a)) s.Sheet(2, 2, patch, (u, v) => -outwards);
                }
            s.Place = Matrix4x4.identity;
        }

        /// <summary>A great airship with nobody at the wheel, torn open but still afloat. It lies along z, nose forward.</summary>
        private static Mesh Adrift()
        {
            var s = new Sculpt();
            float[] size = { 0.55f, 1.5f, 2.35f, 2.95f, 3.2f, 3.15f, 2.8f, 2.1f, 1.1f, 0.1f };
            const float each = 2.35f, start = -11f;
            Matrix4x4 lie = Matrix4x4.TRS(new Vector3(0f, 0f, start), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            Func<int, int, bool> torn = (h, a) => h >= 2 && h <= 4 && a > 4 && a < 10 - h % 2 || h == 6 && a < 3 || h == 1 && a == 11 || (h * 5 + a * 3) % 17 == 0 && h < 8;
            Hull(s, lie, size, each, torn, (h, a) => h == 3 && a == 6 || h == 4 && a == 7, Rgb(0xA08C78), Rgb(0x96483A));
            // Tail fins, one of them half gone.
            s.Stuff(Sculpt.Of.Canvas).Paint(Rgb(0x96483A));
            for (int i = 0; i < 4; i++)
            {
                s.Place = Matrix4x4.TRS(new Vector3(0f, 0f, start), Quaternion.Euler(0f, 0f, i * 90f + 45f) * Quaternion.Euler(0f, -90f, 0f), Vector3.one);
                float tip = i == 1 ? 1.5f : 3.1f;
                s.Slab(new[] { new Vector2(-0.6f, 0.4f), new Vector2(4.0f, 1.9f), new Vector2(1.7f, tip), new Vector2(-0.7f, tip * 0.95f) }, 0f, 0.10f);
            }
            // The cabin hangs from its last ropes, a lamp or two still lit.
            Matrix4x4 cabin = Matrix4x4.TRS(new Vector3(0.2f, -4.3f, 1.2f), Quaternion.Euler(9f, 0f, -7f), Vector3.one);
            s.Place = cabin;
            s.Stuff(Sculpt.Of.Boards).Paint(Raw(0x4E3A2C)).Box(0f, 0f, 0f, 1.6f, 1.35f, 5.4f, 0.12f).Paint(Raw(0x35281F)).Box(0f, 0.76f, 0f, 1.85f, 0.14f, 5.8f);
            s.Stuff(Sculpt.Of.Plain);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                {
                    if ((i + side + 1) % 3 == 0) s.Paint(Shapes.Warm, 0.8f); else s.Paint(Raw(0x10151B));
                    s.Box(side * 0.81f, 0.18f, -1.9f + i * 1.25f, 0.04f, 0.46f, 0.62f);
                }
            s.Stuff(Sculpt.Of.Plain);
            for (int i = 0; i < 6; i++)
            {
                float z = -2.5f + (i / 2) * 2.5f, x = i % 2 == 0 ? -0.75f : 0.75f;
                if (i == 4) continue;
                s.Paint(Raw(0x3A322A));
                Rod(s, Matrix4x4.identity, cabin.MultiplyPoint(new Vector3(x, 0.7f, z)), new Vector3(x * 1.7f, -2.5f, z + 1.2f), 0.07f);
            }
            // Ropes and rags trail below.
            for (int i = 0; i < 5; i++)
            {
                float z = -8f + i * 3.9f, x = Mathf.Sin(i * 2.4f) * 1.4f, down = 2.2f + (i * 7 % 5) * 0.7f;
                s.Paint(Raw(0x3A322A));
                Rod(s, Matrix4x4.identity, new Vector3(x, -1.7f, z), new Vector3(x - 0.3f, -2.0f - down, z - 0.7f), 0.05f);
                if (i % 2 == 1) continue;
                s.At(x - 0.3f, -2.0f - down, z - 0.7f, 0f, 90f).Stuff(Sculpt.Of.Cloth).Paint(Rgb(0x96483A));
                s.Slab(new[] { new Vector2(-0.35f, 0.5f), new Vector2(0.35f, 0.4f), new Vector2(0.12f, -1.1f) }, 0f, 0.04f);
                s.Stuff(Sculpt.Of.Plain);
            }
            s.At(0f, 0f, 0f);
            return s.Done("hulk");
        }

        /// <summary>The front half of an airship, driven nose up into an island. The tip is about 12 above the ground.</summary>
        private static Mesh BrokenNose()
        {
            var s = new Sculpt();
            Ground(s, 0f, 0f, 0f, 4.2f, 5.5f, 11);
            float[] size = { 2.75f, 3.0f, 2.9f, 2.55f, 1.9f, 1.05f, 0.12f };
            Matrix4x4 stand = Matrix4x4.TRS(new Vector3(-0.5f, -0.7f, 0f), Quaternion.Euler(9f, 0f, -14f), Vector3.one);
            Func<int, int, bool> torn = (h, a) => (h + a * 2) % 7 < 2 && h < 5 || h < 2 && (a + h) % 5 < 2 || h == 2 && a > 6 && a < 10;
            Hull(s, stand, size, 2.15f, torn, (h, a) => h < 5 && (h * 7 + a * 5) % 13 == 0, Rgb(0xA8967E), Rgb(0x3F6A72));
            s.Place = stand;
            s.Stuff(Sculpt.Of.Iron).Paint(Rgb(0x6A5A3C)).Pillar(0f, 12.6f, 0f, 0.42f, 0.16f, 0.7f, 8);
            s.At(3.0f, 0.1f, -1.6f, 6f, 35f, 12f).Stuff(Sculpt.Of.Planks).Paint(Raw(0x6A5642)).Box(0f, 0.4f, 0f, 1.0f, 0.9f, 1.0f);
            s.At(2.6f, 0.05f, 1.7f, 0f, -20f, 4f).Stuff(Sculpt.Of.Boards).Paint(Raw(0x4E3A2C)).Box(0f, 0.12f, 0f, 2.6f, 0.12f, 0.35f);
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Plain);
            return s.Done("prow");
        }

        /// <summary>Where airships used to tie up: a leaning iron tower with a lamp on top, 13.2 above its foot.</summary>
        private static Mesh MooringMast()
        {
            var s = new Sculpt();
            Ground(s, 0f, 0f, 0f, 2.6f, 4.6f, 13);
            Matrix4x4 lean = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 3.5f));
            const int floors = 6;
            const float each = 2f;
            Func<int, int, Vector3> at = (f, c) =>
            {
                float half = Mathf.Lerp(1.35f, 0.38f, f / (float)floors), a = c * Mathf.PI / 2f + Mathf.PI / 4f;
                return new Vector3(Mathf.Cos(a) * half * 1.3f, f * each, Mathf.Sin(a) * half * 1.3f);
            };
            s.Stuff(Sculpt.Of.Iron);
            for (int f = 0; f < floors; f++)
                for (int c = 0; c < 4; c++)
                {
                    s.Paint(Rgb(f % 2 == 0 ? 0x7C4034 : 0x8C8474));
                    Rod(s, lean, at(f, c), at(f + 1, c), 0.16f);
                    if ((f * 3 + c) % 7 != 2) Rod(s, lean, at(f, c), at(f + 1, c + 1), 0.08f);
                    if ((f * 5 + c) % 9 != 4) Rod(s, lean, at(f + 1, c), at(f + 1, c + 1), 0.09f);
                }
            s.Place = lean;
            s.Stuff(Sculpt.Of.Boards).Paint(Raw(0x4E3A2C)).Box(0f, floors * each + 0.05f, 0f, 1.9f, 0.14f, 1.9f);
            s.Stuff(Sculpt.Of.Iron).Paint(Rgb(0x3A3F46)).Pillar(0f, 12.1f, 0f, 0.30f, 0.22f, 0.5f, 8);
            s.Stuff(Sculpt.Of.Plain).Paint(Shapes.Warm, 1f).Ball(0f, 12.95f, 0f, 0.36f, 0.42f, 0.36f, 8);
            // The arm that held the nose of a ship, with a rope and a torn pennant left on it.
            s.Paint(Rgb(0x3A3F46));
            Rod(s, lean, new Vector3(0f, 11.2f, 0f), new Vector3(3.0f, 11.9f, 0f), 0.14f);
            Rod(s, lean, new Vector3(0f, 9.6f, 0f), new Vector3(1.9f, 11.6f, 0f), 0.09f);
            s.Paint(Raw(0x3A322A));
            Rod(s, lean, new Vector3(2.9f, 11.8f, 0f), new Vector3(2.7f, 7.6f, 0.2f), 0.05f);
            s.Place = lean;
            s.Stuff(Sculpt.Of.Cloth).Paint(Rgb(0x96483A));
            s.Slab(new[] { new Vector2(1.0f, 11.35f), new Vector2(2.2f, 11.6f), new Vector2(1.9f, 9.9f), new Vector2(1.45f, 8.8f) }, 0.02f, 0.05f);
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Plain);
            return s.Done("mast");
        }

        private static void Rod(Sculpt s, Matrix4x4 place, Vector3 from, Vector3 to, float thick)
        {
            s.Place = place * Matrix4x4.TRS((from + to) / 2f, Quaternion.LookRotation(to - from), Vector3.one);
            s.Box(0f, 0f, 0f, thick, thick, (to - from).magnitude + thick * 0.6f);
            s.Place = Matrix4x4.identity;
        }

        /// <summary>A black splinter of rock with an iron mast that draws the lightning. The tip is 13.4 above its foot.</summary>
        private static Mesh Needle()
        {
            var s = new Sculpt();
            int first = s.Count;
            s.Stuff(Sculpt.Of.Rock).Paint(Shade(Shapes.Rock, 0.8f)).Loft(new[]
            {
                Sculpt.Circle(7, 0.3f, 0.3f), Sculpt.Circle(7, 1.9f, 1.5f, 0.4f), Sculpt.Circle(7, 2.5f, 2.1f), Sculpt.Circle(7, 1.7f, 1.4f, 0.5f), Sculpt.Circle(7, 0.9f, 0.8f), Sculpt.Circle(7, 0.25f, 0.2f)
            }, new[] { -9f, -4f, 0f, 4f, 7.5f, 10.5f });
            s.Roughen(first, 0.55f, 10f);
            s.Fade(first, -9f, 6f, new Color(0.40f, 0.44f, 0.50f));
            int small = s.Count;
            s.At(2.4f, -1.5f, 0.8f, 0f, 40f, -9f).Loft(new[] { Sculpt.Circle(6, 0.2f, 0.2f), Sculpt.Circle(6, 0.9f, 0.8f), Sculpt.Circle(6, 0.5f, 0.45f, 0.5f), Sculpt.Circle(6, 0.08f, 0.08f) }, new[] { -4f, -1f, 2f, 5f });
            s.Roughen(small, 0.3f, 3f);
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Iron).Paint(Rgb(0x3A3F46)).Pillar(0f, 9.8f, 0f, 0.10f, 0.03f, 3.6f, 5);
            for (int i = 0; i < 3; i++) s.At(0f, 11.2f + i * 0.6f, 0f, 90f, i * 60f).Box(0f, 0f, 0f, 1.3f - i * 0.35f, 0.05f, 0.05f);
            s.At(0f, 0f, 0f).Stuff(Sculpt.Of.Plain);
            return s.Done("spire");
        }

        private static Mesh Beacon()
        {
            var s = new Sculpt();
            Ground(s, 0f, 0f, 0f, 3.4f, 6f, 7);
            Color a = Rgb(0xE3D2E6), b = Rgb(0x8C3F72);
            s.At(0f, 0f, 0f);
            for (int i = 0; i < 5; i++)
            {
                float low = Mathf.Lerp(1.25f, 0.75f, i / 5f), high = Mathf.Lerp(1.25f, 0.75f, (i + 1) / 5f);
                s.Paint(i % 2 == 0 ? a : b).Pillar(0f, 0.1f + i * 1.5f, 0f, low, high, 1.5f, 9);
            }
            s.Paint(Shapes.Ink).Pillar(0f, 7.6f, 0f, 1.1f, 1.1f, 0.18f, 9);
            s.Paint(Shapes.Warm, 1f).Pillar(0f, 7.75f, 0f, 0.55f, 0.55f, 0.95f, 8);
            s.Paint(b).Pillar(0f, 8.7f, 0f, 0.85f, 0.05f, 0.8f, 9);
            House(s, 1.9f, 0.2f, 0.6f, 70f, 0.55f, 3);
            return s.Done("beacon");
        }
    }
}
