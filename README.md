# Penetration Control Experimental 1.3.0

Aggressive diagnostic plugin for KoboldKare / BepInEx 5.

## What it does
- Scans loaded game, PenetrationTech and Photon assemblies for types whose names contain Penetrator, Penetrable, Penetration, PenetratorCoupler, KoboldPenetrableListener or KoboldDickListener.
- Applies a Harmony prefix returning `false` to ordinary methods declared on those target types.
- Repeatedly scans loaded Unity components and disables matching `Behaviour` and `Collider` components.
- Emits `[PC-EXP-1.3.0]` log entries for every patch, disabled component, scan and error.

This is intentionally destructive and may break game startup, animations, physics, or multiplayer. It does not patch every Photon method or every Unity method globally.

## References
Copy these repository reference files into `References/`:
- BepInEx.dll
- UnityEngine.dll
- UnityEngine.CoreModule.dll
- PhotonUnityNetworking.dll

Harmony is discovered at runtime from the Harmony assembly loaded by BepInEx, so no compile-time Harmony reference is required.

## Build
GitHub Actions workflow builds the DLL. The resulting artifact is `PenetrationControlExperimental-1.3.0`.

## Install / rollback
Copy `PenetrationControlExperimental.dll` into `BepInEx/plugins/`.
To undo the experiment, remove or move that DLL out of the plugins folder.
