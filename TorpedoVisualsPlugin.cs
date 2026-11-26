// Torpedo Visuals - dedicated models for the four torpedoes of the "Torpedo" mod (neutral.torpedo).
//
// The Torpedo mod clones stock missiles (AShM1, AShM2, CruiseMissile1, CruiseMissile20kt) and their
// weapon mounts at runtime, so the torpedoes look like those missiles. This plugin swaps the body mesh
// and material on every torpedo clone (flight prefab, mount prefabs and anything spawned from them)
// and hides the stock wings / fins. It is purely cosmetic and client-side: no gameplay value, collider
// or network identity is touched.
//
// Written for the C# 5 compiler that ships with .NET Framework (csc.exe v4.0.30319), so no newer syntax.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

// The DLL's own version follows the plugin version: mod registries such as NOMNOM expect a release's
// version to match the version in the DLL metadata.
[assembly: System.Reflection.AssemblyTitle("Torpedo Visuals")]
[assembly: System.Reflection.AssemblyDescription("Dedicated models for the four torpedoes of the Torpedo mod (neutral.torpedo)")]
[assembly: System.Reflection.AssemblyProduct("Torpedo Visuals")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 worldfish5212-design")]
[assembly: System.Reflection.AssemblyVersion(TorpedoVisuals.TorpedoVisualsPlugin.PluginVersion)]
[assembly: System.Reflection.AssemblyFileVersion(TorpedoVisuals.TorpedoVisualsPlugin.PluginVersion)]

namespace TorpedoVisuals
{
    /// <summary>One torpedo type: what it replaces and the assets it uses.</summary>
    internal sealed class TorpedoDef
    {
        public string Key;            // asset file prefix, e.g. "mako"
        public string DisplayName;    // for the log
        public string UnityName;      // name prefix the Torpedo mod gives its clones, e.g. "TorpedoFast"
        public string SourceMissile;  // stock missile it was cloned from, e.g. "AShM1"
        public string[] BodyMeshes;   // stock body meshes to replace
        public string[] HideMeshes;   // stock wing / fin / booster meshes to hide
        public float SourceTailZ;     // local z of the stock missile's tail (exhaust effects sit there)

        public Mesh FullMesh;         // everything, centred on the stock pivot
        public Mesh FlightMesh;       // the same without the rotor blades (they spin as separate children)
        public Mesh MountedMesh;      // everything, raised so its lugs meet the pylon like the stock body did
        public Mesh RotorA;           // blades of the rotor, null if the torpedo has none
        public Mesh RotorB;           // blades of the counter-rotating row, null if there is none
        public Material Material;
        public Texture2D Albedo;
        public Texture2D Normal;
        public Texture2D Mask;
        public Texture2D IconTex;     // optional line-art weapon icon
        public Sprite Icon;
        public bool IconSet;
        public float MountOffsetY;
        public float TailZ;
        public bool AssetsLoaded;

        public int FlightApplied;
        public int RoundsApplied;
        public int PartsHidden;
        public readonly HashSet<string> Mounts = new HashSet<string>();

        public bool IsBody(string meshName)
        {
            for (int i = 0; i < BodyMeshes.Length; i++)
            {
                if (string.Equals(BodyMeshes[i], meshName, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public bool IsHidden(string meshName)
        {
            for (int i = 0; i < HideMeshes.Length; i++)
            {
                if (string.Equals(HideMeshes[i], meshName, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public bool IsOurs(Mesh mesh)
        {
            return mesh != null && (mesh == FlightMesh || mesh == MountedMesh || mesh == FullMesh || mesh == RotorA || mesh == RotorB);
        }
    }

    /// <summary>Turns the blades of a launched torpedo. Lives on a child that holds nothing but the blade mesh.</summary>
    public sealed class RotorSpin : MonoBehaviour
    {
        public float DegreesPerSecond = 900f;

        private void Update()
        {
            transform.Rotate(0f, 0f, DegreesPerSecond * Time.deltaTime, Space.Self);
        }
    }

    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("neutral.torpedo", BepInDependency.DependencyFlags.SoftDependency)]
    public class TorpedoVisualsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "torpedo.visuals.models";
        public const string PluginName = "Torpedo Visuals";
        public const string PluginVersion = "2.0.0";

        internal static ManualLogSource Log;
        internal static TorpedoVisualsPlugin Instance;
        internal static string AssetDir;

        internal static ConfigEntry<bool> CfgEnabled;
        internal static ConfigEntry<bool> CfgCompress;
        internal static ConfigEntry<bool> CfgIcons;
        internal static ConfigEntry<bool> CfgSpin;
        internal static ConfigEntry<bool> CfgVerbose;
        internal static ConfigEntry<bool> CfgDumpPreview;
        internal static ConfigEntry<bool> CfgDumpAndQuit;

        internal static readonly TorpedoDef[] Defs = new TorpedoDef[]
        {
            new TorpedoDef
            {
                Key = "mako", DisplayName = "SCT-350 Mako", UnityName = "TorpedoFast", SourceMissile = "AShM1",
                BodyMeshes = new string[] { "AShM1" },
                HideMeshes = new string[] { "AShM1_fin_lower", "AShM1_fin_upper", "AShM1_wing", "AShM1_booster" },
                SourceTailZ = -1.951f
            },
            new TorpedoDef
            {
                Key = "lemon", DisplayName = "Type-88 Lemon", UnityName = "TorpedoLight", SourceMissile = "AShM2",
                BodyMeshes = new string[] { "ASHM2" },
                HideMeshes = new string[] { "AShM2.Fin", "AShM2_booster" },
                SourceTailZ = -1.896f
            },
            new TorpedoDef
            {
                Key = "hammerhead", DisplayName = "HT-200 Hammerhead", UnityName = "TorpedoBig", SourceMissile = "CruiseMissile1",
                BodyMeshes = new string[] { "cruiseMissile2" },
                HideMeshes = new string[] { "cruiseMissile2_fins", "cruiseMissile2_wings" },
                SourceTailZ = -2.446f
            },
            new TorpedoDef
            {
                Key = "megalodon", DisplayName = "NT-2 Megalodon", UnityName = "Torpedo20kt", SourceMissile = "CruiseMissile20kt",
                BodyMeshes = new string[] { "cruiseMissile1" },
                HideMeshes = new string[] { "cruiseMissile1_fins_L", "cruiseMissile1_fins_R" },
                SourceTailZ = -3.210f
            }
        };

        private static readonly HashSet<string> Unmatched = new HashSet<string>();
        private static bool assetsTried;
        private static bool summaryDirty;
        private static float summaryAt;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            AssetDir = Path.Combine(Path.GetDirectoryName(Info.Location), "assets");

            CfgEnabled = Config.Bind("General", "Enabled", true,
                "Replace the borrowed missile models of the Torpedo mod with the dedicated torpedo models.");
            CfgCompress = Config.Bind("General", "CompressTextures", true,
                "Compress the colour and mask textures on load (DXT5). Saves video memory; turn off for the sharpest stencils.");
            CfgIcons = Config.Bind("General", "ReplaceWeaponIcons", true,
                "Give the torpedoes their own line-art weapon icons instead of the icons of the missiles they were cloned from.");
            CfgSpin = Config.Bind("General", "SpinRotors", true,
                "Turn the propeller / pump-jet rotor blades of a launched torpedo. Off = the blades are part of the fixed model.");
            CfgVerbose = Config.Bind("Debug", "Verbose", false, "Log every object that gets a torpedo model.");
            CfgDumpPreview = Config.Bind("Debug", "DumpPreview", false,
                "Render each torpedo next to the missile it replaces and save PNGs to the plugin's 'preview' folder once the game has loaded.");
            CfgDumpAndQuit = Config.Bind("Debug", "QuitAfterPreview", false,
                "Close the game after the preview PNGs are written (only used together with DumpPreview).");

            if (!CfgEnabled.Value)
            {
                Log.LogInfo("Disabled in config; torpedoes keep the stock missile models.");
                return;
            }

            try
            {
                new Harmony(PluginGuid).PatchAll(typeof(TorpedoVisualsPlugin).Assembly);
            }
            catch (Exception e)
            {
                Log.LogError("Patching failed, torpedoes keep the stock models: " + e);
                return;
            }

            Log.LogInfo("Torpedo Visuals " + PluginVersion + " ready; assets in " + AssetDir);
            if (CfgDumpPreview.Value) StartCoroutine(PreviewDumper.Run());
        }

        private void Update()
        {
            if (summaryDirty && Time.realtimeSinceStartup >= summaryAt)
            {
                summaryDirty = false;
                for (int i = 0; i < Defs.Length; i++)
                {
                    TorpedoDef d = Defs[i];
                    if (!d.AssetsLoaded) continue;
                    Bounds b = d.FullMesh.bounds;
                    Log.LogInfo(string.Format(
                        "{0}: flight model x{1}, {2} mounted rounds on {3} mounts, {4} stock parts hidden, icon {9}; size XYZ ({5:0.000}, {6:0.000}, {7:0.000}) m, {8} tris",
                        d.DisplayName, d.FlightApplied, d.RoundsApplied, d.Mounts.Count, d.PartsHidden,
                        b.size.x, b.size.y, b.size.z, d.FullMesh.triangles.Length / 3, d.IconSet ? "replaced" : "stock"));
                }
            }
        }

        internal static void RequestSummary()
        {
            summaryDirty = true;
            summaryAt = Time.realtimeSinceStartup + 3f;
        }

        // ------------------------------------------------------------------ lookup

        internal static TorpedoDef Find(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return null;
            for (int i = 0; i < Defs.Length; i++)
            {
                if (objectName.StartsWith(Defs[i].UnityName, StringComparison.OrdinalIgnoreCase)) return Defs[i];
            }
            return null;
        }

        // ------------------------------------------------------------------ assets

        internal static void EnsureAssets()
        {
            if (assetsTried) return;
            assetsTried = true;
            for (int i = 0; i < Defs.Length; i++)
            {
                TorpedoDef d = Defs[i];
                try
                {
                    LoadMeshes(d);
                    d.Albedo = LoadTexture(d.Key + "_albedo.png", false, CfgCompress.Value);
                    d.Normal = LoadTexture(d.Key + "_normal.png", true, false);
                    d.Mask = LoadTexture(d.Key + "_mask.png", true, CfgCompress.Value);
                    d.AssetsLoaded = true;
                    if (CfgIcons.Value && File.Exists(Path.Combine(AssetDir, d.Key + "_icon.png")))
                    {
                        d.IconTex = LoadTexture(d.Key + "_icon.png", false, false);
                        d.IconTex.wrapMode = TextureWrapMode.Clamp;
                        d.IconTex.filterMode = FilterMode.Bilinear;
                    }
                }
                catch (Exception e)
                {
                    d.AssetsLoaded = false;
                    Log.LogError("Could not load the assets of " + d.DisplayName + " (it keeps the stock model): " + e.Message);
                }
            }
        }

        private static void LoadMeshes(TorpedoDef d)
        {
            string path = Path.Combine(AssetDir, d.Key + ".tmesh");
            Vector3[] verts;
            Vector3[] normals;
            Vector2[] uvs;
            int[] tris;
            int rotorA;
            int rotorB;
            using (BinaryReader br = new BinaryReader(File.OpenRead(path)))
            {
                if (br.ReadByte() != (byte)'T' || br.ReadByte() != (byte)'M' || br.ReadByte() != (byte)'S' || br.ReadByte() != (byte)'H')
                    throw new InvalidDataException(path + " is not a TMSH file");
                int version = br.ReadInt32();
                if (version != 1 && version != 2) throw new InvalidDataException("unsupported TMSH version " + version);
                int vc = br.ReadInt32();
                int ic = br.ReadInt32();
                d.MountOffsetY = br.ReadSingle();
                d.TailZ = br.ReadSingle();
                rotorA = ic;
                rotorB = ic;
                if (version >= 2)
                {
                    // indices [0, rotorA) are fixed, [rotorA, rotorB) one rotor, [rotorB, end) the counter-rotor
                    rotorA = br.ReadInt32();
                    rotorB = br.ReadInt32();
                }
                if (vc <= 0 || vc > 200000 || ic <= 0 || ic > 1200000 || ic % 3 != 0)
                    throw new InvalidDataException("implausible counts in " + path);
                if (rotorA < 3 || rotorA > rotorB || rotorB > ic || rotorA % 3 != 0 || rotorB % 3 != 0)
                    throw new InvalidDataException("implausible rotor ranges in " + path);
                verts = new Vector3[vc];
                normals = new Vector3[vc];
                uvs = new Vector2[vc];
                tris = new int[ic];
                for (int i = 0; i < vc; i++) verts[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < vc; i++) normals[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < vc; i++) uvs[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
                for (int i = 0; i < ic; i++)
                {
                    int idx = br.ReadInt32();
                    if (idx < 0 || idx >= vc) throw new InvalidDataException("index out of range in " + path);
                    tris[i] = idx;
                }
            }

            d.FullMesh = BuildMesh("Torpedo_" + d.Key + "_full", verts, normals, uvs, tris);
            Vector3[] raised = new Vector3[verts.Length];
            Vector3 up = new Vector3(0f, d.MountOffsetY, 0f);
            for (int i = 0; i < verts.Length; i++) raised[i] = verts[i] + up;
            d.MountedMesh = BuildMesh("Torpedo_" + d.Key + "_mounted", raised, normals, uvs, tris);

            d.FlightMesh = d.FullMesh;
            d.RotorA = null;
            d.RotorB = null;
            if (rotorA < tris.Length)
            {
                d.FlightMesh = BuildPart("Torpedo_" + d.Key, verts, normals, uvs, tris, 0, rotorA);
                if (rotorB > rotorA) d.RotorA = BuildPart("Torpedo_" + d.Key + "_rotorA", verts, normals, uvs, tris, rotorA, rotorB);
                if (tris.Length > rotorB) d.RotorB = BuildPart("Torpedo_" + d.Key + "_rotorB", verts, normals, uvs, tris, rotorB, tris.Length);
            }
        }

        /// <summary>A mesh made of one slice of the index list, with only the vertices that slice uses.</summary>
        private static Mesh BuildPart(string name, Vector3[] verts, Vector3[] normals, Vector2[] uvs, int[] tris, int start, int end)
        {
            int[] remap = new int[verts.Length];
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;
            List<Vector3> v = new List<Vector3>();
            List<Vector3> n = new List<Vector3>();
            List<Vector2> t = new List<Vector2>();
            int[] outTris = new int[end - start];
            for (int i = start; i < end; i++)
            {
                int src = tris[i];
                if (remap[src] < 0)
                {
                    remap[src] = v.Count;
                    v.Add(verts[src]);
                    n.Add(normals[src]);
                    t.Add(uvs[src]);
                }
                outTris[i - start] = remap[src];
            }
            return BuildMesh(name, v.ToArray(), n.ToArray(), t.ToArray(), outTris);
        }

        private static Mesh BuildMesh(string name, Vector3[] verts, Vector3[] normals, Vector2[] uvs, int[] tris)
        {
            Mesh m = new Mesh();
            m.name = name;
            m.hideFlags = HideFlags.HideAndDontSave;
            if (verts.Length > 65000) m.indexFormat = IndexFormat.UInt32;
            m.vertices = verts;
            m.normals = normals;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static Texture2D LoadTexture(string file, bool linear, bool compress)
        {
            string path = Path.Combine(AssetDir, file);
            byte[] bytes = File.ReadAllBytes(path);
            // A texture created as DXT5 makes LoadImage compress the PNG on load.
            Texture2D tex = new Texture2D(4, 4, compress ? TextureFormat.DXT5 : TextureFormat.RGBA32, true, linear);
            tex.name = Path.GetFileNameWithoutExtension(file);
            tex.hideFlags = HideFlags.HideAndDontSave;
            if (!ImageConversion.LoadImage(tex, bytes, true)) throw new InvalidDataException("could not decode " + path);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            return tex;
        }

        private static Material EnsureMaterial(TorpedoDef d, Material template)
        {
            if (d.Material != null) return d.Material;
            if (template == null) return null;
            Material m = new Material(template);
            m.name = "Torpedo_" + d.Key;
            m.hideFlags = HideFlags.HideAndDontSave;
            SetTex(m, "_BaseMap", d.Albedo);
            SetTex(m, "_MainTex", d.Albedo);
            SetTex(m, "_BumpMap", d.Normal);
            SetTex(m, "_MetallicGlossMap", d.Mask);   // R = metallic, A = smoothness
            SetTex(m, "_OcclusionMap", d.Mask);       // G = occlusion
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
            if (m.HasProperty("_OcclusionStrength")) m.SetFloat("_OcclusionStrength", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
            d.Material = m;
            return m;
        }

        private static void SetTex(Material m, string prop, Texture tex)
        {
            if (tex != null && m.HasProperty(prop)) m.SetTexture(prop, tex);
        }

        // ------------------------------------------------------------------ applying

        /// <summary>Swap the stock body for the torpedo model everywhere under <paramref name="root"/>.</summary>
        internal static void Apply(GameObject root, TorpedoDef d, string ownerName)
        {
            if (root == null || d == null) return;
            EnsureAssets();
            if (!d.AssetsLoaded) return;

            bool isFlight = root.GetComponent<Missile>() != null;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            int swapped = 0;
            int hidden = 0;
            int already = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null) continue;
                Mesh mesh = mf.sharedMesh;
                if (mesh == null) continue;
                if (d.IsOurs(mesh))
                {
                    already++;
                    continue;
                }
                string meshName = mesh.name;
                if (d.IsBody(meshName))
                {
                    MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null) continue;
                    Material mat = EnsureMaterial(d, mr.sharedMaterial);
                    if (mat == null) continue;
                    bool spin = isFlight && CfgSpin.Value && (d.RotorA != null || d.RotorB != null);
                    mf.sharedMesh = isFlight ? (spin ? d.FlightMesh : d.FullMesh) : d.MountedMesh;
                    mr.sharedMaterial = mat;
                    if (spin)
                    {
                        AddRotor(mf.transform, mr, "TorpedoRotorA", d.RotorA, mat, RotorDegreesPerSecond);
                        AddRotor(mf.transform, mr, "TorpedoRotorB", d.RotorB, mat, -RotorDegreesPerSecond);
                    }
                    LODGroup lod = mf.GetComponent<LODGroup>();
                    if (lod != null) lod.RecalculateBounds();
                    swapped++;
                }
                else if (d.IsHidden(meshName))
                {
                    MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null && mr.enabled)
                    {
                        mr.enabled = false;
                        hidden++;
                    }
                }
            }

            if (swapped == 0 && hidden == 0)
            {
                // Nothing recognisable (for example a mount another mod built from its own meshes): say so once.
                if (already == 0 && ownerName != null && Unmatched.Add(ownerName))
                {
                    List<string> names = new List<string>();
                    for (int i = 0; i < filters.Length && names.Count < 12; i++)
                    {
                        if (filters[i] != null && filters[i].sharedMesh != null && !names.Contains(filters[i].sharedMesh.name))
                            names.Add(filters[i].sharedMesh.name);
                    }
                    Log.LogInfo(string.Format("{0}: no stock {1} body found on '{2}', left as it is (meshes: {3})",
                        d.DisplayName, d.SourceMissile, ownerName, names.Count > 0 ? string.Join(", ", names.ToArray()) : "none"));
                }
                return;
            }

            if (isFlight)
            {
                if (swapped > 0)
                {
                    d.FlightApplied += swapped;
                    MoveTailEffects(root.transform, d);
                }
            }
            else
            {
                d.RoundsApplied += swapped;
                if (swapped > 0 && ownerName != null) d.Mounts.Add(ownerName);
            }
            d.PartsHidden += hidden;
            if (CfgVerbose.Value)
                Log.LogInfo(string.Format("{0}: {1} -> {2} bodies swapped, {3} stock parts hidden", d.DisplayName, root.name, swapped, hidden));
            RequestSummary();
        }

        private const float RotorDegreesPerSecond = 900f;

        /// <summary>Hang a blade mesh under the torpedo body as its own object so that it can turn.</summary>
        private static void AddRotor(Transform body, MeshRenderer bodyRenderer, string name, Mesh mesh, Material mat, float rate)
        {
            if (mesh == null || body.Find(name) != null) return;
            GameObject go = new GameObject(name);
            go.layer = body.gameObject.layer;
            go.transform.SetParent(body, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = bodyRenderer.shadowCastingMode;
            mr.receiveShadows = bodyRenderer.receiveShadows;
            go.AddComponent<RotorSpin>().DegreesPerSecond = rate;
        }

        /// <summary>The stock exhaust effects sit at the stock tail; follow the torpedo's own tail.</summary>
        private static void MoveTailEffects(Transform root, TorpedoDef d)
        {
            float shift = d.TailZ - d.SourceTailZ;
            if (Mathf.Abs(shift) < 0.02f) return;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.GetComponent<MeshFilter>() != null) continue;
                if (child.GetComponent<Camera>() != null) continue;
                if (child.GetComponent<ParticleSystem>() == null && child.GetComponentInChildren<ParticleSystem>(true) == null) continue;
                Vector3 p = child.localPosition;
                if (Mathf.Abs(p.z - d.SourceTailZ) > 0.6f) continue;
                p.z += shift;
                child.localPosition = p;
            }
        }

        /// <summary>Point the torpedo's WeaponInfo (shared by all of its mounts) at its own icon sprite.</summary>
        private static void ApplyIcon(GameObject flightPrefab, TorpedoDef d)
        {
            if (d.IconTex == null || flightPrefab == null) return;
            Missile missile = flightPrefab.GetComponent<Missile>();
            if (missile == null) return;
            WeaponInfo info = missile.GetWeaponInfo();
            if (info == null) return;
            if (d.Icon != null && info.weaponIcon == d.Icon) return;
            if (d.Icon == null)
            {
                float ppu = 100f;
                Vector2 pivot = new Vector2(0.5f, 0.5f);
                Sprite old = info.weaponIcon;
                if (old != null)
                {
                    ppu = old.pixelsPerUnit;
                    if (old.rect.width > 0f && old.rect.height > 0f)
                        pivot = new Vector2(old.pivot.x / old.rect.width, old.pivot.y / old.rect.height);
                }
                d.Icon = Sprite.Create(d.IconTex, new Rect(0f, 0f, d.IconTex.width, d.IconTex.height), pivot, ppu);
                d.Icon.name = "weaponIcon_" + d.Key;
                d.Icon.hideFlags = HideFlags.HideAndDontSave;
            }
            info.weaponIcon = d.Icon;
            d.IconSet = true;
        }

        /// <summary>Walk the encyclopedia and convert every torpedo prefab the Torpedo mod has created so far.</summary>
        internal static void ScanEncyclopedia(Encyclopedia enc)
        {
            if (enc == null) return;
            if (enc.missiles != null)
            {
                for (int i = 0; i < enc.missiles.Count; i++)
                {
                    MissileDefinition md = enc.missiles[i];
                    if (md == null || md.unitPrefab == null) continue;
                    TorpedoDef d = Find(md.name);
                    if (d == null) continue;
                    Apply(md.unitPrefab, d, md.name);
                    ApplyIcon(md.unitPrefab, d);
                }
            }
            if (enc.weaponMounts != null)
            {
                for (int i = 0; i < enc.weaponMounts.Count; i++)
                {
                    WeaponMount wm = enc.weaponMounts[i];
                    if (wm == null || wm.prefab == null) continue;
                    TorpedoDef d = Find(wm.name);
                    if (d != null) Apply(wm.prefab, d, wm.name);
                }
            }
        }
    }

    // The Torpedo mod builds its clones in a prefix/postfix of this same method (priority Last),
    // so run after it. The method is called again whenever another mod refreshes the encyclopedia.
    [HarmonyPatch(typeof(Encyclopedia), "AfterLoad", new Type[0])]
    internal static class Encyclopedia_AfterLoad_Patch
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter(new string[] { "neutral.torpedo" })]
        private static void Postfix(Encyclopedia __instance)
        {
            try
            {
                TorpedoVisualsPlugin.ScanEncyclopedia(__instance);
            }
            catch (Exception e)
            {
                TorpedoVisualsPlugin.Log.LogError("Encyclopedia scan failed: " + e);
            }
        }
    }

    // Safety net: a mount spawned from a prefab that was created after the last scan.
    [HarmonyPatch(typeof(Hardpoint), "SpawnMount")]
    internal static class Hardpoint_SpawnMount_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(WeaponMount weaponMount, GameObject __result)
        {
            try
            {
                if (__result == null || weaponMount == null) return;
                TorpedoDef d = TorpedoVisualsPlugin.Find(weaponMount.name);
                if (d == null) return;
                if (weaponMount.prefab != null) TorpedoVisualsPlugin.Apply(weaponMount.prefab, d, weaponMount.name);
                TorpedoVisualsPlugin.Apply(__result, d, weaponMount.name);
            }
            catch (Exception e)
            {
                TorpedoVisualsPlugin.Log.LogError("SpawnMount postfix failed: " + e);
            }
        }
    }

    // Safety net: a torpedo launched from a flight prefab that was created after the last scan.
    [HarmonyPatch(typeof(Missile), "Awake")]
    internal static class Missile_Awake_Patch
    {
        [HarmonyPostfix]
        private static void Postfix(Missile __instance)
        {
            try
            {
                if (__instance == null) return;
                GameObject go = __instance.gameObject;
                TorpedoDef d = TorpedoVisualsPlugin.Find(go.name);
                if (d != null) TorpedoVisualsPlugin.Apply(go, d, go.name);
            }
            catch (Exception e)
            {
                TorpedoVisualsPlugin.Log.LogError("Missile.Awake postfix failed: " + e);
            }
        }
    }
}
