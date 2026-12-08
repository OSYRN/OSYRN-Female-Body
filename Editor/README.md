# Build the animation bundle

The plugin source builds without Unity. Rebuilding the animation bundle needs Unity 6000.0.85f2 and animation exports from your own Valheim installation. Those game assets are not included here.

1. Make a Unity project and put `BuildSlimPosture.cs` in `Assets/Editor/`.
2. Put `hand-twist-envelopes.json` in `Assets/`.
3. Put the original native humanoid `.anim` exports in `Assets/SourceClips/`. The thirteen required clip names are listed in the builder.
4. Run `AstraPosture.Editor.BuildSlimPosture.Build` from Unity's batch mode, or use Astra → Build Slim posture preview in the editor.
5. Use the resulting `Build/WindowsPreview/slimposture` beside the plugin DLL.

The builder trims the export-only padding frame to match the game duration. It checks that unrelated curves, events and clip settings stay unchanged.

Running, fast jogging and sprinting change only the two upper-arm distance curves. Walking keeps the earlier fitted hand-clearance curves. Idle and drawn-weapon carrying keep their accepted settings.

`BuildPreviousReference` is a development helper for an older comparison. It is not needed for the release bundle.
