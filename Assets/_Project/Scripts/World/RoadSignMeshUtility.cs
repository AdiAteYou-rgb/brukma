using System.Collections.Generic;
using UnityEngine;

namespace RoadTrip.World
{
    /// <summary>
    /// Procedural sculpted Eastern European road sign &amp; delineator post meshes
    /// shared identically by RoadChunkBuilder and InfiniteExpanseTerrain (zero primitive cubes/cylinders!).
    /// </summary>
    public static class RoadSignMeshUtility
    {
        private static Mesh _cachedArrowSignBlade;
        private static Mesh _cachedOctFooting;
        private static Mesh _cachedPoleWithCap;
        private static Mesh _cachedDelineatorPost;

        public static Mesh GetDelineatorPostMesh(bool isEditorPreview)
        {
            if (_cachedDelineatorPost != null) return _cachedDelineatorPost;
            // Tapered chamfered European roadside delineator guide post with sloped cap!
            var mesh = new Mesh { name = "DelineatorPostSculpted" };
            float w = 0.085f, d = 0.055f, h0 = 0.0f, h1 = 1.05f, h2 = 1.18f;
            Vector3[] v =
            {
                // Base ring (0..3)
                new(-w, h0, -d), new(w, h0, -d), new(w, h0, d), new(-w, h0, d),
                // Mid ring slightly narrower (4..7)
                new(-w * 0.88f, h1, -d * 0.90f), new(w * 0.88f, h1, -d * 0.90f),
                new(w * 0.88f, h1, d * 0.90f), new(-w * 0.88f, h1, d * 0.90f),
                // Sloped European cap (8..11) — angled front-to-back
                new(-w * 0.84f, h2, -d * 0.86f), new(w * 0.84f, h2, -d * 0.86f),
                new(w * 0.84f, h1 + 0.05f, d * 0.86f), new(-w * 0.84f, h1 + 0.05f, d * 0.86f),
            };
            var uv = new Vector2[v.Length];
            var col = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float t = Mathf.Clamp01(v[i].y / h2);
                uv[i] = new Vector2(v[i].x * 4f + 0.5f, t);
                col[i] = new Color(0.28f, Mathf.Lerp(0.65f, 0.98f, t), Mathf.Clamp01(1f - t * 1.1f), 1f);
            }
            var tris = new List<int>(64);
            AddQuadRing(tris, 0, 4);
            AddQuadRing(tris, 4, 8);
            // Top cap
            tris.Add(8); tris.Add(11); tris.Add(10);
            tris.Add(8); tris.Add(10); tris.Add(9);
            // Bottom cap
            tris.Add(0); tris.Add(1); tris.Add(2);
            tris.Add(0); tris.Add(2); tris.Add(3);

            mesh.vertices = v;
            mesh.uv = uv;
            mesh.colors = col;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (!isEditorPreview) _cachedDelineatorPost = mesh;
            else mesh.hideFlags = HideFlags.DontSave;
            return mesh;
        }

        public static Mesh GetArrowBladeMesh(float bodyLen = 1.15f, float tipLen = 0.28f, float height = 0.30f, float thickness = 0.045f)
        {
            if (_cachedArrowSignBlade != null && Mathf.Abs(bodyLen - 1.15f) < 0.01f) return _cachedArrowSignBlade;

            float hy = height * 0.5f;
            float hz = thickness * 0.5f;
            float xBack = -bodyLen * 0.5f;
            float xShoulder = bodyLen * 0.5f;
            float xTip = xShoulder + tipLen;

            // 5-sided pointed chevron arrow plate (flat-shaded crisp rim!)
            Vector2[] poly =
            {
                new(xBack, -hy),
                new(xShoulder, -hy),
                new(xTip, 0f),
                new(xShoulder, hy),
                new(xBack, hy),
            };
            var v = new List<Vector3>(32);
            var uv = new List<Vector2>(32);
            var tris = new List<int>(48);

            // Front face (+Z)
            int fStart = v.Count;
            for (int i = 0; i < 5; i++)
            {
                v.Add(new Vector3(poly[i].x, poly[i].y, hz));
                uv.Add(new Vector2((poly[i].x - xBack) / (xTip - xBack), (poly[i].y + hy) / height));
            }
            tris.Add(fStart + 0); tris.Add(fStart + 3); tris.Add(fStart + 1);
            tris.Add(fStart + 0); tris.Add(fStart + 4); tris.Add(fStart + 3);
            tris.Add(fStart + 1); tris.Add(fStart + 3); tris.Add(fStart + 2);

            // Back face (-Z)
            int bStart = v.Count;
            for (int i = 0; i < 5; i++)
            {
                v.Add(new Vector3(poly[i].x, poly[i].y, -hz));
                uv.Add(new Vector2((poly[i].x - xBack) / (xTip - xBack), (poly[i].y + hy) / height));
            }
            tris.Add(bStart + 0); tris.Add(bStart + 1); tris.Add(bStart + 3);
            tris.Add(bStart + 0); tris.Add(bStart + 3); tris.Add(bStart + 4);
            tris.Add(bStart + 1); tris.Add(bStart + 2); tris.Add(bStart + 3);

            // Rim bevel sides
            for (int i = 0; i < 5; i++)
            {
                int ni = (i + 1) % 5;
                int s = v.Count;
                v.Add(new Vector3(poly[i].x, poly[i].y, hz));
                v.Add(new Vector3(poly[ni].x, poly[ni].y, hz));
                v.Add(new Vector3(poly[ni].x, poly[ni].y, -hz));
                v.Add(new Vector3(poly[i].x, poly[i].y, -hz));
                uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
                tris.Add(s + 0); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s + 0); tris.Add(s + 2); tris.Add(s + 3);
            }

