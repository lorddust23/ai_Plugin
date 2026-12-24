using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using UnityEngine;

namespace PenetrationControlExperimental
{
    [BepInPlugin("com.lorddust.penetrationcontrol.experimental", "Penetration Control Experimental", "1.4.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Tag = "[PC-EXP-1.4.0]";
        private readonly HashSet<string> patched = new HashSet<string>();
        private readonly HashSet<int> handled = new HashSet<int>();
        private object harmony;
        private Type harmonyMethodType;
        private MethodInfo harmonyPatch;
        private MethodInfo prefix;
        private float nextScan;
        private int scanNumber;
        private bool updateLogged;

        // This runs when the CLR first loads the plugin type, before Unity lifecycle methods.
        static Plugin()
        {
            try { Console.WriteLine("[PC-EXP-1.4.0] STATIC CONSTRUCTOR: type loaded"); } catch { }
            try { Debug.LogError("[PC-EXP-1.4.0] STATIC CONSTRUCTOR: type loaded"); } catch { }
        }

        private static bool BlockTargetMethod() { return false; }

        private void Awake()
        {
            SafeLog("WARNING", "AWAKE ENTERED");
            try
            {
                SafeLog("INFO", "Unity=" + Application.unityVersion);
                SafeLog("INFO", "Loaded assemblies=" + AppDomain.CurrentDomain.GetAssemblies().Length);
                InitializeHarmony();
                ScanAndBlock("Awake");
            }
            catch (Exception ex) { SafeLog("ERROR", "AWAKE FATAL: " + ex); }
        }

        private void Start()
        {
            SafeLog("WARNING", "START ENTERED");
            try { ScanAndBlock("Start"); }
            catch (Exception ex) { SafeLog("ERROR", "START FATAL: " + ex); }
        }

        private void Update()
        {
            if (!updateLogged)
            {
                updateLogged = true;
                SafeLog("WARNING", "UPDATE ENTERED");
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 2f;
                try { ScanAndBlock("periodic"); }
                catch (Exception ex) { SafeLog("ERROR", "UPDATE SCAN FATAL: " + ex); }
            }
        }

        private void SafeLog(string level, string message)
        {
            string line = Tag + " " + message;
            try
            {
                if (level == "ERROR") Logger.LogError(line);
                else if (level == "WARNING") Logger.LogWarning(line);
                else Logger.LogInfo(line);
            }
            catch { }
            try { Console.WriteLine(line); } catch { }
            if (level == "ERROR") { try { Debug.LogError(line); } catch { } }
        }

        private void InitializeHarmony()
        {
            try
            {
                Assembly ha = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => {
                        try { return a.GetName().Name.IndexOf("Harmony", StringComparison.OrdinalIgnoreCase) >= 0; }
                        catch { return false; }
                    });
                if (ha == null)
                {
                    SafeLog("ERROR", "HARMONY NOT FOUND among loaded assemblies");
                    return;
                }

                Type ht = ha.GetTypes().FirstOrDefault(t => t.FullName == "HarmonyLib.Harmony");
                harmonyMethodType = ha.GetTypes().FirstOrDefault(t => t.FullName == "HarmonyLib.HarmonyMethod");
                if (ht == null || harmonyMethodType == null)
                {
                    SafeLog("ERROR", "Harmony types missing in " + ha.FullName);
                    return;
                }

                harmony = Activator.CreateInstance(ht, "com.lorddust.penetrationcontrol.experimental");
                harmonyPatch = ht.GetMethods(BindingFlags.Instance | BindingFlags.Public)
                    .Where(m => m.Name == "Patch")
                    .FirstOrDefault(m => {
                        ParameterInfo[] p = m.GetParameters();
                        return p.Length >= 2 &&
                            typeof(MethodBase).IsAssignableFrom(p[0].ParameterType) &&
                            p[1].ParameterType == harmonyMethodType;
                    });
                prefix = typeof(Plugin).GetMethod("BlockTargetMethod", BindingFlags.Static | BindingFlags.NonPublic);

                if (harmonyPatch == null) SafeLog("ERROR", "Harmony.Patch compatible overload NOT FOUND");
                else SafeLog("INFO", "Harmony ready: " + ha.GetName().Name + " | " + harmonyPatch);
            }
            catch (Exception ex) { SafeLog("ERROR", "HARMONY INIT FAILED: " + ex); }
        }

        private bool ContainsTargetWord(string value)
        {
            if (String.IsNullOrEmpty(value)) return false;
            string s = value.ToLowerInvariant();
            return s.Contains("penetrator") || s.Contains("penetrable") ||
                   s.Contains("penetration") || s.Contains("penetratorcoupler") ||
                   s.Contains("koboldpenetrablelistener") || s.Contains("kobolddicklistener");
        }

        private bool IsTargetType(Type type)
        {
            string full = type.FullName ?? type.Name;
            string assembly = type.Assembly.GetName().Name ?? "";
            bool allowed = assembly.IndexOf("PenetrationTech", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           assembly.IndexOf("Assembly-CSharp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           assembly.IndexOf("Photon", StringComparison.OrdinalIgnoreCase) >= 0;
            return allowed && ContainsTargetWord(full);
        }

        private void ScanAndBlock(string reason)
        {
            scanNumber++;
            int seen = 0, newPatches = 0, disabled = 0, failures = 0;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
                catch (Exception ex) { SafeLog("ERROR", "GET TYPES failed " + assembly.GetName().Name + ": " + ex.Message); continue; }

                foreach (Type type in types)
                {
                    if (type == null || !IsTargetType(type)) continue;
                    seen++;
                    if (harmony == null || harmonyPatch == null || harmonyMethodType == null || prefix == null) continue;

                    MethodInfo[] methods;
                    try { methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static |
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); }
                    catch { continue; }

                    foreach (MethodInfo method in methods)
                    {
                        if (method == null || method.IsAbstract || method.ContainsGenericParameters || method.IsSpecialName)
                            continue;
                        string key = method.Module.ModuleVersionId + ":" + method.MetadataToken;
                        if (patched.Contains(key)) continue;
                        try
                        {
                            object hm = Activator.CreateInstance(harmonyMethodType, prefix);
                            ParameterInfo[] pp = harmonyPatch.GetParameters();
                            object[] args = new object[pp.Length];
                            args[0] = method;
                            args[1] = hm;
                            for (int i = 2; i < args.Length; i++)
                                args[i] = pp[i].HasDefaultValue ? pp[i].DefaultValue : null;
                            harmonyPatch.Invoke(harmony, args);
                            patched.Add(key);
                            newPatches++;
                            SafeLog("WARNING", "PATCHED " + type.FullName + "::" + method.Name);
                        }
                        catch (Exception ex)
                        {
                            failures++;
                            SafeLog("ERROR", "PATCH FAILED " + type.FullName + "::" + method.Name +
                                " => " + ex.GetBaseException().Message);
                        }
                    }
                }
            }

            // Do not disable arbitrary colliders or ordinary game behaviours by name.
            // Only disable matching target MonoBehaviours.
            UnityEngine.Object[] all = Resources.FindObjectsOfTypeAll(typeof(Behaviour));
            foreach (UnityEngine.Object obj in all)
            {
                Behaviour b = obj as Behaviour;
                if (b == null) continue;
                Type t = b.GetType();
                string objectName = "";
                try { objectName = b.name ?? ""; } catch { }
                if (!IsTargetType(t) && !ContainsTargetWord(t.FullName ?? t.Name) &&
                    !ContainsTargetWord(objectName)) continue;
                int id;
                try { id = b.GetInstanceID(); } catch { continue; }
                if (!handled.Add(id)) continue;
                try
                {
                    if (b.enabled) { b.enabled = false; disabled++; }
                    SafeLog("WARNING", "DISABLED BEHAVIOUR " + t.FullName + " object=" + objectName);
                }
                catch (Exception ex) { SafeLog("ERROR", "DISABLE FAILED " + t.FullName + ": " + ex.Message); }
            }

            SafeLog("WARNING", "SCAN #" + scanNumber + " reason=" + reason +
                " targetTypes=" + seen + " newPatches=" + newPatches +
                " patchFailures=" + failures + " disabledBehaviours=" + disabled +
                " totalPatched=" + patched.Count + " totalHandled=" + handled.Count);
        }

        private void OnDestroy()
        {
            SafeLog("WARNING", "ON DESTROY scans=" + scanNumber +
                " patched=" + patched.Count + " handled=" + handled.Count);
        }
    }
}
