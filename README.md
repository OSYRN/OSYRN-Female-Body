# OSYRN's Female Body

Two female body options for Valheim, with matching armor and clothing refits.

- **Curvy:** fuller hips and legs. The public download is 0.8.1.
- **Slim:** narrower hips, legs and upper back, softer shoulders, and slimmer arms and hands. The current update is 0.9.4.

The mod keeps the game's textures and underwear. Male characters stay unchanged. This is an unofficial community mod.

[Download on Nexus Mods](https://www.nexusmods.com/valheim/mods/5006)

## What's new in Slim 0.9.4

Slim has small arm-posture changes to help the hands pass beside the body. Running and sprinting follow the vanilla animations, with only a slight inward arm-spacing adjustment. Walking keeps the closer-arm fit from 0.9.3.

Weapon swaps keep the current animation running instead of restarting the character's standing-up animation. The two-handed axe keeps its vanilla animations.

The body shape has not changed in this update. Some clothing may still clip, especially long skirts.

## Animation previews

These are rendered in the game engine with the same body and camera. The comparison GIFs show vanilla on the left and Slim 0.9.4 on the right.

Walking:

![Slim walking](media/walk.gif)

Running:

![Vanilla and Slim running](media/run-vanilla.gif)

Sprinting:

![Vanilla and Slim sprinting](media/sprint-vanilla.gif)

## Install

Requires [BepInExPack Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/). Slim 0.9.4 was tested with Valheim 1.0.32 and BepInExPack 5.4.2360.

Install **one body option only**.

- **Mod manager:** import the download ZIP, then enable it. Deploy if your manager requires it.
- **Manual:** extract the ZIP into Valheim's folder and merge the BepInEx folders. Start the game through BepInEx.
- **r2modman / Thunderstore Mod Manager:** extract the ZIP, use Settings → Install local mod to import the DLL, then put `slimposture` in the same plugin folder as that DLL. Start modded.

Slim needs both files together:

```text
BepInEx/plugins/AstraFemaleOverhaul/
  Astra.FemaleOverhaul.dll
  slimposture
```

When upgrading, replace both files. When switching body options, disable or remove the old one first. Do not keep two copies of the body DLL enabled. Curvy 0.8.1 does not need the Slim animation bundle.

To uninstall, remove the mod through your manager or remove its plugin folder.

## Animation settings

In `local.astra.valheim.femaleoverhaul.cfg`:

- `[Animation posture] Enabled = false` restores vanilla animations.
- `OneHandedWeapons = false` turns off the separate Slim one-handed carrying adjustments.

The current animation changes apply to Slim. Curvy keeps its original animation behavior.

## Build the plugin

You need .NET SDK 8.0.404 and your own Valheim and BepInEx files. The repository does not include the game or loader libraries. You can pass a different installed SDK with `-SdkVersion`.

On Windows:

```powershell
.\build.ps1 -GamePath 'C:\Steam\steamapps\common\Valheim' -BodyType Slim
```

If BepInEx is in a mod-manager profile, pass its core folder too:

```powershell
.\build.ps1 -GamePath 'C:\Steam\steamapps\common\Valheim' -BepInExCore 'C:\Modding\ValheimProfile\BepInEx\core' -BodyType Slim
```

The DLL is written to `build/Slim/`. Building does not install it. Use the matching `slimposture` from the Slim download, or rebuild the animation bundle as described in [Editor/README.md](Editor/README.md).

The source also contains the Curvy body implementation. Its current public download remains 0.8.1; the new animation release is Slim only.

## Checks

The 0.9.4 release passed native pose and hand-clearance checks, speed blends, holstering and queued weapon swaps, native two-handed axe checks, and rag/leather movement checks. See [validation/0.9.4.txt](validation/0.9.4.txt) for the scope and results.

Development helpers run only with an explicit test flag in a marked, isolated game copy. They are disabled in normal play. Keep tests away from personal saves.

## Credits and license

The original code is available under the [MIT license](LICENSE). Keep the license notice when sharing it.

Thanks to [LaisterDev's BodyForge](https://github.com/LaisterDev/BodyForge) for the technical reference. Its MIT notice is included separately.

Valheim's assets and the game captures belong to their respective rights holders. The code license does not relicense the game or its assets. See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

Code and page text were made with AI assistance. The preview images and GIFs are game-engine renders.
