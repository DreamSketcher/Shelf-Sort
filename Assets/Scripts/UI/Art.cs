using System;
using System.Collections.Generic;
using CozyShelf.Meta;
using UnityEngine;

namespace CozyShelf.UI
{
    /// <summary>
    /// Procedural sprite factory: UI chrome, booster icons and item glyphs are
    /// drawn in code so the project ships with zero art assets (ТЗ §5 — big,
    /// readable, no fine detail). Results are cached.
    /// </summary>
    public static class Art
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static Font _font;

        public static Font DefaultFont
        {
            get
            {
                if (_font == null)
                {
                    try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                    catch { _font = Font.CreateDynamicFontFromOSFont("Arial", 16); }
                }
                return _font;
            }
        }

        public static Sprite Get(string key)
        {
            if (Cache.TryGetValue(key, out Sprite sprite)) return sprite;
            sprite = Build(key);
            Cache[key] = sprite;
            return sprite;
        }

        public static Sprite ItemSprite(int theme, int type, bool secret)
        {
            string key = "item_" + theme + "_" + type + (secret ? "_s" : "");
            if (Cache.TryGetValue(key, out Sprite sprite)) return sprite;
            ItemVisual visual = ThemeCatalog.Find(theme)?.Visual(type) ??
                                new ItemVisual(Color.magenta, Glyph.Circle);
            var c = new Cv(140, 140);
            c.Paint((x, y) => Cv.RoundRect(x, y, 70f, 70f, 66f, 66f, 30f), visual.Background);
            if (secret)
                DrawQuestionMark(c, new Rect(30f, 26f, 80f, 88f), Color.white);
            else
                DrawGlyph(c, visual.Glyph, new Rect(30f, 30f, 80f, 80f), visual.GlyphColor);
            sprite = c.ToSprite(key);
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>Big readable "?" for secret boxes (ТЗ §2.3).</summary>
        private static void DrawQuestionMark(Cv c, Rect box, Color color)
        {
            float cx = box.x + box.width / 2f;
            float h = box.height;
            float ringCy = box.y + h * 0.32f;
            float ringR = box.width * 0.28f;
            float thick = box.width * 0.1f;

            // top hook: ring, lower part cleared
            c.Paint((x, y) =>
            {
                if (y > box.y + h * 0.36f) return 10f;
                return Mathf.Abs(Cv.Circle(x, y, cx, ringCy, ringR)) - thick;
            }, color);

            // stem
            c.Paint((x, y) => Cv.Segment(x, y,
                cx, box.y + h * 0.34f, cx, box.y + h * 0.66f, thick), color);

            // dot
            c.Paint((x, y) => Cv.Circle(x, y,
                cx, box.y + h * 0.84f, box.width * 0.11f), color);
        }

        // ------------------------------------------------------------------
        // Entry points for named UI sprites
        // ------------------------------------------------------------------
        private static Sprite Build(string key)
        {
            switch (key)
            {
                case "plank": return Plank();
                case "slot_bg": return SlotBg();
                case "glow": return Glow();
                case "veil": return Veil();
                case "dot": return Dot();
                case "star_small": return StarSmall();
                case "bubble": return Bubble();
                case "lock": return IconLock();
                case "icon_undo": return IconUndo();
                case "icon_wand": return IconWand();
                case "icon_shuffle": return IconShuffle();
                case "icon_shelf_plus": return IconShelfPlus();
                case "icon_coin": return IconCoin();
                case "icon_star": return IconStar();
                case "icon_video": return IconVideo();
                case "icon_pause": return IconPause();
                case "icon_play": return IconPlay();
                case "icon_close": return IconClose();
                case "icon_gear": return IconGear();
                case "icon_sound_on": return IconSound(true);
                case "icon_sound_off": return IconSound(false);
                case "icon_vib": return IconVib();
                case "icon_home": return IconHome();
                case "icon_chest": return IconChest();
                case "icon_shop": return IconShop();
                case "icon_timer": return IconTimer();
                case "icon_plus": return IconPlus();
                case "icon_check": return IconCheck();
                case "icon_flag": return IconFlag();
                default: return Dot();
            }
        }

        // ------------------------------------------------------------------
        // Canvas primitives (SDF based, cheap anti-aliasing)
        // ------------------------------------------------------------------
        private sealed class Cv
        {
            public readonly int W;
            public readonly int H;
            private readonly Color[] _px;

            public Cv(int w, int h)
            {
                W = w;
                H = h;
                _px = new Color[w * h];
            }

            /// <summary>Paints pixels where sdf(x, y) &lt; 0.5 (1px smooth edge).</summary>
            public void Paint(Func<float, float, float> sdf, Color color)
            {
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        float d = sdf(x + 0.5f, y + 0.5f);
                        if (d > 0.5f) continue;
                        float a = Mathf.Clamp01(0.5f - d);
                        if (a <= 0f) continue;
                        int i = y * W + x;
                        if (a >= 0.999f) _px[i] = color;
                        else
                        {
                            Color dst = _px[i];
                            float outA = a + dst.a * (1f - a);
                            if (outA <= 0f) continue;
                            _px[i] = new Color(
                                (color.r * a + dst.r * dst.a * (1f - a)) / outA,
                                (color.g * a + dst.g * dst.a * (1f - a)) / outA,
                                (color.b * a + dst.b * dst.a * (1f - a)) / outA,
                                outA);
                        }
                    }
                }
            }

