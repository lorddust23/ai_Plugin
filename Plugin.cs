using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using Photon.Pun;
using UnityEngine;

namespace AutoSeekToggle
{
    [BepInPlugin("com.lorddust.autoseektoggle", "AutoSeek Toggle Diagnostic", "1.0.2")]
    [BepInProcess("KoboldKare.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string KoboldTypeName = "Kobold";
        private const string PenetratorTypeName = "PenetrationTech.Penetrator";
        private float nextScanTime;
        private bool firstUpdateLogged;
        private bool sceneScanLogged;

        private void Awake()
        {
            Logger.LogInfo("[AST-DIAG] Awake reached.");
            Logger.LogInfo("[AST-DIAG] Assembly=" + GetType().Assembly.FullName);
            Logger.LogInfo("[AST-DIAG] Unity=" + Application.unityVersion + ", Platform=" + Application.platform);
            try
            {
                Logger.LogInfo("[AST-DIAG] Photon InRoom=" + PhotonNetwork.InRoom +
                    ", LocalPlayerNull=" + (PhotonNetwork.LocalPlayer == null));
                if (PhotonNetwork.LocalPlayer != null)
                {
                    object tag = PhotonNetwork.LocalPlayer.TagObject;
                    Logger.LogInfo("[AST-DIAG] TagObject=" + (tag == null ? "null" : tag.GetType().FullName));
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning("[AST-DIAG] Photon inspection failed: " + ex);
            }
        }

        private void OnEnable()
        {
            Logger.LogInfo("[AST-DIAG] OnEnable reached.");
        }

        private void Start()
        {
            Logger.LogInfo("[AST-DIAG] Start reached.");
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (!firstUpdateLogged)
            {
                firstUpdateLogged = true;
                Logger.LogInfo("[AST-DIAG] First Update reached; F4 test is active.");
            }

            if (Input.GetKeyDown(KeyCode.F4))
                Logger.LogInfo("[AST-DIAG] F4 key detected.");

            if (Time.unscaledTime >= nextScanTime)
            {
                nextScanTime = Time.unscaledTime + 3f;
                ScanScene();
            }
        }

        private void ScanScene()
        {
            try
            {
                MonoBehaviour[] all = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
                int kobolds = 0;
                int penetrators = 0;
                int controllers = 0;
                int loggedKobolds = 0;

                foreach (MonoBehaviour component in all)
                {
                    if (component == null || !component.gameObject.scene.IsValid())
                        continue;

                    string typeName = component.GetType().FullName;
                    if (typeName == KoboldTypeName)
                    {
                        kobolds++;
                        if (loggedKobolds < 20)
                        {
                            PhotonView view = component.GetComponentInParent<PhotonView>();
                            Logger.LogInfo("[AST-DIAG] KOBOLD name=" + component.name +
                                ", active=" + component.gameObject.activeInHierarchy +
                                ", enabled=" + component.enabled +
                                ", scene=" + component.gameObject.scene.name +
                                ", photonView=" + (view == null ? "none" : ("IsMine=" + view.IsMine)) +
                                ", parent=" + (component.transform.parent == null ? "none" : component.transform.parent.name));
                            loggedKobolds++;
                        }
                    }
                    else if (typeName == PenetratorTypeName)
                    {
                        penetrators++;
                        if (penetrators <= 30)
                        {
                            PhotonView view = component.GetComponentInParent<PhotonView>();
                            Logger.LogInfo("[AST-DIAG] PENETRATOR name=" + component.name +
                                ", active=" + component.gameObject.activeInHierarchy +
                                ", scene=" + component.gameObject.scene.name +
                                ", photonView=" + (view == null ? "none" : ("IsMine=" + view.IsMine)) +
                                ", parent=" + (component.transform.parent == null ? "none" : component.transform.parent.name));
                        }
                    }
                    else if (typeName == "KoboldCharacterController")
                    {
                        controllers++;
                    }
                }

                Logger.LogInfo("[AST-DIAG] SCAN totalMonoBehaviours=" + all.Length +
                    ", Kobold=" + kobolds + ", KoboldCharacterController=" + controllers +
                    ", Penetrator=" + penetrators);
                sceneScanLogged = true;
            }
            catch (Exception ex)
            {
                Logger.LogError("[AST-DIAG] Scene scan failed: " + ex);
            }
        }
    }
}
