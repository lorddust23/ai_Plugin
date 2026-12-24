# AutoSeek Toggle

A small BepInEx 5 plugin for KoboldKare.

- Press **F4** to toggle AutoSeek ON/OFF.
- Applies only to Penetrator components under a PhotonView owned by this client (`IsMine`).
- Keeps the Penetrator component enabled and preserves the other AutoPenetrateMode flag (AutoDecouple).
- Re-applies the selected state periodically so newly created local Penetrators inherit it.

## Build
GitHub Actions builds `AutoSeekToggle.dll` from this project.

## Install
Copy `AutoSeekToggle.dll` into `BepInEx/plugins/`.

## Important
The plugin is built against the game and BepInEx assemblies supplied in `References`.
This source has not yet been compiled or runtime-tested in the game. It changes the private
`autoPenetrate` enum by reflection and relies on `PhotonView.IsMine` to identify local ownership.
