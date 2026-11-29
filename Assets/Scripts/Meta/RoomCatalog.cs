using System;
using CozyShelf.Save;

namespace CozyShelf.Meta
{
    public enum FurnitureKind
    {
        Wallpaper,
        Rug,
        Plant,
        Lamp,
        Sofa,
        Clock,
        Painting,
        Cat
    }

    [Serializable]
    public sealed class FurnitureItem
    {
        public int id;
        public string key;         // localization key
        public int starPrice;
        public FurnitureKind kind;

        public FurnitureItem(int id, string key, int starPrice, FurnitureKind kind)
        {
            this.id = id;
            this.key = key;
            this.starPrice = starPrice;
            this.kind = kind;
        }
    }

    /// <summary>
    /// «Мой магазин» catalogue (ТЗ §4): furniture bought for stars.
    /// The RoomScreen draws simple procedural art for each owned piece.
    /// </summary>
    public static class RoomCatalog
    {
        public static readonly FurnitureItem[] All =
        {
            new FurnitureItem(0, "room_rug", 5, FurnitureKind.Rug),
            new FurnitureItem(1, "room_plant", 8, FurnitureKind.Plant),
            new FurnitureItem(2, "room_clock", 10, FurnitureKind.Clock),
            new FurnitureItem(3, "room_lamp", 12, FurnitureKind.Lamp),
            new FurnitureItem(4, "room_wallpaper", 15, FurnitureKind.Wallpaper),
            new FurnitureItem(5, "room_painting", 18, FurnitureKind.Painting),
            new FurnitureItem(6, "room_sofa", 25, FurnitureKind.Sofa),
            new FurnitureItem(7, "room_cat", 35, FurnitureKind.Cat),
        };

        public static bool IsOwned(int id) => SaveSystem.Data.HasFurniture(id);

        /// <summary>Buy for stars. Returns false when unaffordable/owned.</summary>
        public static bool TryBuy(int id)
        {
            FurnitureItem item = Find(id);
            if (item == null || IsOwned(id)) return false;
            if (!SaveSystem.TrySpendStars(item.starPrice)) return false;
            SaveSystem.Data.AddFurniture(id);
            SaveSystem.Save();
            return true;
        }

        public static FurnitureItem Find(int id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].id == id) return All[i];
            return null;
        }
    }
}
