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
        public readonly Mesh Spark, Ring;
        public readonly Mesh[] Villages = new Mesh[3];
        public readonly Mesh Cliff, Mill, Sails, Tree, Balloon, Kite, Islet, Lighthouse;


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
            Spark = Star();
            Ring = new Sculpt().Paint(Shapes.Ring, 0.75f).Hoop(1.3f, 0.085f).Paint(Shapes.Edge, 1f).Hoop(1.3f, 0.03f, 28, 4).Done("ring");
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
            s.Paint(Shapes.Rock).Loft(new[]
            {
                Sculpt.Rect(0.15f, 0.15f, 0.05f), Sculpt.Rect(1.3f, 1.1f, 0.4f), Sculpt.Rect(2.7f, 2.0f, 0.6f), Sculpt.Rect(3.7f, 2.5f, 0.5f), Sculpt.Rect(4.05f, 2.5f, 0.05f)
            }, new[] { -deep, -deep * 0.72f, -deep * 0.42f, -1.5f, -0.5f });
            s.Roughen(first, 0.32f, -0.8f);
            s.Fade(first, -deep, -0.5f, new Color(0.40f, 0.44f, 0.50f));

            s.Paint(Shapes.Grout).Box(0f, -0.32f, 0f, PathWidth + 0.5f, 0.5f, TileLength);

            // Paving stones: one lane is one stone wide, so the lanes read clearly.
            for (int lane = -1; lane <= 1; lane++)
                for (int k = 0; k < 2; k++)
                {
                    // Some stones are whole, some are split in two or three.
                    int cut = (kind + lane + 1 + k * 2) % 4;
                    float z = -1.25f + k * 2.5f, x = lane * 2.5f;
                    if (cut == 1) { Stone(s, dice, x, z - 0.61f, 1.16f, 0.56f); Stone(s, dice, x, z + 0.61f, 1.16f, 0.56f); }
                    else if (cut == 2)
                    {
                        Stone(s, dice, x - 0.6f, z, 0.56f, 1.18f);
                        Stone(s, dice, x + 0.6f, z - 0.61f, 0.56f, 0.56f);
                        Stone(s, dice, x + 0.6f, z + 0.61f, 0.56f, 0.56f);
                    }
                    else if (cut == 3) { Stone(s, dice, x, z + 0.72f, 1.16f, 0.45f); Stone(s, dice, x, z - 0.48f, 1.16f, 0.69f); }
                    else Stone(s, dice, x, z, 1.16f, 1.18f);
                }

            // Grass spilling over both sides.
            for (int side = -1; side <= 1; side += 2)
            {
                s.At(0f, 0f, 0f).Paint(Shapes.Grass);
                s.Box(side * (Half + 0.26f), -0.1f, 0f, 0.62f, 0.3f, TileLength);
                for (int i = 0; i < 5; i++)
                {
                    float z = -2.1f + i * 1.05f + ((float)dice.NextDouble() - 0.5f) * 0.5f;
                    float drop = 0.35f + (float)dice.NextDouble() * 0.55f;
                    s.Paint(Shade(Shapes.Grass, 0.72f + (float)dice.NextDouble() * 0.2f));
                    s.At(side * (Half + 0.5f), -0.05f, z, 180f).Pillar(0f, 0f, 0f, 0.34f, 0.02f, drop, 5);
                    s.Paint(Shade(Shapes.Grass, 1.05f + (float)dice.NextDouble() * 0.3f));
                    s.At(side * (Half + 0.28f), 0.02f, z + 0.3f, 0f, 0f, side * -14f).Pillar(0f, 0f, 0f, 0.09f, 0f, 0.24f + (float)dice.NextDouble() * 0.16f, 4);
                }
            }
            return s.Done("path");
        }

        private static void Stone(Sculpt s, System.Random dice, float x, float z, float halfX, float halfZ)
        {
            float tone = 0.88f + (float)dice.NextDouble() * 0.22f, warm = ((float)dice.NextDouble() - 0.5f) * 0.03f;
            Color c = Shade(Shapes.Paving, tone);
            s.Paint(new Color(c.r + warm, c.g + warm * 0.5f, c.b));
            s.At(x, 0f, z).Loft(new[] { Sculpt.Rect(halfX, halfZ), Sculpt.Rect(halfX - 0.05f, halfZ - 0.05f) }, new[] { -0.09f, 0f });
        }

        private static Mesh CornerPlatform()
        {
            var s = new Sculpt();
            int first = s.Count;
            s.Paint(Shapes.Rock).Loft(new[]
            {
                Sculpt.Rect(0.2f, 0.2f, 0.05f), Sculpt.Rect(1.6f, 1.5f, 0.5f), Sculpt.Rect(3.0f, 2.8f, 0.8f), Sculpt.Rect(3.8f, 3.5f, 0.6f), Sculpt.Rect(4.05f, 3.75f, 0.05f)
            }, new[] { -9f, -6.5f, -3.6f, -1.5f, -0.5f });
            s.Roughen(first, 0.4f, -0.8f);
            s.Fade(first, -9f, -0.5f, new Color(0.40f, 0.44f, 0.50f));
            s.Paint(Shapes.Grout).Box(0f, -0.32f, 0f, PathWidth + 0.6f, 0.5f, PathWidth);
            // A pale round plaza, plain to see from far away.
            s.Paint(Shade(Shapes.Paving, 1.12f)).Loft(new[] { Sculpt.Rect(4.0f, 3.7f, 0.3f), Sculpt.Rect(3.92f, 3.62f, 0.3f) }, new[] { -0.08f, 0f });
            s.Paint(Shapes.Plaza).Loft(new[] { Sculpt.Circle(20, 3.35f, 3.35f), Sculpt.Circle(20, 3.3f, 3.3f) }, new[] { 0f, 0.012f });
            s.Paint(Shade(Shapes.Paving, 1.05f)).Loft(new[] { Sculpt.Circle(20, 2.2f, 2.2f), Sculpt.Circle(20, 2.2f, 2.2f) }, new[] { 0.01f, 0.02f });
            s.Paint(Shapes.Plaza).Loft(new[] { Sculpt.Circle(20, 1.9f, 1.9f), Sculpt.Circle(20, 1.9f, 1.9f) }, new[] { 0.02f, 0.03f });
            return s.Done("corner");
        }

        /// <summary>Three glowing arrow heads on a dark board. Turn +1 points right.</summary>
        private static Mesh Sign(int turn)
        {
            var s = new Sculpt();
            s.Paint(Shapes.DarkWood);
            s.Pillar(-2.9f, 0f, 0.12f, 0.13f, 0.11f, 3.9f, 6).Pillar(2.9f, 0f, 0.12f, 0.13f, 0.11f, 3.9f, 6);
            s.Paint(Shapes.Wood).Box(0f, 2.6f, 0.05f, 6.7f, 2.2f, 0.16f, 0.05f);
            s.Paint(Shapes.Ink).Box(0f, 2.6f, -0.02f, 6.4f, 1.9f, 0.14f, 0.04f);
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
            for (int i = 0; i < 6; i++)
                s.Paint(Shade(Shapes.Edge, i % 2 == 0 ? 1f : 0.93f), 0.35f).Box(-3.35f + i * 1.34f, 0f, 0f, 1.28f, 0.14f, 0.42f, 0.04f);
            return s.Done("edge");
        }

        /// <summary>One metre long; stretched to the length of the gap.</summary>
        private static Mesh RopeBridge()
        {
            var s = new Sculpt();
            const int planks = 9;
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
            var s = new Sculpt();
            s.Paint(Shade(Shapes.Grass, 0.85f)).Ball(0f, 0.16f, 0f, 0.34f, 0.28f, 0.36f, 7, false);
            s.Paint(Shade(Shapes.Grass, 1.1f)).Ball(0.12f, 0.2f, 0.42f, 0.24f, 0.22f, 0.26f, 7, false);
            s.Paint(Rgb(0x6E7F6A));
            s.Ball(-0.1f, 0.42f, -0.06f, 0.07f, 0.07f, 0.07f, 5, false).Ball(0.14f, 0.38f, 0.1f, 0.06f, 0.06f, 0.06f, 5, false).Ball(0.1f, 0.43f, 0.45f, 0.06f, 0.06f, 0.06f, 5, false);
            return s.Done("bush");
        }

        /// <summary>A pole with two little pennants.</summary>
        private static Mesh Bunting()
        {
            var s = new Sculpt();
            s.Paint(Shapes.DarkWood).Pillar(0f, -0.2f, 0f, 0.05f, 0.035f, 2.3f, 5);
            s.Paint(Rgb(0x7A2E2C)).Slab(new[] { new Vector2(0.02f, 2.05f), new Vector2(0.02f, 1.7f), new Vector2(0.72f, 1.9f) }, 0f, 0.03f);
            s.Paint(Rgb(0x6C7682)).Slab(new[] { new Vector2(0.02f, 1.62f), new Vector2(0.02f, 1.34f), new Vector2(0.55f, 1.5f) }, 0f, 0.03f);
            return s.Done("flag");
        }

        // ------------------------------------------------------------ hazards

        /// <summary>Jump over: a bright yellow barrier with "up" marks. Height 0.9, depth 0.8.</summary>
        private static Mesh Barrier()
        {
            var s = new Sculpt();
            Color dark = Rgb(0x4A2C12);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Paint(Shade(Shapes.Low, 0.72f)).Box(side * 0.95f, 0.3f, 0f, 0.26f, 0.6f, 0.8f, 0.04f);
                s.Paint(dark).Box(side * 0.95f, 0.05f, 0f, 0.34f, 0.1f, 0.8f);
            }
            s.Paint(Shapes.Low, 0.32f).Box(0f, 0.56f, 0f, 2.24f, 0.68f, 0.62f, 0.07f);
            for (int i = -1; i <= 1; i++)
            {
                s.Paint(dark);
                float x = i * 0.7f;
                for (int face = -1; face <= 1; face += 2)
                {
                    s.Bar(x - 0.2f, 0.42f, x, 0.66f, 0.13f, face * 0.315f, 0.02f);
                    s.Bar(x + 0.2f, 0.42f, x, 0.66f, 0.13f, face * 0.315f, 0.02f);
                }
            }
            return s.Done("barrier");
        }

        /// <summary>Slide under: washing on a line with "down" marks. From 1.2 to 2.8 high, depth 0.8.</summary>
        private static Mesh Laundry()
        {
            var s = new Sculpt();
            for (int side = -1; side <= 1; side += 2)
            {
                s.Paint(Shapes.Wood).Pillar(side * 1.13f, 0f, 0f, 0.09f, 0.07f, 2.95f, 6);
                s.Paint(Shapes.Edge).Ball(side * 1.13f, 2.97f, 0f, 0.11f, 0.11f, 0.11f, 6, false);
            }
            s.Paint(Rgb(0xE6C79A)).Box(0f, 2.74f, 0f, 2.3f, 0.05f, 0.05f);
            // Three sheets, one behind the other, so it looks solid from every side.
            for (int k = -1; k <= 1; k++)
            {
                s.Paint(Shade(Shapes.High, k == 0 ? 0.86f : 1f), 0.28f);
                for (int i = 0; i < 3; i++)
                {
                    float x = -0.7f + i * 0.7f, low = 1.2f + ((i + k + 1) % 2) * 0.09f;
                    s.Box(x, (2.72f + low) / 2f, k * 0.3f, 0.71f, 2.72f - low, 0.12f, 0.03f);
                }
            }
            s.Paint(Shapes.Edge, 0.5f);
            for (int face = -1; face <= 1; face += 2)
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * 0.7f, z = face * 0.37f;
                    s.Bar(x - 0.2f, 2.08f, x, 1.8f, 0.13f, z, 0.03f);
                    s.Bar(x + 0.2f, 2.08f, x, 1.8f, 0.13f, z, 0.03f);
                }
            s.Paint(Shapes.DarkWood);
            for (int i = 0; i < 6; i++) s.Box(-0.9f + i * 0.36f, 2.72f, -0.36f, 0.06f, 0.16f, 0.06f);
            return s.Done("laundry");
        }

        /// <summary>Go around: a hot orange shed with a crossed-out door. 2.4 high, one metre deep, stretched to length.</summary>
        private static Mesh Shed()
        {
            var s = new Sculpt();
            Color side = Shapes.Block, dark = Shade(Shapes.Block, 0.62f), roof = Rgb(0xFF8A3D);
            s.Paint(side, 0.22f).Box(0f, 0.98f, 0f, 2.14f, 1.96f, 0.985f);
            s.Paint(dark);
            for (int face = -1; face <= 1; face += 2)
                for (int i = 1; i < 5; i++) s.Box(face * 1.07f, i * 0.4f, 0f, 0.02f, 0.05f, 0.985f);
            // A low roof with steps, so its length and speed can be read from above.
            int first = s.Count;
            s.Paint(roof, 0.22f).Loft(new[] { Sculpt.Rect(1.2f, 0.5f), Sculpt.Rect(1.2f, 0.5f), Sculpt.Rect(0.42f, 0.495f) }, new[] { 1.9f, 2.0f, 2.42f });
            s.Fade(first, 1.9f, 2.4f, new Color(0.86f, 0.8f, 0.8f));
            s.Paint(dark);
            for (int i = 0; i < 5; i++) s.Box(0f, 2.425f, -0.4f + i * 0.2f, 0.84f, 0.02f, 0.04f);
            // Boards nailed across the door: do not even think about it.
            foreach (int face in new[] { -1, 1 })
            {
                float z = face * 0.495f;
                s.Paint(Shapes.Ink).Box(0f, 0.86f, z, 1.5f, 1.72f, 0.02f);
                s.Paint(Rgb(0xFFE3C2), 0.4f);
                s.Bar(-0.62f, 0.28f, 0.62f, 1.44f, 0.26f, z + face * 0.012f, 0.012f);
                s.Bar(-0.62f, 1.44f, 0.62f, 0.28f, 0.26f, z + face * 0.018f, 0.012f);
            }
            return s.Done("shed");
        }

        private static Mesh Star()
        {
            var s = new Sculpt();
            s.Paint(Shapes.Spark, 0.9f);
            s.Slab(new[] { new Vector2(0f, 0.36f), new Vector2(0.09f, 0f), new Vector2(0f, -0.36f), new Vector2(-0.09f, 0f) }, 0f, 0.12f);
            s.Slab(new[] { new Vector2(0.36f, 0f), new Vector2(0f, 0.09f), new Vector2(-0.36f, 0f), new Vector2(0f, -0.09f) }, 0f, 0.12f);
            s.Paint(Shapes.Edge, 1f).Ball(0f, 0f, 0f, 0.11f, 0.11f, 0.11f, 6, false);
            return s.Done("spark");
        }

        // ------------------------------------------------------------ scenery

        /// <summary>Grass on top, rock hanging below.</summary>
        private static void Ground(Sculpt s, float x, float y, float z, float radius, float depth, int salt)
        {
            s.At(x, y, z, 0f, salt * 37f);
            int first = s.Count;
            s.Paint(Shapes.Rock).Loft(new[]
            {
                Sculpt.Circle(9, radius * 0.08f, radius * 0.08f), Sculpt.Circle(9, radius * 0.34f, radius * 0.3f, 0.5f),
                Sculpt.Circle(9, radius * 0.66f, radius * 0.62f), Sculpt.Circle(9, radius * 0.94f, radius * 0.92f, 0.5f), Sculpt.Circle(9, radius, radius)
            }, new[] { -depth, -depth * 0.7f, -depth * 0.38f, -depth * 0.12f, 0f });
            s.Roughen(first, radius * 0.07f, y - 0.05f);
            s.Fade(first, y - depth, y, new Color(0.42f, 0.46f, 0.52f));
            s.Paint(Shapes.Grass).Loft(new[] { Sculpt.Circle(12, radius * 1.03f, radius * 1.03f), Sculpt.Circle(12, radius * 1.05f, radius * 1.05f), Sculpt.Circle(12, radius * 0.92f, radius * 0.92f) },
                new[] { -radius * 0.08f, 0f, radius * 0.06f });
        }

        private static void House(Sculpt s, float x, float y, float z, float turn, float size, int salt)
        {
            Color[] walls = { Rgb(0xC9A6B8), Rgb(0xB79AC9), Rgb(0xD1B4A4), Rgb(0xA893C4) };
            Color[] roofs = { Rgb(0x6E3560), Rgb(0x3F4A86), Rgb(0x7D3F4F), Rgb(0x4B2F70) };
            Color window = Shapes.Warm;
            float w = 1.3f, d = 1.5f, h = 1.7f + (salt % 3) * 0.55f;
            s.At(x, y, z, 0f, turn, 0f, size);
            s.Paint(walls[salt % 4]).Box(0f, h / 2f - 0.2f, 0f, w * 2f, h + 0.4f, d * 2f);
            s.Paint(Shapes.DarkWood).Box(0f, h - 0.03f, 0f, w * 2f + 0.08f, 0.14f, d * 2f + 0.08f);
            s.Paint(roofs[(salt / 2 + salt) % 4]);
            s.Loft(new[] { Sculpt.Rect(w + 0.35f, d + 0.35f), Sculpt.Rect(0.06f, d + 0.1f) }, new[] { h, h + 1.6f });
            s.Paint(Shapes.Rock).Box(w * 0.5f, h + 1.15f, d * 0.4f, 0.4f, 1.3f, 0.4f);
            s.Paint(window, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(-0.55f, h * 0.62f, side * d, 0.5f, 0.62f, 0.06f).Box(0.6f, h * 0.62f, side * d, 0.5f, 0.62f, 0.06f);
                s.Box(side * w, h * 0.62f, -0.6f, 0.06f, 0.62f, 0.5f).Box(side * w, h * 0.62f, 0.6f, 0.06f, 0.62f, 0.5f);
            }
            s.Paint(Shapes.DarkWood);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(-0.55f, h * 0.62f, side * (d + 0.03f), 0.07f, 0.62f, 0.05f).Box(0.6f, h * 0.62f, side * (d + 0.03f), 0.07f, 0.62f, 0.05f);
                s.Box(side * (w + 0.03f), h * 0.62f, -0.6f, 0.05f, 0.62f, 0.07f).Box(side * (w + 0.03f), h * 0.62f, 0.6f, 0.05f, 0.62f, 0.07f);
            }
        }

        private static void PlantTree(Sculpt s, float x, float y, float z, float size, int salt)
        {
            Color[] leaves = { Rgb(0x2F7F86), Rgb(0x7A3F86), Rgb(0x3C6E9A), Rgb(0x9A4C7E) };
            s.At(x, y, z, 0f, salt * 50f, 0f, size);
            s.Paint(Shapes.DarkWood).Pillar(0f, -0.2f, 0f, 0.16f, 0.1f, 1.5f, 5);
            Color c = leaves[salt % 4];
            s.Paint(Shade(c, 0.85f)).Ball(0f, 1.9f, 0f, 0.95f, 0.8f, 0.95f, 7, false);
            s.Paint(Shade(c, 1.12f)).Ball(0.2f, 2.6f, 0.1f, 0.68f, 0.62f, 0.68f, 7, false);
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
            s.Paint(Shapes.Rock).Loft(new[]
            {
                Sculpt.Circle(9, 0.6f, 0.6f), Sculpt.Circle(9, 4.5f, 4.2f, 0.5f), Sculpt.Circle(9, 8f, 7.5f), Sculpt.Circle(9, 7.4f, 7f, 0.5f),
                Sculpt.Circle(9, 5.6f, 5.2f), Sculpt.Circle(9, 4.4f, 4.2f, 0.5f)
            }, new[] { -16f, -9f, -1f, 6f, 12f, 17f });
            s.Roughen(first, 0.7f, 16.5f);
            s.Fade(first, -16f, 14f, new Color(0.40f, 0.44f, 0.50f));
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
            s.At(0f, 0f, 0f).Paint(Rgb(0xCDB3CC)).Loft(new[] { Sculpt.Circle(8, 1.7f, 1.7f, 0.5f), Sculpt.Circle(8, 1.1f, 1.1f, 0.5f) }, new[] { 0.1f, 5.6f });
            s.Paint(Rgb(0x6E3560)).Loft(new[] { Sculpt.Circle(8, 1.35f, 1.35f, 0.5f), Sculpt.Circle(8, 0.08f, 0.08f, 0.5f) }, new[] { 5.5f, 7.3f });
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
