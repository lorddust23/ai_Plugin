using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using UnityEngine;

namespace PenetrationControlExperimental
{
    [BepInPlugin("com.lorddust.penetrationcontrol.experimental", "Penetration Control Experimental", "1.3.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Tag = "[PC-EXP-1.3.0]";
        private readonly HashSet<int> handledComponents = new HashSet<int>();
        private readonly HashSet<string> patchedMethods = new HashSet<string>();
        private object harmony;
        private Type harmonyMethodType;
        private MethodInfo harmonyPatch;
        private MethodInfo prefixMethod;
        private float nextScan;
        private int scanNumber;

        private static bool BlockEverythingPrefix()
        {
            return false;
        }

        private void Awake()
        {
            Logger.LogWarning(Tag + " EXPERIMENTAL MODE: broad penetration-system blocking is enabled.");
            Logger.LogInfo(Tag + " Unity=" + Application.unityVersion);
            Logger.LogInfo(Tag + " Loaded assemblies=" + AppDomain.CurrentDomain.GetAssemblies().Length);
            InitializeHarmony();
            ScanAndBlock("Awake");
        }

        private void Start()
        {
            ScanAndBlock("Start");
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 2.0f;
                ScanAndBlock("periodic");
            }
        }

        private void InitializeHarmony()
        {
            try
            {
                Assembly harmonyAssembly = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => a.GetName().Name.IndexOf("Harmony", StringComparison.OrdinalIgnoreCase) >= 0);
                if (harmonyAssembly == null)
                {
                    Logger.LogError(Tag + " Harmony assembly not loaded; method interception unavailable.");
                    return;
                }

                Type harmonyType = harmonyAssembly.GetTypes()
                    .FirstOrDefault(t => t.FullName == "HarmonyLib.Harmony");
                harmonyMethodType = harmonyAssembly.GetTypes()
                    .FirstOrDefault(t => t.FullName == "HarmonyLib.HarmonyMethod");

                if (harmonyType == null || harmonyMethodType == null)
                {
                    Logger.LogError(Tag + " HarmonyLib.Harmony / HarmonyMethod not found in " + harmonyAssembly.FullName);
                    return;
                }

                harmony = Activator.CreateInstance(harmonyType, "com.lorddust.penetrationcontrol.experimental");
                harmonyPatch = harmonyType.GetMethods(BindingFlags.Instance | BindingFlags.Public)
                    .FirstOrDefault(m => m.Name == "Patch" && m.GetParameters().Length >= 2);
                prefixMethod = typeof(Plugin).GetMethod("BlockEverythingPrefix", BindingFlags.Static | BindingFlags.NonPublic);

                if (harmonyPatch == null)
                    Logger.LogError(Tag + " Harmony.Patch method not found.");
                else
                    Logger.LogInfo(Tag + " Harmony initialized from " + harmonyAssembly.GetName().Name);
            }
            catch (Exception ex)
            {
                Logger.LogError(Tag + " Harmony init failed: " + ex);
            }
        }

        private void ScanAndBlock(string reason)
        {
            scanNumber++;
            int seen = 0, newlyDisabled = 0, newlyPatched = 0;

            try
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type[] types;
                    try { types = assembly.GetTypes(); }
                    catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
                    catch { continue; }

                    foreach (Type type in types)
                    {
                        if (type == null || !IsTargetType(type))
                            continue;

                        seen++;
                        newlyPatched += PatchTargetType(type);
                    }
                }

