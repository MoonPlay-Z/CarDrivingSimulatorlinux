using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// El juego original generaba parte de las colisiones por script (los
    /// MonoBehaviour de los bundles no son recuperables). La calzada principal
    /// (`M_Road-City_New`) viene con MeshFilter/MeshRenderer pero sin
    /// MeshCollider, así que el coche la atraviesa y cae del mundo.
    ///
    /// Usa la geometría original en estructuras estáticas legibles y reserva
    /// cajas aproximadas para mallas combinadas o no disponibles.
    /// </summary>
    public static class WorldColliders
    {
        static readonly string[] FloorHints =
        {
            "road", "floor", "ground", "terrain", "street", "track",
            "asphalt", "pavement", "sidewalk", "runway", "plaza",
            "calle", "vereda", "acera", "pavimento"
        };

        public static int Ensure(int maxColliders = 1500)
        {
            var filters = Object.FindObjectsOfType<MeshFilter>(true);
            var processedLodGroups = new HashSet<LODGroup>();
            int added = 0, meshAdded = 0, boxAdded = 0, scanned = 0;
            int skipped = 0, unreadable = 0, flatFallbacks = 0;

            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var go = mf.gameObject;
                if (!go.activeInHierarchy) continue;
                scanned++;
                if (HasCollider(go)) continue;

                var r = go.GetComponent<Renderer>();
                if (r == null) continue;
                Bounds b = r.bounds;
                Vector3 s = b.size;

                string n = go.name.ToLowerInvariant();
                // Planos de ayuda (LOD fade, carteles, agua, partículas) no
                // deben generar colisión.
                if (n.Contains("fade") || n.Contains("billboard") || n.Contains("impostor") ||
                    n.Contains("vfx") || n.Contains("particle") || n.Contains("water") ||
                    n.Contains("splash") || n.Contains("immersive") || n.Contains("sky"))
                {
                    skipped++;
                    continue;
                }
                bool floor = false;
                foreach (string h in FloorHints)
                {
                    if (n.Contains(h)) { floor = true; break; }
                }

                // Grandes estructuras (edificios, muros) o cualquier suelo.
                bool big = s.x * s.z >= 80f && s.y >= 2.5f;
                bool wall = s.y >= 8f && s.x * s.z >= 12f;
                if (!floor && !big && !wall) continue;

                if (!floor)
                {
                    GameObject target = go;
                    Bounds localBounds = r.localBounds;
                    var lodGroup = go.GetComponentInParent<LODGroup>();
                    if (lodGroup != null)
                    {
                        if (!processedLodGroups.Add(lodGroup)) continue;
                        target = lodGroup.gameObject;
                        int lodMeshesAdded;
                        if (TryAddLodGroupColliders(lodGroup, out lodMeshesAdded))
                        {
                            meshAdded += lodMeshesAdded;
                            added += lodMeshesAdded;
                            if (added >= maxColliders) break;
                            continue;
                        }
                        if (!TryGetLodGroupLocalBounds(lodGroup, out localBounds))
                        {
                            skipped++;
                            continue;
                        }

                        AddBoundsBoxCollider(target, localBounds, false);
                        boxAdded++;
                        added++;
                        if (added >= maxColliders) break;
                        continue;
                    }

                    // En static batching, sharedMesh puede abarcar toda la escena;
                    // su collider no representaría la forma de este renderer.
                    if (!r.isPartOfStaticBatch && mf.sharedMesh.isReadable &&
                        mf.sharedMesh.vertexCount <= 60000)
                    {
                        var structureCollider = go.AddComponent<MeshCollider>();
                        structureCollider.sharedMesh = mf.sharedMesh;
                        structureCollider.convex = false;
                        meshAdded++;
                    }
                    else
                    {
                        AddBoundsBoxCollider(target, localBounds, false);
                        boxAdded++;
                    }
                    added++;
                    if (added >= maxColliders) break;
                    continue;
                }

                bool flat = s.y <= 0.35f;
                if (!mf.sharedMesh.isReadable || mf.sharedMesh.vertexCount > 60000)
                {
                    if (flat)
                    {
                        AddBoundsBoxCollider(go, r.localBounds, true);
                        boxAdded++;
                        flatFallbacks++;
                        added++;
                    }
                    else
                    {
                        skipped++;
                        if (!mf.sharedMesh.isReadable) unreadable++;
                    }
                    if (added >= maxColliders) break;
                    continue;
                }

                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                meshAdded++;
                added++;
                if (added >= maxColliders) break;
            }

            Debug.Log("[ECDS] WorldColliders: " + scanned + " mallas, " + added +
                      " colliders añadidos (" + meshAdded + " MeshCollider, " + boxAdded +
                      " BoxCollider), " + flatFallbacks + " aproximaciones planas, " +
                      unreadable + " mallas no legibles omitidas, " + skipped + " omitidas");
            return added;
        }

        static bool TryAddLodGroupColliders(LODGroup group, out int added)
        {
            added = 0;
            var lods = group.GetLODs();
            if (lods.Length == 0) return false;

            var filters = new List<MeshFilter>();
            foreach (var renderer in lods[0].renderers)
            {
                if (renderer == null || renderer.isPartOfStaticBatch) return false;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null ||
                    !filter.sharedMesh.isReadable || filter.sharedMesh.vertexCount > 60000)
                    return false;
                filters.Add(filter);
            }
            if (filters.Count == 0) return false;

            foreach (var filter in filters)
            {
                if (HasCollider(filter.gameObject)) continue;
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = false;
                added++;
            }
            return added > 0;
        }

        static BoxCollider AddBoundsBoxCollider(GameObject go, Bounds meshBounds, bool thinSurface)
        {
            var box = go.AddComponent<BoxCollider>();
            Vector3 size = meshBounds.size;
            size.x = Mathf.Max(size.x, 0.05f);
            size.z = Mathf.Max(size.z, 0.05f);
            if (thinSurface)
            {
                float minHeight = 0.12f / Mathf.Max(0.01f, Mathf.Abs(go.transform.lossyScale.y));
                size.y = Mathf.Max(size.y, minHeight);
            }
            else
            {
                size.y = Mathf.Max(size.y, 0.05f);
            }

            box.center = meshBounds.center;
            box.size = size;
            return box;
        }

        static bool TryGetLodGroupLocalBounds(LODGroup group, out Bounds localBounds)
        {
            bool found = false;
            Bounds worldBounds = new Bounds();
            foreach (var lod in group.GetLODs())
            {
                foreach (var renderer in lod.renderers)
                {
                    if (renderer == null) continue;
                    if (!found)
                    {
                        worldBounds = renderer.bounds;
                        found = true;
                    }
                    else
                    {
                        worldBounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            if (!found)
            {
                localBounds = new Bounds();
                return false;
            }

            Vector3 center = group.transform.InverseTransformPoint(worldBounds.center);
            localBounds = new Bounds(center, Vector3.zero);
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            for (int z = 0; z < 2; z++)
            {
                Vector3 corner = worldBounds.center + Vector3.Scale(worldBounds.extents,
                    new Vector3(x == 0 ? -1f : 1f, y == 0 ? -1f : 1f, z == 0 ? -1f : 1f));
                localBounds.Encapsulate(group.transform.InverseTransformPoint(corner));
            }
            return true;
        }

        static bool HasCollider(GameObject go)
        {
            for (var t = go.transform; t != null; t = t.parent)
            {
                if (t.GetComponent<Collider>() != null) return true;
            }
            return false;
        }
    }
}
