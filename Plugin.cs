using System;
using System.Reflection;
using BepInEx;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace AutoSeekToggle
{
    [BepInPlugin("com.lorddust.autoseektoggle", "AutoSeek Toggle", "1.0.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const int AutoSeekFlag = 1;
        private const string PenetratorTypeName = "PenetrationTech.Penetrator";

        private static FieldInfo autoPenetrateField;
        private bool autoSeekEnabled = true;
        private float nextScanTime;
        private bool startupDiagnosticsWritten;

        private void Awake()
        {
            Logger.LogInfo("Penetration Control loaded. Press F4 to toggle AutoSeek.");
            LogLocalPlayerInfo();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F4))
            {
                autoSeekEnabled = !autoSeekEnabled;
                int changed = ApplyToLocalPenetrators();
                Logger.LogInfo("Penetration Control: AutoSeek " +
                    (autoSeekEnabled ? "ON" : "OFF") + ". Updated components: " + changed);
            }

            if (Time.unscaledTime >= nextScanTime)
            {
                nextScanTime = Time.unscaledTime + 1.0f;
                ApplyToLocalPenetrators();
            }
        }

        private void LogLocalPlayerInfo()
        {
            try
            {
                Player localPlayer = PhotonNetwork.LocalPlayer;
                Logger.LogInfo("Photon state: InRoom=" + PhotonNetwork.InRoom +
                    ", LocalPlayer=" + (localPlayer != null));

                if (localPlayer == null)
                    return;

                object tagObject = localPlayer.TagObject;
                Logger.LogInfo("LocalPlayer.TagObject=" +
                    (tagObject == null ? "null" : tagObject.GetType().FullName));
            }
            catch (Exception ex)
            {
                Logger.LogWarning("Could not inspect local player: " + ex.Message);
            }
        }

        private int ApplyToLocalPenetrators()
        {
            GameObject localKoboldObject = GetLocalKoboldObject();
            int changed = 0;

            if (localKoboldObject != null)
            {
                MonoBehaviour[] components = localKoboldObject.GetComponentsInChildren<MonoBehaviour>(true);
                int found = 0;

                foreach (MonoBehaviour component in components)
                {
                    if (component == null || component.GetType().FullName != PenetratorTypeName)
                        continue;

                    found++;
                    if (component.gameObject.scene.isLoaded && SetAutoSeek(component, autoSeekEnabled))
                        changed++;
                }

                if (!startupDiagnosticsWritten)
                {
                    Logger.LogInfo("Local Kobold found: " + localKoboldObject.name +
                        ". Penetrator components found: " + found);
                    startupDiagnosticsWritten = true;
                }

                return changed;
            }

            // Multiplayer fallback: only touch Penetrators whose PhotonView belongs to this client.
            if (PhotonNetwork.InRoom)
            {
                MonoBehaviour[] allComponents = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
                int foundOwned = 0;

                foreach (MonoBehaviour component in allComponents)
                {
                    if (component == null || component.GetType().FullName != PenetratorTypeName ||
                        !component.gameObject.scene.isLoaded)
                        continue;

                    PhotonView view = component.GetComponentInParent<PhotonView>();
                    if (view == null || !view.IsMine)
                        continue;

                    foundOwned++;
                    if (SetAutoSeek(component, autoSeekEnabled))
                        changed++;
                }

                if (!startupDiagnosticsWritten)
                {
                    Logger.LogInfo("Local Kobold TagObject was unavailable. Owned Penetrators found: " + foundOwned);
                    startupDiagnosticsWritten = true;
                }
            }
            else if (!startupDiagnosticsWritten)
            {
                Logger.LogWarning("No local Kobold reference was found in single-player. " +
                    "No NPCs or unverified objects were modified.");
                startupDiagnosticsWritten = true;
            }

            return changed;
        }

        private GameObject GetLocalKoboldObject()
        {
            try
            {
                Player localPlayer = PhotonNetwork.LocalPlayer;
                if (localPlayer == null || localPlayer.TagObject == null)
                    return null;

                GameObject taggedObject = localPlayer.TagObject as GameObject;
                if (taggedObject != null)
                    return taggedObject;

                Component taggedComponent = localPlayer.TagObject as Component;
                return taggedComponent != null ? taggedComponent.gameObject : null;
            }
            catch (Exception ex)
            {
                Logger.LogWarning("Could not get local Kobold: " + ex.Message);
                return null;
            }
        }

        private bool SetAutoSeek(MonoBehaviour component, bool enabled)
        {
            try
            {
                Type componentType = component.GetType();
                if (autoPenetrateField == null || autoPenetrateField.DeclaringType != componentType)
                {
                    autoPenetrateField = componentType.GetField(
                        "autoPenetrate",
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                }

                if (autoPenetrateField == null || !autoPenetrateField.FieldType.IsEnum)
                {
                    Logger.LogWarning("Could not find the Penetrator autoPenetrate enum field on " +
                        componentType.FullName);
                    return false;
                }

                int flags = Convert.ToInt32(autoPenetrateField.GetValue(component));
                int newFlags = enabled ? (flags | AutoSeekFlag) : (flags & ~AutoSeekFlag);
                if (flags == newFlags)
                    return false;

                autoPenetrateField.SetValue(component,
                    Enum.ToObject(autoPenetrateField.FieldType, newFlags));
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to change local AutoSeek: " + ex);
                return false;
            }
        }
    }
}