                UnityEngine.Object[] objects = Resources.FindObjectsOfTypeAll(typeof(Component));
                foreach (UnityEngine.Object obj in objects)
                {
                    Component component = obj as Component;
                    if (component == null)
                        continue;

                    Type type = component.GetType();
                    string typeName = type.FullName ?? type.Name;
                    string objectName = component.name ?? "";
                    if (!IsTargetType(type) && !ContainsTargetWord(typeName) && !ContainsTargetWord(objectName))
                        continue;

                    int id;
                    try { id = component.GetInstanceID(); }
                    catch { continue; }

                    if (!handledComponents.Add(id))
                        continue;

                    Behaviour behaviour = component as Behaviour;
                    if (behaviour != null && behaviour.enabled)
                    {
                        try
                        {
                            behaviour.enabled = false;
                            newlyDisabled++;
                            Logger.LogWarning(Tag + " DISABLED Behaviour: " + typeName + " | object=" + objectName);
                        }
                        catch (Exception ex) { Logger.LogError(Tag + " Disable Behaviour failed: " + typeName + " :: " + ex.Message); }
                    }

                    // Collider lives in UnityEngine.PhysicsModule, which is not
                    // present in this repository's compile-time references. Detect
                    // collider types and their "enabled" property through reflection.
                    if (IsColliderComponent(type))
                    {
                        try
                        {
                            PropertyInfo enabledProperty = type.GetProperty(
                                "enabled", BindingFlags.Instance | BindingFlags.Public);
                            if (enabledProperty != null && enabledProperty.CanWrite &&
                                enabledProperty.PropertyType == typeof(bool) &&
                                (bool)enabledProperty.GetValue(component, null))
                            {
                                enabledProperty.SetValue(component, false, null);
                                newlyDisabled++;
                                Logger.LogWarning(Tag + " DISABLED Collider (reflection): " +
                                    typeName + " | object=" + objectName);
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.LogError(Tag + " Disable Collider failed: " +
                                typeName + " :: " + ex.GetBaseException().Message);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(Tag + " Scan failed: " + ex);
            }

            Logger.LogWarning(Tag + " SCAN #" + scanNumber + " reason=" + reason +
                " targetTypes=" + seen + " newPatches=" + newlyPatched +
                " newlyDisabledComponents=" + newlyDisabled + " totalPatched=" + patchedMethods.Count +
                " totalHandledObjects=" + handledComponents.Count);
        }


        private bool IsColliderComponent(Type type)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                if (current.FullName == "UnityEngine.Collider")
                    return true;
            }
            return false;
        }

        private bool IsTargetType(Type type)
        {
            string full = type.FullName ?? type.Name;
            string assembly = type.Assembly.GetName().Name ?? "";
            bool gameOrPenetrationAssembly =
                assembly.IndexOf("PenetrationTech", StringComparison.OrdinalIgnoreCase) >= 0 ||
                assembly.IndexOf("Assembly-CSharp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                assembly.IndexOf("Photon", StringComparison.OrdinalIgnoreCase) >= 0;

            if (!gameOrPenetrationAssembly)
                return false;

            return ContainsTargetWord(full);
        }

        private bool ContainsTargetWord(string value)
        {
            if (String.IsNullOrEmpty(value))
                return false;

            string s = value.ToLowerInvariant();
            return s.Contains("penetrator") || s.Contains("penetrable") ||
                   s.Contains("penetration") || s.Contains("penetratorcoupler") ||
                   s.Contains("koboldpenetrablelistener") || s.Contains("kobolddicklistener");
        }

        private int PatchTargetType(Type type)
        {
            if (harmony == null || harmonyPatch == null || harmonyMethodType == null || prefixMethod == null)
                return 0;

            int count = 0;
            MethodInfo[] methods;
            try
            {
                methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static |
                                          BindingFlags.Public | BindingFlags.NonPublic |
                                          BindingFlags.DeclaredOnly);
            }
            catch { return 0; }

            foreach (MethodInfo method in methods)
            {
                if (method == null || method.IsAbstract || method.ContainsGenericParameters)
                    continue;

                // Constructors and property accessors are deliberately left alone:
                // the experiment targets executable interaction/update methods.
                if (method.IsSpecialName || method.Name == "Finalize")
                    continue;

                string key = method.Module.ModuleVersionId + ":" + method.MetadataToken;
                if (patchedMethods.Contains(key))
                    continue;

                try
                {
                    object prefix = Activator.CreateInstance(harmonyMethodType, prefixMethod);
                    ParameterInfo[] patchParams = harmonyPatch.GetParameters();
                    object[] args = new object[patchParams.Length];
                    args[0] = method;
                    args[1] = prefix;
                    harmonyPatch.Invoke(harmony, args);
                    patchedMethods.Add(key);
                    count++;
                    Logger.LogWarning(Tag + " PATCHED: " + type.FullName + "::" + method.Name);
                }
                catch (Exception ex)
                {
                    Logger.LogError(Tag + " PATCH FAILED: " + type.FullName + "::" + method.Name + " :: " + ex.GetBaseException().Message);
                }
            }

            return count;
        }

        private void OnDestroy()
        {
            Logger.LogWarning(Tag + " OnDestroy. scans=" + scanNumber +
                " patchedMethods=" + patchedMethods.Count + " disabledObjects=" + handledComponents.Count);
        }
    }
}
