# Art Prompts — «Cozy Shelf»

The build ships **zero art assets**: every sprite is drawn procedurally by
`Assets/Scripts/UI/Art.cs` (SDF shapes) so the project runs anywhere without
`.meta` authoring. If you later want polished art, regenerate these as PNGs
(128–256 px, transparent, rounded/cute, thick outlines, flat colors) and swap
`Art.Get(key)` / `Art.ItemSprite(theme, type)` to load from `Resources/Art/`.

## Item glyphs (ThemeCatalog `Glyph` enum — 20 shapes)

One simple object per glyph, centered, fills ~80% of the tile, white or themed
color, no text, no gradients, readable at 64 px:

`Circle Ring Square Triangle Star Heart Diamond Flower Bottle Jar Box Ball Bear
Car Block Cube Cactus Pot Leaf Can`

Prompts (stable template): *«flat icon of a {X}, cute toy-like style, thick
rounded shapes, single soft color with white details, centered, transparent
background, no text»*.

Secret box: same tile but with a large white **?** (already drawn by code).

## Item themes (3 palettes)

- **Классика / Classic** — grocery: pastel produce + bread/jar/can/milk.
- **Игрушки / Toys** — brighter saturated toy palette (teddy, ball, block, robot-free).
- **Садоводство / Garden** — greens/earth: cactus, pot, leaf, can, flower.

Each tile: rounded-square background (34 px radius) + centered glyph.

## UI chrome (Art.Get keys)

| key | shape |
|---|---|
| `plank` | wooden rounded shelf plank (buttons/panels) |
| `slot_bg` | soft rounded slot |
| `glow` | selection ring |
| `veil` | plain rect (overlays/tints) |
| `lock` | padlock |
| `dot`, `star_small`, `bubble` | particles |
| `icon_undo` `icon_wand` `icon_shuffle` `icon_shelf_plus` | boosters |
| `icon_coin` `icon_star` `icon_video` `icon_timer` | HUD |
| `icon_pause` `icon_play` `icon_close` `icon_gear` `icon_plus` `icon_check` `icon_flag` `icon_home` `icon_chest` `icon_shop` `icon_vib` `icon_sound_on/off` | menus |

## Room furniture (RoomCatalog, drawn as layered shapes in RoomScreen)

`rug plant clock lamp wallpaper painting sofa cat` — preview-only décor; each
is 1–3 flat shapes. If replaced with PNGs, keep them ≥120 px tall.

## Audio (Sfx — synthesized at startup)

`click pop thud bell coin error whoosh unlock` — short, soft, cozy: marimba
clicks, wooden thuds, gentle bell for matches, upward arpeggio for coins.