            public void Clear(Color color)
            {
                for (int i = 0; i < _px.Length; i++) _px[i] = color;
            }

            public Sprite ToSprite(string name)
            {
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                tex.SetPixels(_px);
                tex.Apply(false, true);
                var sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
                sprite.name = name;
                return sprite;
            }

            // ---- SDF helpers (coords in pixels) ----
            public static float RoundRect(float x, float y, float cx, float cy, float hw, float hh, float r)
            {
                float qx = Mathf.Abs(x - cx) - (hw - r);
                float qy = Mathf.Abs(y - cy) - (hh - r);
                float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
            }

            public static float Circle(float x, float y, float cx, float cy, float r)
            {
                return Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
            }

            public static float Segment(float x, float y, float x0, float y0, float x1, float y1, float r)
            {
                float pax = x - x0, pay = y - y0;
                float bax = x1 - x0, bay = y1 - y0;
                float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay + 1e-6f));
                float dx = pax - bax * h, dy = pay - bay * h;
                return Mathf.Sqrt(dx * dx + dy * dy) - r;
            }
        }

        private static float PolySdf(Vector2[] pts, float x, float y)
        {
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
            {
                Vector2 a = pts[i], b = pts[j];
                d = Mathf.Min(d, Cv.Segment(x, y, a.x, a.y, b.x, b.y, 0f));
                if ((a.y > y) != (b.y > y) &&
                    x < (b.x - a.x) * (y - a.y) / (b.y - a.y + 1e-6f) + a.x) inside = !inside;
            }
            return inside ? -Mathf.Max(d, 0f) - 0.5f : d;
        }

        private static Vector2[] Transform(Rect box, Vector2[] unit)
        {
            var pts = new Vector2[unit.Length];
            for (int i = 0; i < unit.Length; i++)
                pts[i] = new Vector2(box.x + unit[i].x * box.width, box.y + unit[i].y * box.height);
            return pts;
        }

        // ------------------------------------------------------------------
        // Item glyphs
        // ------------------------------------------------------------------
        private static void DrawGlyph(Cv c, Glyph glyph, Rect box, Color color)
        {
            float cx = box.x + box.width / 2f;
            float cy = box.y + box.height / 2f;
            float r = Mathf.Min(box.width, box.height) / 2f;

            switch (glyph)
            {
                case Glyph.Circle:
                    c.Paint((x, y) => Cv.Circle(x, y, cx, cy, r), color);
                    break;

                case Glyph.Ring:
                    c.Paint((x, y) =>
                    {
                        float d = Cv.Circle(x, y, cx, cy, r);
                        float inner = Cv.Circle(x, y, cx, cy, r * 0.45f);
                        return Mathf.Max(d, -inner);
                    }, color);
                    break;

                case Glyph.Square:
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy, r * 0.92f, r * 0.92f, r * 0.18f), color);
                    break;

                case Glyph.Triangle:
                    c.Paint((x, y) => PolySdf(Transform(box, TriangleUnit), x, y), color);
                    break;

                case Glyph.Star:
                    c.Paint((x, y) => PolySdf(Transform(box, StarUnit), x, y), color);
                    break;

                case Glyph.Heart:
                    c.Paint((x, y) => PolySdf(Transform(box, HeartUnit), x, y), color);
                    break;

                case Glyph.Diamond:
                    c.Paint((x, y) => PolySdf(Transform(box, DiamondUnit), x, y), color);
                    break;

                case Glyph.Flower:
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2f / 5f - Mathf.PI / 2f;
                        float px = cx + Mathf.Cos(a) * r * 0.5f;
                        float py = cy + Mathf.Sin(a) * r * 0.5f;
                        c.Paint((x, y) => Cv.Circle(x, y, px, py, r * 0.4f), color);
                    }
                    c.Paint((x, y) => Cv.Circle(x, y, cx, cy, r * 0.38f), new Color(1f, 0.95f, 0.4f));
                    break;

                case Glyph.Bottle:
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy + r * 0.15f, r * 0.55f, r * 0.75f, r * 0.25f), color);
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy - r * 0.7f, r * 0.24f, r * 0.3f, r * 0.1f), color);
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy - r * 0.95f, r * 0.34f, r * 0.12f, r * 0.06f), Color.white);
                    break;

                case Glyph.Jar:
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy - r * 0.1f, r * 0.7f, r * 0.75f, r * 0.2f), color);
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy + r * 0.7f, r * 0.78f, r * 0.2f, r * 0.1f), Color.white);
                    break;

                case Glyph.Box:
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy, r * 0.85f, r * 0.7f, r * 0.14f), color);
                    c.Paint((x, y) => Cv.Segment(x, y, cx - r * 0.85f, cy, cx + r * 0.85f, cy, r * 0.09f), Color.white);
                    c.Paint((x, y) => Cv.Segment(x, y, cx, cy, cx, cy - r * 0.7f, r * 0.09f), Color.white);
                    break;

                case Glyph.Ball:
                    c.Paint((x, y) => Cv.Circle(x, y, cx, cy, r), color);
                    c.Paint((x, y) => Mathf.Abs(Cv.Circle(x, y, cx, cy, r * 0.62f)) - r * 0.09f, Color.white);
                    break;

                case Glyph.Bear:
                    c.Paint((x, y) => Cv.Circle(x, y, cx - r * 0.6f, cy + r * 0.6f, r * 0.34f), color);
                    c.Paint((x, y) => Cv.Circle(x, y, cx + r * 0.6f, cy + r * 0.6f, r * 0.34f), color);
                    c.Paint((x, y) => Cv.Circle(x, y, cx, cy, r * 0.8f), color);
                    c.Paint((x, y) => Cv.Circle(x, y, cx, cy - r * 0.2f, r * 0.34f), new Color(1f, 0.92f, 0.8f));
                    break;

                case Glyph.Car:
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy - r * 0.15f, r * 0.95f, r * 0.38f, r * 0.2f), color);
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx - r * 0.1f, cy + r * 0.3f, r * 0.5f, r * 0.3f, r * 0.16f), color);
                    c.Paint((x, y) => Cv.Circle(x, y, cx - r * 0.5f, cy - r * 0.5f, r * 0.24f), new Color(0.2f, 0.2f, 0.24f));
                    c.Paint((x, y) => Cv.Circle(x, y, cx + r * 0.5f, cy - r * 0.5f, r * 0.24f), new Color(0.2f, 0.2f, 0.24f));
                    break;

                case Glyph.Block:
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy, r * 0.85f, r * 0.85f, r * 0.18f), color);
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy, r * 0.45f, r * 0.45f, r * 0.1f), new Color(1f, 1f, 1f, 0.45f));
                    break;

                case Glyph.Cube:
                    c.Paint((x, y) => PolySdf(Transform(box, CubeUnit), x, y), color);
                    break;

                case Glyph.Cactus:
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy + r * 0.1f, r * 0.3f, r * 0.85f, r * 0.28f), color);
                    c.Paint((x, y) => Cv.Segment(x, y, cx - r * 0.25f, cy - r * 0.1f, cx - r * 0.75f, cy - r * 0.1f, r * 0.16f), color);
                    c.Paint((x, y) => Cv.Segment(x, y, cx - r * 0.75f, cy - r * 0.1f, cx - r * 0.75f, cy + r * 0.35f, r * 0.16f), color);
                    c.Paint((x, y) => Cv.Segment(x, y, cx + r * 0.25f, cy + r * 0.15f, cx + r * 0.7f, cy + r * 0.15f, r * 0.16f), color);
                    c.Paint((x, y) => Cv.Segment(x, y, cx + r * 0.7f, cy + r * 0.15f, cx + r * 0.7f, cy + r * 0.5f, r * 0.16f), color);
                    break;

                case Glyph.Pot:
                    c.Paint((x, y) => PolySdf(Transform(box, PotUnit), x, y), color);
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy + r * 0.62f, r * 0.85f, r * 0.16f, r * 0.08f), color);
                    break;

                case Glyph.Leaf:
                    c.Paint((x, y) => PolySdf(Transform(box, LeafUnit), x, y), color);
                    c.Paint((x, y) => Cv.Segment(x, y, box.x + box.width * 0.25f, box.y + box.height * 0.75f,
                        box.x + box.width * 0.75f, box.y + box.height * 0.25f, r * 0.06f), Color.white);
                    break;

                case Glyph.Can:
                    c.Paint((x, y) => Cv.RoundRect(x, y, cx, cy - r * 0.05f, r * 0.55f, r * 0.75f, r * 0.16f), color);
                    c.Paint((x, y) => Cv.Segment(x, y, cx + r * 0.5f, cy + r * 0.45f, cx + r * 0.9f, cy + r * 0.45f, r * 0.1f), color);
                    c.Paint((x, y) => Cv.Segment(x, y, cx + r * 0.9f, cy + r * 0.45f, cx + r * 0.9f, cy + r * 0.1f, r * 0.1f), color);
                    c.Paint((x, y) => Cv.Circle(x, y, cx, cy + r * 0.1f, r * 0.2f), new Color(1f, 1f, 1f, 0.5f));
                    break;
            }
        }

        private static readonly Vector2[] TriangleUnit =
        {
            new Vector2(0.5f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f)
        };

        private static Vector2[] StarUnit
        {
            get
            {
                var pts = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = -Mathf.PI / 2f + i * Mathf.PI / 5f;
                    float r = i % 2 == 0 ? 0.5f : 0.21f;
                    pts[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r);
                }
                return pts;
            }
        }

        private static Vector2[] HeartUnit
        {
            get
            {
                var pts = new Vector2[24];
                for (int i = 0; i < pts.Length; i++)
                {
                    float t = i / (float)pts.Length * Mathf.PI * 2f;
                    float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                    float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                    pts[i] = new Vector2(0.5f + x / 34f, 0.5f + y / 34f);
                }
                return pts;
            }
        }

        private static readonly Vector2[] DiamondUnit =
        {
            new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 0.5f)
        };

        private static readonly Vector2[] CubeUnit =
        {
            new Vector2(0.2f, 1f), new Vector2(1f, 0.75f), new Vector2(1f, 0.2f),
            new Vector2(0.8f, 0f), new Vector2(0f, 0.25f), new Vector2(0f, 0.8f)
        };

        private static readonly Vector2[] PotUnit =
        {
            new Vector2(0.12f, 0.55f), new Vector2(0.88f, 0.55f),
            new Vector2(0.72f, 0f), new Vector2(0.28f, 0f)
        };

        private static readonly Vector2[] LeafUnit =
        {
            new Vector2(0.05f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0.95f, 0.5f),
            new Vector2(0.5f, 0f)
        };

        // ------------------------------------------------------------------
        // Named UI sprites
        // ------------------------------------------------------------------
        private static Sprite Plank()
        {
            var c = new Cv(160, 64);
            c.Paint((x, y) => Cv.RoundRect(x, y, 80, 32, 78, 30, 14), Color.white);
            c.Paint((x, y) => Cv.RoundRect(x, y, 80, 52, 74, 6, 5), new Color(0.6f, 0.42f, 0.28f, 0.55f));
            return c.ToSprite("plank");
        }

        private static Sprite SlotBg()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 48, 44, 44, 20), Color.white);
            return c.ToSprite("slot_bg");
        }

        private static Sprite Glow()
        {
            var c = new Cv(160, 160);
            c.Paint((x, y) =>
            {
                float d = Cv.Circle(x, y, 80, 80, 74f);
                return Mathf.Max(d, -(Cv.Circle(x, y, 80, 80, 58f)));
            }, Color.white);
            return c.ToSprite("glow");
        }

        private static Sprite Veil()
        {
            var c = new Cv(16, 16);
            c.Paint((x, y) => Cv.RoundRect(x, y, 8, 8, 8, 8, 3), Color.white);
            return c.ToSprite("veil");
        }

        private static Sprite Dot()
        {
            var c = new Cv(32, 32);
            c.Paint((x, y) => Cv.Circle(x, y, 16, 16, 15f), Color.white);
            return c.ToSprite("dot");
        }

        private static Sprite StarSmall()
        {
            var c = new Cv(48, 48);
            var box = new Rect(2, 2, 44, 44);
            c.Paint((x, y) => PolySdf(Transform(box, StarUnit), x, y), Color.white);
            return c.ToSprite("star_small");
        }

        private static Sprite Bubble()
        {
            var c = new Cv(160, 120);
            c.Paint((x, y) => Cv.RoundRect(x, y, 80, 60, 78, 56, 40), Color.white);
            return c.ToSprite("bubble");
        }

        // ---- icons (96x96) ------------------------------------------------
        private static Sprite IconLock()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) =>
            {
                float d = Cv.Circle(x, y, 48, 40, 26f);
                float inner = Cv.Circle(x, y, 48, 40, 16f);
                float below = y - 40f;
                return Mathf.Max(Mathf.Max(d, -inner), below > 0 ? 0f : -below - 100f);
            }, Color.white);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 62, 30, 24, 8), Color.white);
            c.Paint((x, y) => Cv.Circle(x, y, 48, 60, 6f), new Color(0.25f, 0.25f, 0.3f));
            return c.ToSprite("lock");
        }

        private static Sprite IconUndo()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) =>
            {
                float dx = x - 48f, dy = y - 50f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (ang < -170f) ang += 360f;
                float ring = Mathf.Abs(dist - 28f) - 7f;
                if (ang > 40f && ang < 160f) return ring;
                return 10f;
            }, Color.white);
            c.Paint((x, y) => PolySdf(new[]
            {
                new Vector2(14, 40), new Vector2(40, 24), new Vector2(40, 56)
            }, x, y), Color.white);
            return c.ToSprite("icon_undo");
        }

        private static Sprite IconWand()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.Segment(x, y, 22, 76, 62, 34, 7f), Color.white);
            var box = new Rect(52, 52, 38, 38);
            c.Paint((x, y) => PolySdf(Transform(box, StarUnit), x, y), new Color(1f, 0.9f, 0.35f));
            return c.ToSprite("icon_wand");
        }

        private static Sprite IconShuffle()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.Segment(x, y, 16, 34, 74, 34, 6f), Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 16, 62, 74, 62, 6f), Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 60, 20, 78, 34, 6f), Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 78, 34, 60, 48, 6f), Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 60, 48, 78, 62, 6f), Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 78, 62, 60, 76, 6f), Color.white);
            return c.ToSprite("icon_shuffle");
        }

        private static Sprite IconShelfPlus()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 34, 36, 6, 4), Color.white);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 54, 36, 6, 4), Color.white);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 74, 36, 6, 4), Color.white);
            c.Paint((x, y) => Mathf.Max(Cv.RoundRect(x, y, 48, 16, 16, 5, 3),
                Cv.RoundRect(x, y, 48, 16, 5, 16, 3)), new Color(1f, 0.9f, 0.35f));
            return c.ToSprite("icon_shelf_plus");
        }

        private static Sprite IconCoin()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.Circle(x, y, 48, 48, 42f), new Color(1f, 0.82f, 0.25f));
            c.Paint((x, y) => Mathf.Abs(Cv.Circle(x, y, 48, 48, 32f)) - 4f, new Color(0.9f, 0.65f, 0.12f));
            var box = new Rect(30, 30, 36, 36);
            c.Paint((x, y) => PolySdf(Transform(box, StarUnit), x, y), new Color(1f, 0.95f, 0.7f));
            return c.ToSprite("icon_coin");
        }

        private static Sprite IconStar()
        {
            var c = new Cv(96, 96);
            var box = new Rect(6, 6, 84, 84);
            c.Paint((x, y) => PolySdf(Transform(box, StarUnit), x, y), new Color(1f, 0.85f, 0.25f));
            return c.ToSprite("icon_star");
        }

        private static Sprite IconVideo()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 48, 44, 30, 8), Color.white);
            c.Paint((x, y) => PolySdf(new[] { new Vector2(40, 32), new Vector2(68, 48), new Vector2(40, 64) }, x, y),
                new Color(0.2f, 0.2f, 0.25f));
            return c.ToSprite("icon_video");
        }

        private static Sprite IconPause()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.RoundRect(x, y, 34, 48, 10, 34, 5), Color.white);
            c.Paint((x, y) => Cv.RoundRect(x, y, 62, 48, 10, 34, 5), Color.white);
            return c.ToSprite("icon_pause");
        }

        private static Sprite IconPlay()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => PolySdf(new[] { new Vector2(34, 24), new Vector2(74, 48), new Vector2(34, 72) }, x, y),
                Color.white);
            return c.ToSprite("icon_play");
        }

        private static Sprite IconClose()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.Segment(x, y, 26, 26, 70, 70, 7f), Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 70, 26, 26, 70, 7f), Color.white);
            return c.ToSprite("icon_close");
        }

        private static Sprite IconGear()
        {
            var c = new Cv(96, 96);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                float tx = 48 + Mathf.Cos(a) * 34f;
                float ty = 48 + Mathf.Sin(a) * 34f;
                float fx = 48 + Mathf.Cos(a) * 42f;
                float fy = 48 + Mathf.Sin(a) * 42f;
                c.Paint((x, y) => Cv.Segment(x, y, tx, ty, fx, fy, 7f), Color.white);
            }
            c.Paint((x, y) => Mathf.Abs(Cv.Circle(x, y, 48, 48, 30f)) - 9f, Color.white);
            return c.ToSprite("icon_gear");
        }

        private static Sprite IconSound(bool on)
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => PolySdf(new[]
            {
                new Vector2(20, 36), new Vector2(38, 36), new Vector2(58, 18),
                new Vector2(58, 78), new Vector2(38, 60), new Vector2(20, 60)
            }, x, y), Color.white);
            if (on)
            {
                c.Paint((x, y) => Mathf.Abs(Cv.Circle(x, y, 56, 48, 16f)) - 4f, Color.white);
                c.Paint((x, y) => Mathf.Abs(Cv.Circle(x, y, 56, 48, 30f)) - 4f, Color.white);
            }
            else
            {
                c.Paint((x, y) => Cv.Segment(x, y, 66, 34, 88, 62, 6f), new Color(1f, 0.45f, 0.45f));
                c.Paint((x, y) => Cv.Segment(x, y, 88, 34, 66, 62, 6f), new Color(1f, 0.45f, 0.45f));
            }
            return c.ToSprite(on ? "icon_sound_on" : "icon_sound_off");
        }

        private static Sprite IconVib()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 48, 18, 34, 6), Color.white);
            c.Paint((x, y) => Mathf.Abs(Cv.Circle(x, y, 48, 48, 40f)) - 4f, new Color(1f, 1f, 1f, 0.8f));
            return c.ToSprite("icon_vib");
        }

        private static Sprite IconHome()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => PolySdf(new[]
            {
                new Vector2(48, 14), new Vector2(88, 46), new Vector2(76, 46),
                new Vector2(76, 84), new Vector2(20, 84), new Vector2(20, 46), new Vector2(8, 46)
            }, x, y), Color.white);
            return c.ToSprite("icon_home");
        }

        private static Sprite IconChest()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 60, 40, 24, 8), new Color(0.85f, 0.6f, 0.3f));
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 32, 40, 16, 8), new Color(0.7f, 0.48f, 0.24f));
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 46, 8, 14, 4), new Color(1f, 0.85f, 0.3f));
            return c.ToSprite("icon_chest");
        }

        private static Sprite IconShop()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 56, 34, 28, 10), Color.white);
            c.Paint((x, y) =>
            {
                float d = Mathf.Abs(Cv.Circle(x, y, 48, 44, 22f)) - 5f;
                float cut = y - 44f;
                if (cut > 0) return d;
                return 10f;
            }, Color.white);
            return c.ToSprite("icon_shop");
        }

        private static Sprite IconTimer()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Mathf.Abs(Cv.Circle(x, y, 48, 52, 36f)) - 6f, Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 48, 52, 48, 28, 5f), Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 48, 52, 66, 60, 5f), Color.white);
            c.Paint((x, y) => Cv.RoundRect(x, y, 48, 10, 16, 6, 3), Color.white);
            return c.ToSprite("icon_timer");
        }

        private static Sprite IconPlus()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Mathf.Max(Cv.RoundRect(x, y, 48, 48, 30, 8, 4),
                Cv.RoundRect(x, y, 48, 48, 8, 30, 4)), Color.white);
            return c.ToSprite("icon_plus");
        }

        private static Sprite IconCheck()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.Segment(x, y, 24, 50, 42, 68, 8f), Color.white);
            c.Paint((x, y) => Cv.Segment(x, y, 42, 68, 74, 30, 8f), Color.white);
            return c.ToSprite("icon_check");
        }

        private static Sprite IconFlag()
        {
            var c = new Cv(96, 96);
            c.Paint((x, y) => Cv.Segment(x, y, 30, 16, 30, 84, 6f), Color.white);
            c.Paint((x, y) => PolySdf(new[]
            {
                new Vector2(34, 20), new Vector2(82, 32), new Vector2(34, 50)
            }, x, y), new Color(1f, 0.55f, 0.35f));
            return c.ToSprite("icon_flag");
        }
    }
}
