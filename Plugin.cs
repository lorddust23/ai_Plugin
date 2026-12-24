using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using Photon.Pun;
using UnityEngine;

namespace AutoSeekToggle
{
    [BepInPlugin("com.lorddust.autoseektoggle", "AutoSeek Toggle", "1.0.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const int AutoSeekFlag = 1;
        private const string PenetratorTypeName = "PenetrationTech.Penetrator";

        private static FieldInfo autoPenetrateField;
        private bool autoSeekEnabled = true;
        private float nextScanTime;

        private void Awake()
        {
            Logger.LogInfo("AutoSeek Toggle loaded. Press F4 to toggle AutoSeek for your local Kobold.");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F4))
            {
                autoSeekEnabled = !autoSeekEnabled;
                ApplyToLocalPenetrators();
                Logger.LogInfo("Local AutoSeek: " + (autoSeekEnabled ? "ON" : "OFF"));
            }

            // Re-scan periodically so newly spawned/recreated local Penetrators inherit the setting.
            if (Time.unscaledTime >= nextScanTime)
            {
                nextScanTime = Time.unscaledTime + 1.0f;
                ApplyToLocalPenetrators();
            }
        }

        private void ApplyToLocalPenetrators()
        {
            MonoBehaviour[] components;
            try
            {
                components = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
            }
            catch (Exception ex)
            {
                Logger.LogWarning("Could not scan components: " + ex.Message);
                return;
            }

            int changed = 0;
            foreach (MonoBehaviour component in components)
            {
                if (component == null || component.GetType().FullName != PenetratorTypeName)
                    continue;

                // Exclude prefab/assets and only touch a component owned by this client.
                if (!component.gameObject.scene.isLoaded) 
                    continue;

                PhotonView view = component.GetComponentInParent<PhotonView>();
                if (view == null || !view.IsMine)
                    continue;

                if (SetAutoSeek(component, autoSeekEnabled))
                    changed++;
            }

            if (changed > 0)
                Logger.LogDebug("Applied AutoSeek=" + autoSeekEnabled + " to " + changed + " local Penetrator(s).");
        }

        private bool SetAutoSeek(MonoBehaviour component, bool enabled)
        {
            try
            {
                if (autoPenetrateField == null || autoPenetrateField.DeclaringType != component.GetType())
                {
                    autoPenetrateField = component.GetType().GetField(
                        "autoPenetrate",
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                }

                if (autoPenetrateField == null || !autoPenetrateField.FieldType.IsEnum)
                {
                    Logger.LogWarning("Could not find the Penetrator autoPenetrate enum field.");
                    return false;
                }

                object currentValue = autoPenetrateField.GetValue(component);
                int flags = Convert.ToInt32(currentValue);
                int newFlags = enabled ? (flags | AutoSeekFlag) : (flags & ~AutoSeekFlag);

                if (flags == newFlags)
                    return false;

                autoPenetrateField.SetValue(component, Enum.ToObject(autoPenetrateField.FieldType, newFlags));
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
