using System;
using CozyShelf.Save;
using UnityEngine;

namespace CozyShelf.Meta
{
    public enum Glyph
    {
        Circle, Ring, Square, Triangle, Star, Heart, Diamond, Flower,
        Bottle, Jar, Box, Ball, Bear, Car, Block, Cube, Cactus, Pot, Leaf, Can
    }

    /// <summary>Visual description of one item type inside a theme.</summary>
    public struct ItemVisual
    {
        public Color Background;
        public Color GlyphColor;
        public Glyph Glyph;

        public ItemVisual(Color bg, Glyph glyph, Color? fg = null)
        {
            Background = bg;
            Glyph = glyph;
            GlyphColor = fg ?? Color.white;
        }
    }

    [Serializable]
    public sealed class ItemTheme
    {
        public int id;
        public string key;        // localization key
        public int coinPrice;
        public ItemVisual[] visuals;

        public ItemVisual Visual(int type)
        {
            if (visuals == null || visuals.Length == 0)
                return new ItemVisual(Color.magenta, Glyph.Circle);
            return visuals[Mathf.Abs(type) % visuals.Length];
        }
    }

    /// <summary>
    /// Item skins (ТЗ §4): Базовый / Игрушки / Садоводство.
    /// Bought for coins, applied to every level.
    /// </summary>
    public static class ThemeCatalog
    {
        private static ItemTheme[] _themes;

        public static ItemTheme[] All
        {
            get
            {
                if (_themes == null) Build();
                return _themes;
            }
        }

        public static int CurrentId
        {
            get
            {
                // most recently unlocked theme wins; base (0) always owned
                var owned = SaveSystem.Data.themesOwned;
                int best = 0;
                for (int i = 0; i < owned.Length; i++)
                    if (owned[i] > best) best = owned[i];
                return best;
            }
        }

        public static ItemTheme Current
        {
            get
            {
                ItemTheme[] all = All;
                int id = CurrentId;
                for (int i = 0; i < all.Length; i++)
                    if (all[i].id == id) return all[i];
                return all[0];
            }
        }

        public static ItemVisual Visual(int type) => Current.Visual(type);

        public static bool IsOwned(int id) => SaveSystem.Data.HasTheme(id);

        public static bool TryBuy(int id)
        {
            ItemTheme theme = Find(id);
            if (theme == null || IsOwned(id)) return false;
            if (!SaveSystem.TrySpendCoins(theme.coinPrice)) return false;
            SaveSystem.Data.AddTheme(id);
            SaveSystem.Save();
            return true;
        }

        public static ItemTheme Find(int id)
        {
            ItemTheme[] all = All;
            for (int i = 0; i < all.Length; i++)
                if (all[i].id == id) return all[i];
            return null;
        }

        private static void Build()
        {
            _themes = new[]
            {
                new ItemTheme
                {
                    id = 0, key = "theme_base", coinPrice = 0,
                    visuals = new[]
                    {
                        new ItemVisual(C(0xEF, 0x6C, 0x8A), Glyph.Ring),      // donut
                        new ItemVisual(C(0xFF, 0xA7, 0x2E), Glyph.Bottle),    // juice
                        new ItemVisual(C(0x8E, 0x5A, 0xD8), Glyph.Jar),       // jam
                        new ItemVisual(C(0x4F, 0xB3, 0xE8), Glyph.Can),       // milk
                        new ItemVisual(C(0xE8, 0xC3, 0x6B), Glyph.Box),       // bread
                        new ItemVisual(C(0xF2, 0x8B, 0x3A), Glyph.Triangle),  // cheese
                        new ItemVisual(C(0x9C, 0x6B, 0x3F), Glyph.Circle),    // cookie
                        new ItemVisual(C(0xE8, 0x4D, 0x4D), Glyph.Heart),     // candy apple
                        new ItemVisual(C(0x53, 0xC6, 0x8C), Glyph.Diamond),   // mint
                        new ItemVisual(C(0xF7, 0xD1, 0x54), Glyph.Star),      // honey
                    }
                },
                new ItemTheme
                {
                    id = 1, key = "theme_toys", coinPrice = 500,
                    visuals = new[]
                    {
                        new ItemVisual(C(0xB8, 0x81, 0x5A), Glyph.Bear),      // plush bear
                        new ItemVisual(C(0xE8, 0x4D, 0x4D), Glyph.Car),       // car
                        new ItemVisual(C(0x4F, 0xB3, 0xE8), Glyph.Ball),      // ball
                        new ItemVisual(C(0xFF, 0xA7, 0x2E), Glyph.Block),     // block
                        new ItemVisual(C(0x53, 0xC6, 0x8C), Glyph.Cube),      // cube
                        new ItemVisual(C(0xF7, 0xD1, 0x54), Glyph.Star),      // star plush
                        new ItemVisual(C(0x8E, 0x5A, 0xD8), Glyph.Box),      // robot
                        new ItemVisual(C(0xEF, 0x6C, 0x8A), Glyph.Heart),     // doll
                        new ItemVisual(C(0x6B, 0xD1, 0xC4), Glyph.Circle),    // duck
                        new ItemVisual(C(0xF2, 0x8B, 0x3A), Glyph.Triangle),  // kite
                    }
                },
                new ItemTheme
                {
                    id = 2, key = "theme_garden", coinPrice = 800,
                    visuals = new[]
                    {
                        new ItemVisual(C(0x53, 0xC6, 0x8C), Glyph.Cactus),    // cactus
                        new ItemVisual(C(0xC4, 0x7A, 0x4A), Glyph.Pot),       // pot
                        new ItemVisual(C(0xEF, 0x6C, 0x8A), Glyph.Flower),    // flower
                        new ItemVisual(C(0x6B, 0xB8, 0x5A), Glyph.Leaf),      // leaf
                        new ItemVisual(C(0x4F, 0xB3, 0xE8), Glyph.Can),       // watering can
                        new ItemVisual(C(0xFF, 0xA7, 0x2E), Glyph.Bottle),    // fertilizer
                        new ItemVisual(C(0x9C, 0x6B, 0x3F), Glyph.Box),       // seed box
                        new ItemVisual(C(0xE8, 0x4D, 0x4D), Glyph.Circle),    // tomato
                        new ItemVisual(C(0xF7, 0xD1, 0x54), Glyph.Diamond),   // lemon
                        new ItemVisual(C(0x8E, 0x5A, 0xD8), Glyph.Jar),       // berries
                    }
                },
            };
        }

        private static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
    }
}
