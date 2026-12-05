DUNCANCRAFT INDEV TEMPLATE TEXTURE PACK
=======================================

This folder is a starter texture pack for DuncanCraft Indev. It already contains a copy of every
texture the game uses (except two, see below), laid out exactly like the game's
own Resources folder. Paint over whatever you want to change.

Quick start
-----------
1. Rename this folder to your pack's name.
2. Edit pack.txt: put your pack's name, your name and a one-line description.
3. Replace pack.png with your own icon (any square size; shown at 32 x 32).
4. Edit the textures you want to change.
5. Delete the textures you DIDN'T change. Anything missing from your pack
   falls back to the game's own texture, so your pack stays small and keeps
   working when the game's own art is updated.
6. Put the folder (or a .zip of it) in the game's "texturepacks" folder and pick
   it from Options -> Texture Packs on the title screen. "Open Pack Folder" on
   that screen takes you straight there.

Blocks and items
----------------
world.png (blocks) and Items.png (items) are NOT included in this template.
To change blocks or items, copy them from the game's Resources folder into the
top of your pack (next to pack.txt) and edit the copies.

  - Both are a grid of 16 x 16 tiles. Keep each texture in the same grid cell.
  - They must be square: 256 x 256 (16 pixel tiles), 512 x 512 (32),
    1024 x 1024 (64) or 2048 x 2048 (128). Any other size is ignored and the
    game's own file is used instead; the game's log says why.
  - In Items.png, transparent pixels matter: the 3D item in your hand and on the
    ground is built from the opaque ones.
  - Water, lava and ice are animated by the game from their tiles. Draw them
    pale and evenly coloured, like the originals, or the animation looks blotchy.
  - Fire and nether portals are animated by the game from the colours in their
    tiles. Changing those tiles changes the animation's colours.

Everything else
---------------
  Entities/<Mob>/<Part>/*.png   each mob's body parts
  Entities/Player/...           the default player (other players' skins are their own)
  Entities/Armor/<Tier>/...     worn armour
  Entities/Boat, Minecart, ...  vehicles
  Icons.png                     hearts, armour, bubbles and other HUD icons
  particles.png                 smoke, flames, droplets, dust
  break.png                     the cracks while mining
  Paintings.png                 paintings
  sun.png, moon.png, clouds.png the sky
  Weather/rain.png, snow.png    weather (these tile, so make the edges match)
  Items/sign.png, arrows.png,
  Misc/*.png                    signs, arrows, the bobber, the map, the clock dial,
                                the vignette, the pumpkin view, the underwater overlay
  GUI/*.png                     inventory, crafting, chest, furnace and dispenser
                                screens, the hotbar, HUD icons, the menu background

Rules for these:
  - Keep the layout. A mob's model maps parts of the image to its faces, so move
    nothing around; only repaint.
  - Any size is fine as long as it's the original scaled evenly (width and
    height both x2, x4, ...).

Sharing
-------
Zip the folder (either the files themselves or the folder containing them; both
work) and share the .zip. Texture packs only change what YOU see: they work on
any server, and other players see their own textures.
