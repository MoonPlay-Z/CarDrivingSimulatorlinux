using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>Utilidades para construir geometría procedural sin depender de assets.</summary>
    public static class ProcMesh
    {
        public const int VisualLayer = 2; // Ignore Raycast: los raycasts por defecto no tocan VFX/armas decorativas.

        static readonly Dictionary<PrimitiveType, Mesh> s_meshes = new Dictionary<PrimitiveType, Mesh>();

        public static Mesh GetPrimitive(PrimitiveType type)
        {
            Mesh mesh;
            if (s_meshes.TryGetValue(type, out mesh) && mesh != null) return mesh;

            var tmp = GameObject.CreatePrimitive(type);
            mesh = tmp.GetComponent<MeshFilter>() != null ? tmp.GetComponent<MeshFilter>().sharedMesh : null;
            Object.Destroy(tmp);
            s_meshes[type] = mesh;
            return mesh;
        }

        /// <summary>Crea una malla visual hija sin collider y en la capa IgnoreRaycast.</summary>
        public static GameObject Visual(Transform parent, PrimitiveType type, string name,
                                        Vector3 localPos, Vector3 localScale, Quaternion localRot,
                                        Material material)
        {
            return Visual(parent, GetPrimitive(type), name, localPos, localScale, localRot, material);
        }

        public static GameObject Visual(Transform parent, Mesh mesh, string name,
                                        Vector3 localPos, Vector3 localScale, Quaternion localRot,
                                        Material material)
        {
            var go = new GameObject(name);
            go.layer = VisualLayer;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            if (mesh != null)
            {
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
            }
            var mr = go.AddComponent<MeshRenderer>();
            if (material != null) mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return go;
        }

        /// <summary>Primitiva con collider (para muros, torretas y enemigos).</summary>
        public static GameObject Physical(Transform parent, PrimitiveType type, string name,
                                          Vector3 localPos, Vector3 localScale, Quaternion localRot,
                                          Material material, bool isTrigger = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null) col.isTrigger = isTrigger;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (material != null) mr.sharedMaterial = material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        public static void StripCollider(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                if (c != null) Object.Destroy(c);
        }

        public static bool BelongsTo(Transform candidate, GameObject owner)
        {
            if (candidate == null || owner == null) return false;
            return candidate == owner.transform || candidate.IsChildOf(owner.transform);
        }

        public static Vector3 NearestPointOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-8f) return a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
            return a + ab * t;
        }

        /// <summary>Distancia mínima entre dos segmentos (usada para interceptar proyectiles).</summary>
        public static float SegmentSegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2,
                                                   out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s, t;
            const float eps = 1e-7f;

            if (a <= eps && e <= eps) { c1 = p1; c2 = p2; return (c1 - c2).magnitude; }
            if (a <= eps) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= eps) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > eps ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
            return (c1 - c2).magnitude;
        }
    }
}