            var mesh = new Mesh { name = "RoadSign_ArrowBlade" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (Mathf.Abs(bodyLen - 1.15f) < 0.01f) _cachedArrowSignBlade = mesh;
            return mesh;
        }

        public static Mesh GetOctagonalFootingMesh()
        {
            if (_cachedOctFooting != null) return _cachedOctFooting;
            const int segs = 8;
            const float rBot = 0.24f, rTop = 0.16f, h = 0.34f;
            var v = new List<Vector3>(segs * 2 + 2);
            var tris = new List<int>(segs * 12);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * rBot, -0.05f, Mathf.Sin(a) * rBot));
                v.Add(new Vector3(Mathf.Cos(a) * rTop, h, Mathf.Sin(a) * rTop));
            }
            int topCenter = v.Count;
            v.Add(new Vector3(0f, h, 0f));
            for (int i = 0; i < segs; i++)
            {
                int ni = (i + 1) % segs;
                int b0 = i * 2, t0 = b0 + 1, b1 = ni * 2, t1 = b1 + 1;
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
                tris.Add(t0); tris.Add(topCenter); tris.Add(t1);
            }
            var mesh = new Mesh { name = "RoadSign_OctFooting" };
            mesh.SetVertices(v);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _cachedOctFooting = mesh;
            return mesh;
        }

        public static Mesh GetPoleWithCapMesh()
        {
            if (_cachedPoleWithCap != null) return _cachedPoleWithCap;
            const int segs = 10;
            const float r = 0.048f, h = 3.25f;
            var v = new List<Vector3>(segs * 3 + 2);
            var tris = new List<int>(segs * 18);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * r, 0.25f, s * r));
                v.Add(new Vector3(c * r, h, s * r));
                v.Add(new Vector3(c * (r * 1.18f), h + 0.04f, s * (r * 1.18f)));
            }
            int apex = v.Count;
            v.Add(new Vector3(0f, h + 0.10f, 0f));
            for (int i = 0; i < segs; i++)
            {
                int ni = (i + 1) % segs;
                int a0 = i * 3, b0 = a0 + 1, c0 = a0 + 2;
                int a1 = ni * 3, b1 = a1 + 1, c1 = a1 + 2;
                tris.Add(a0); tris.Add(b0); tris.Add(a1);
                tris.Add(a1); tris.Add(b0); tris.Add(b1);
                tris.Add(b0); tris.Add(c0); tris.Add(b1);
                tris.Add(b1); tris.Add(c0); tris.Add(c1);
                tris.Add(c0); tris.Add(apex); tris.Add(c1);
            }
            var mesh = new Mesh { name = "RoadSign_Pole" };
            mesh.SetVertices(v);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _cachedPoleWithCap = mesh;
            return mesh;
        }

        public static GameObject SpawnSculptedFourWaySign(
            Transform parent, string name, Vector3 localPos, float yawDeg,
            InfiniteRoadProfile profile, bool includeCollider, bool isEditorPreview)
        {
            var root = new GameObject(name);
            if (isEditorPreview) root.hideFlags = HideFlags.DontSave;
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            Material poleMat = profile.RoadAsphaltMaterial != null ? profile.RoadAsphaltMaterial : profile.MarkerPostMaterial;
            Material yellowMat = profile.RoadSignMaterial != null ? profile.RoadSignMaterial : profile.MarkerPostMaterial;
            Material whiteMat = profile.RoadLineMaterial != null ? profile.RoadLineMaterial : profile.MarkerPostMaterial;

            AddPart(root.transform, "Footing", Vector3.zero, Quaternion.identity, GetOctagonalFootingMesh(), profile.BoulderMaterial ?? poleMat, isEditorPreview);
            var pole = AddPart(root.transform, "Pole", Vector3.zero, Quaternion.identity, GetPoleWithCapMesh(), poleMat, isEditorPreview);
            if (includeCollider)
            {
                var cc = pole.AddComponent<CapsuleCollider>();
                cc.center = new Vector3(0f, 1.65f, 0f);
                cc.radius = 0.08f;
                cc.height = 3.25f;
            }

            // Two opposing yellow East-West pointed chevron arrow blades + two white North-South arrow blades!
            Mesh arrow = GetArrowBladeMesh();
            AddPart(root.transform, "Arrow_East", new Vector3(0.42f, 2.52f, 0.06f), Quaternion.identity, arrow, yellowMat, isEditorPreview);
            AddPart(root.transform, "Arrow_West", new Vector3(-0.42f, 2.20f, -0.06f), Quaternion.Euler(0f, 180f, 0f), arrow, yellowMat, isEditorPreview);
            AddPart(root.transform, "Arrow_North", new Vector3(0.06f, 2.94f, 0.42f), Quaternion.Euler(0f, -90f, 0f), arrow, whiteMat, isEditorPreview);
            AddPart(root.transform, "Arrow_South", new Vector3(-0.06f, 2.66f, -0.42f), Quaternion.Euler(0f, 90f, 0f), arrow, whiteMat, isEditorPreview);
            return root;
        }

        public static GameObject SpawnSculptedJunctionSign(
            Transform parent, string name, Vector3 localPos, float yawDeg, float sideSign,
            InfiniteRoadProfile profile, bool includeCollider, bool isEditorPreview)
        {
            var root = new GameObject(name);
            if (isEditorPreview) root.hideFlags = HideFlags.DontSave;
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            Material poleMat = profile.RoadAsphaltMaterial != null ? profile.RoadAsphaltMaterial : profile.MarkerPostMaterial;
            Material yellowMat = profile.RoadSignMaterial != null ? profile.RoadSignMaterial : profile.MarkerPostMaterial;
            Material whiteMat = profile.RoadLineMaterial != null ? profile.RoadLineMaterial : profile.MarkerPostMaterial;

            AddPart(root.transform, "Footing", Vector3.zero, Quaternion.identity, GetOctagonalFootingMesh(), profile.BoulderMaterial ?? poleMat, isEditorPreview);
            var pole = AddPart(root.transform, "Pole", Vector3.zero, Quaternion.identity, GetPoleWithCapMesh(), poleMat, isEditorPreview);
            if (includeCollider)
            {
                var cc = pole.AddComponent<CapsuleCollider>();
                cc.center = new Vector3(0f, 1.65f, 0f);
                cc.radius = 0.08f;
                cc.height = 3.25f;
            }

            Mesh arrow = GetArrowBladeMesh();
            float turnYaw = sideSign > 0f ? -24f : 204f;
            AddPart(root.transform, "TurnoffArrow", new Vector3(sideSign * 0.42f, 2.48f, 0.06f), Quaternion.Euler(0f, turnYaw, 0f), arrow, yellowMat, isEditorPreview);
            AddPart(root.transform, "HighwayArrow", new Vector3(0.06f, 2.90f, 0.40f), Quaternion.Euler(0f, -90f, 0f), arrow, whiteMat, isEditorPreview);
            return root;
        }

        private static GameObject AddPart(Transform parent, string name, Vector3 pos, Quaternion rot, Mesh mesh, Material mat, bool isEditorPreview)
        {
            var go = new GameObject(name);
            if (isEditorPreview) go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void AddQuadRing(List<int> tris, int a0, int b0)
        {
            for (int i = 0; i < 4; i++)
            {
                int ni = (i + 1) % 4;
                tris.Add(a0 + i); tris.Add(b0 + i); tris.Add(a0 + ni);
                tris.Add(a0 + ni); tris.Add(b0 + i); tris.Add(b0 + ni);
            }
        }
    }
}
