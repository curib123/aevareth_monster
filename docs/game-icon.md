# Game icon

The launcher icon is the creature illustration supplied on 2026-11-30: a white winged cub with a golden crown and a water-swirl
tail. The original is kept as `Assets/_Aevareth_Monster_Realm/Art/AppIcon/app-icon-source.png` (1254 by 1254, no transparency).

## Framing

Android shows an adaptive icon through the launcher's mask (circle, squircle, rounded square) and reveals only the central two
thirds of the 108 dp layer. Shrinking the whole square would leave the face small and the crown cut by the mask, so the art is
re-framed instead: a 1330 px square centred on (540, 540) of the source, which keeps the crown, eyes, wings and shoulder gem inside
a circle and still reads at 48 px. Where the crop runs past the source (the top and left edges) the area is a blurred reflection of
the art; it only shows while a launcher animates or parallax-shifts the layer.

## Files

`tools/icons/make_app_icons.py <source> <folder> [--preview <png>] [--center X,Y --crop N]` writes every size with Lanczos
resampling; the output is committed under `Art/AppIcon/`:

| Kind | Files | Notes |
| --- | --- | --- |
| Adaptive | `app-icon-adaptive-background-{432,324,216,162,108,81}.png`, matching `-foreground-` files | The art is the background layer, the foreground is fully transparent |
| Round | `app-icon-round-{192,144,96,72,48,36}.png` | Pre-masked to a circle |
| Legacy | `app-icon-legacy-{192,144,96,72,48,36}.png` | Pre-masked to a rounded square |
| Default | `app-icon-default-512.png` | Used for desktop builds |

## Applying it

`Tools/Aevareth/Project/Apply Game Icon` (`AppIconAuthoring.Apply`; batch: `-executeMethod Aevareth.Editor.AppIconAuthoring.Apply`)
imports the PNGs as uncompressed, readable textures with no mipmaps, then assigns every Android slot and the default icon through
`PlayerSettings`. It is idempotent and writes only `ProjectSettings/ProjectSettings.asset`. To change the framing, rerun the script
with new `--center` and `--crop` values (and `--preview` for a circle, squircle and 48 px sheet), then apply again.

`GameIconTests` checks that every slot holds a texture of exactly its size, that round icons have clear corners, that the adaptive
foreground is transparent and the background fills the mask, that the default icon is set, and the import settings.

Not verified: an Android build with the new icon and a real launcher. Only the saved player settings and the generated artwork were checked.
