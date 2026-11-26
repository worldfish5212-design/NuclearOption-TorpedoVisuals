// Debug aid for Torpedo Visuals (off by default, see the [Debug] section of the config file).
//
// Renders, with the game's own renderer and materials,
//   * every torpedo beside the stock missile it replaces, and
//   * a few torpedo weapon mounts beside the stock mounts they were cloned from (pylon contact, spacing),
// and writes the pictures as PNG files into the plugin's "preview" folder, so the result can be checked
// without flying a mission.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace TorpedoVisuals
{
    internal static class PreviewDumper
    {
        private const int Layer = 31;
        private const float FovV = 24f;

        internal static IEnumerator Run()
        {
            ManualLogSource log = TorpedoVisualsPlugin.Log;
            float deadline = Time.realtimeSinceStartup + 240f;
            while (Time.realtimeSinceStartup < deadline && !AllReady()) yield return new WaitForSecondsRealtime(1f);
            if (!AllReady()) log.LogWarning("Preview: not every torpedo material was ready in time; rendering what exists.");
            // other mods keep registering mounts for a moment after the first encyclopedia load
            yield return new WaitForSecondsRealtime(6f);

            string outDir = Path.Combine(Path.GetDirectoryName(TorpedoVisualsPlugin.AssetDir), "preview");
            Directory.CreateDirectory(outDir);

            GameObject stage = new GameObject("TorpedoVisualsPreview");
            UnityEngine.Object.DontDestroyOnLoad(stage);
            Camera main = Camera.main;
            // well above whatever the current scene shows, but inside its lighting
            Vector3 origin = (main != null ? main.transform.position : Vector3.zero) + new Vector3(0f, 400f, 0f);
            stage.transform.position = origin;

            GameObject lightGo = new GameObject("PreviewSun");
            lightGo.transform.SetParent(stage.transform, false);
            lightGo.transform.rotation = Quaternion.Euler(48f, 150f, 0f);
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = Color.white;
            sun.cullingMask = 1 << Layer;
            sun.shadows = LightShadows.None;

            GameObject camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(stage.transform, false);
            Camera cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.66f, 0.70f, 1f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 300f;
            cam.fieldOfView = FovV;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            RenderTexture rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.enabled = false;

            Vector3[] modelDirs = new Vector3[]
            {
                new Vector3(-0.72f, 0.42f, 0.78f),   // front quarter, from the port side
                new Vector3(-0.80f, 0.38f, -0.74f),  // rear quarter
                new Vector3(-1.00f, 0.06f, 0.00f),   // port side
                new Vector3(0.00f, 1.00f, 0.02f),    // top
                new Vector3(0.05f, 0.20f, -1.00f)    // tail-on
            };
            string[] modelNames = new string[] { "front", "rear", "side", "top", "tail" };
            Vector3[] mountDirs = new Vector3[]
            {
                new Vector3(-0.70f, -0.22f, 0.74f),  // front quarter, from slightly below (how you see a loaded pylon)
                new Vector3(-1.00f, 0.00f, 0.00f),   // port side: lug / pylon contact
                new Vector3(0.00f, 0.02f, 1.00f)     // nose-on: spacing between neighbours
            };
            string[] mountNames = new string[] { "quarter", "side", "nose" };

            TorpedoDef[] defs = TorpedoVisualsPlugin.Defs;
            int shots = 0;
            for (int i = 0; i < defs.Length; i++)
            {
                TorpedoDef d = defs[i];
                if (!d.AssetsLoaded || d.Material == null) continue;

                // ---- the model beside the stock missile
                GameObject pair = new GameObject("pair_" + d.Key);
                pair.transform.SetParent(stage.transform, false);
                MakeModel(pair.transform, "torpedo", d.FullMesh, d.Material, Vector3.zero);
                Mesh stockMesh;
                Material stockMat;
                if (FindStock(d, out stockMesh, out stockMat))
                {
                    float gap = Mathf.Max(1.0f, stockMesh.bounds.size.x * 0.5f + d.FullMesh.bounds.size.x * 0.5f + 0.35f);
                    MakeModel(pair.transform, "stock", stockMesh, stockMat, new Vector3(gap, 0f, 0f));
                }
                yield return null;
                Bounds pb = BoundsOf(pair);
                for (int v = 0; v < modelDirs.Length; v++)
                {
                    Frame(cam, pb, modelDirs[v].normalized, v == 3 ? Vector3.forward : Vector3.up, v == 4 ? 0.55f : 1f);
                    cam.enabled = true;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Save(rt, Path.Combine(outDir, d.Key + "_" + modelNames[v] + ".png"));
                    cam.enabled = false;
                    shots++;
                }
                UnityEngine.Object.Destroy(pair);
                yield return null;

                // ---- the converted flight prefab itself (body plus the separate rotor children), from behind
                GameObject flight = FindFlightPrefab(d);
                if (flight != null)
                {
                    GameObject fh = new GameObject("flight_" + d.Key);
                    fh.transform.SetParent(stage.transform, false);
                    fh.SetActive(false);
                    CloneVisual(flight, fh.transform, Vector3.zero);
                    fh.SetActive(true);
                    yield return null;
                    Bounds fb = BoundsOf(fh);
                    Vector3[] fdirs = new Vector3[] { new Vector3(-0.55f, 0.35f, -0.76f), new Vector3(0.12f, 0.18f, -1.00f) };
                    string[] fnames = new string[] { "rear", "tail" };
                    for (int v = 0; v < fdirs.Length; v++)
                    {
                        Frame(cam, fb, fdirs[v].normalized, Vector3.up, v == 1 ? 0.45f : 1f);
                        cam.enabled = true;
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Save(rt, Path.Combine(outDir, d.Key + "_flightprefab_" + fnames[v] + ".png"));
                        cam.enabled = false;
                        shots++;
                    }
                    UnityEngine.Object.Destroy(fh);
                    yield return null;
                }

                // ---- a few mounts beside the stock mounts they were cloned from
                List<WeaponMount> mounts = PickMounts(d, 3);
                for (int m = 0; m < mounts.Count; m++)
                {
                    WeaponMount wm = mounts[m];
                    GameObject holder = new GameObject("mounts_" + wm.name);
                    holder.transform.SetParent(stage.transform, false);
                    holder.SetActive(false);                       // nothing wakes up while we strip the scripts
                    GameObject mine = CloneVisual(wm.prefab, holder.transform, Vector3.zero);
                    WeaponMount src = FindMount(d.SourceMissile + wm.name.Substring(d.UnityName.Length));
                    if (src != null && src.prefab != null)
                    {
                        Bounds mb = LocalRendererBounds(mine);
                        CloneVisual(src.prefab, holder.transform, new Vector3(Mathf.Max(1.6f, mb.size.x + 0.9f), 0f, 0f));
                    }
                    holder.SetActive(true);
                    yield return null;
                    Bounds hb = BoundsOf(holder);
                    for (int v = 0; v < mountDirs.Length; v++)
                    {
                        Frame(cam, hb, mountDirs[v].normalized, Vector3.up, 1f);
                        cam.enabled = true;
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        Save(rt, Path.Combine(outDir, d.Key + "_mount_" + Sanitize(wm.name) + "_" + mountNames[v] + ".png"));
                        cam.enabled = false;
                        shots++;
                    }
                    UnityEngine.Object.Destroy(holder);
                    yield return null;
                }
            }

            cam.targetTexture = null;
            UnityEngine.Object.Destroy(stage);
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            log.LogInfo("Preview: " + shots + " PNGs written to " + outDir);
            if (TorpedoVisualsPlugin.CfgDumpAndQuit.Value)
            {
                log.LogInfo("Preview: QuitAfterPreview is set, closing the game.");
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit();
            }
        }

        private static bool AllReady()
        {
            TorpedoDef[] defs = TorpedoVisualsPlugin.Defs;
            bool any = false;
            for (int i = 0; i < defs.Length; i++)
            {
                if (defs[i].AssetsLoaded && defs[i].Material == null) return false;
                if (defs[i].Material != null) any = true;
            }
            return any;
        }

        /// <summary>Place the camera so that <paramref name="b"/> fills the picture when seen from <paramref name="dir"/>.</summary>
        private static void Frame(Camera cam, Bounds b, Vector3 dir, Vector3 up, float tighten)
        {
            Quaternion rot = Quaternion.LookRotation(-dir, up);
            Vector3 right = rot * Vector3.right;
            Vector3 camUp = rot * Vector3.up;
            Vector3 e = b.extents;
            float halfW = Mathf.Abs(right.x) * e.x + Mathf.Abs(right.y) * e.y + Mathf.Abs(right.z) * e.z;
            float halfH = Mathf.Abs(camUp.x) * e.x + Mathf.Abs(camUp.y) * e.y + Mathf.Abs(camUp.z) * e.z;
            float depth = Mathf.Abs(dir.x) * e.x + Mathf.Abs(dir.y) * e.y + Mathf.Abs(dir.z) * e.z;
            float tanV = Mathf.Tan(FovV * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * 16f / 9f;
            float dist = 1.18f * tighten * Mathf.Max(halfW / tanH, halfH / tanV) + depth;
            cam.transform.position = b.center + dir * dist;
            cam.transform.rotation = rot;
        }

        private static Bounds BoundsOf(GameObject root)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(false);
            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            bool first = true;
            for (int i = 0; i < rs.Length; i++)
            {
                if (!rs[i].enabled || !(rs[i] is MeshRenderer)) continue;
                if (first)
                {
                    b = rs[i].bounds;
                    first = false;
                }
                else
                {
                    b.Encapsulate(rs[i].bounds);
                }
            }
            return b;
        }

        /// <summary>Bounds of a (possibly inactive) hierarchy in its root's local space.</summary>
        private static Bounds LocalRendererBounds(GameObject root)
        {
            MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
            for (int i = 0; i < mfs.Length; i++)
            {
                Mesh mesh = mfs[i].sharedMesh;
                MeshRenderer mr = mfs[i].GetComponent<MeshRenderer>();
                if (mesh == null || mr == null || !mr.enabled) continue;
                Matrix4x4 m = toRoot * mfs[i].transform.localToWorldMatrix;
                Bounds mb = mesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (first)
                    {
                        b = new Bounds(p, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        b.Encapsulate(p);
                    }
                }
            }
            return b;
        }

        private static GameObject MakeModel(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.layer = Layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A picture-only copy of a prefab: same renderers, no game scripts, no physics, no sound.</summary>
        private static GameObject CloneVisual(GameObject prefab, Transform inactiveParent, Vector3 localPos)
        {
            GameObject go = UnityEngine.Object.Instantiate(prefab, inactiveParent);
            go.name = prefab.name + "_preview";
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            // several passes: a component can only go once nothing else on the object requires it
            for (int pass = 0; pass < 3; pass++)
            {
                Component[] comps = go.GetComponentsInChildren<Component>(true);
                for (int i = 0; i < comps.Length; i++)
                {
                    Component c = comps[i];
                    if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer) continue;
                    try
                    {
                        UnityEngine.Object.DestroyImmediate(c);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            Transform[] all = go.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) all[i].gameObject.layer = Layer;
            go.SetActive(true);
            return go;
        }

        private static List<WeaponMount> PickMounts(TorpedoDef d, int max)
        {
            List<WeaponMount> all = new List<WeaponMount>();
            Encyclopedia enc = Encyclopedia.i;
            if (enc == null || enc.weaponMounts == null) return all;
            for (int i = 0; i < enc.weaponMounts.Count; i++)
            {
                WeaponMount wm = enc.weaponMounts[i];
                if (wm == null || wm.prefab == null || wm.name == null) continue;
                if (!wm.name.StartsWith(d.UnityName, StringComparison.OrdinalIgnoreCase)) continue;
                if (!d.Mounts.Contains(wm.name)) continue;
                all.Add(wm);
            }
            // external pylons first (their lug / rail contact is the interesting part), then the fullest bay
            all.Sort(delegate(WeaponMount a, WeaponMount b) { return Rank(a).CompareTo(Rank(b)); });
            if (all.Count > max) all.RemoveRange(max, all.Count - max);
            return all;
        }

        private static int Rank(WeaponMount wm)
        {
            string n = wm.name.ToLowerInvariant();
            if (n.Contains("internal")) return 100 - Mathf.Min(wm.ammo, 50);
            if (n.Contains("single")) return 0;
            if (n.Contains("double") || n.Contains("x2")) return 1;
            return 10;
        }

        private static WeaponMount FindMount(string name)
        {
            Encyclopedia enc = Encyclopedia.i;
            if (enc == null || enc.weaponMounts == null) return null;
            for (int i = 0; i < enc.weaponMounts.Count; i++)
            {
                WeaponMount wm = enc.weaponMounts[i];
                if (wm != null && string.Equals(wm.name, name, StringComparison.OrdinalIgnoreCase)) return wm;
            }
            return null;
        }

        private static GameObject FindFlightPrefab(TorpedoDef d)
        {
            Encyclopedia enc = Encyclopedia.i;
            if (enc == null || enc.missiles == null) return null;
            for (int i = 0; i < enc.missiles.Count; i++)
            {
                MissileDefinition md = enc.missiles[i];
                if (md == null || md.unitPrefab == null || md.name == null) continue;
                if (md.name.StartsWith(d.UnityName, StringComparison.OrdinalIgnoreCase)) return md.unitPrefab;
            }
            return null;
        }

        private static bool FindStock(TorpedoDef d, out Mesh mesh, out Material mat)
        {
            mesh = null;
            mat = null;
            Encyclopedia enc = Encyclopedia.i;
            if (enc == null || enc.missiles == null) return false;
            for (int i = 0; i < enc.missiles.Count; i++)
            {
                MissileDefinition md = enc.missiles[i];
                if (md == null || md.unitPrefab == null || md.name != d.SourceMissile) continue;
                MeshFilter mf = md.unitPrefab.GetComponent<MeshFilter>();
                MeshRenderer mr = md.unitPrefab.GetComponent<MeshRenderer>();
                if (mf == null || mr == null) continue;
                mesh = mf.sharedMesh;
                mat = mr.sharedMaterial;
                return mesh != null && mat != null;
            }
            return false;
        }

        private static string Sanitize(string s)
        {
            char[] c = s.ToCharArray();
            for (int i = 0; i < c.Length; i++)
            {
                if (!char.IsLetterOrDigit(c[i]) && c[i] != '_' && c[i] != '-') c[i] = '_';
            }
            return new string(c);
        }

        private static void Save(RenderTexture rt, string path)
        {
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(tex));
            UnityEngine.Object.Destroy(tex);
        }
    }
}
