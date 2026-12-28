using System.Collections.Generic;
using UnityEngine;

namespace RoadTrip.Interaction
{
    /// <summary>
    /// Pure procedural low-poly mesh generator for first-person and third-person sleeves,
    /// cuffs, palms, and articulated finger segments matching the project's Sculta aesthetic.
    /// </summary>
    public static class CharacterHandMeshBuilder
    {
        /// <summary>
        /// Builds a closed, tapered low-poly cloth sleeve along +Z (0 to length) with subtle
        /// longitudinal cloth-wrinkle variation so stretched sleeves still read as fabric.
        /// Pass length = 1f for unit-length segments scaled along Z by solved bone length.
        /// </summary>
        public static Mesh BuildSleeveSegmentMesh(
            float length,
            float startRadius,
            float endRadius,
            int radialSegments = 10,
            int rings = 5)
        {
            radialSegments = Mathf.Max(6, radialSegments);
            rings = Mathf.Max(2, rings);

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float z = v * length;
                float baseRadius = Mathf.Lerp(startRadius, endRadius, v);

                // Subtle cloth fold modulation that vanishes smoothly at the ends.
                float endFade = Mathf.Sin(v * Mathf.PI);
                float foldWave = Mathf.Sin(v * Mathf.PI * 3.0f) * 0.055f * endFade;

                for (int s = 0; s < radialSegments; s++)
                {
                    float u = (float)s / radialSegments;
                    float theta = u * Mathf.PI * 2f;
                    float radialWrinkle = 1f + foldWave + Mathf.Sin(theta * 3f + v * 5.2f) * 0.032f * endFade;
                    float radius = baseRadius * radialWrinkle;

                    vertices.Add(new Vector3(Mathf.Cos(theta) * radius, Mathf.Sin(theta) * radius, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            // Side quads (outward CW winding in Unity left-handed space).
            for (int r = 0; r < rings; r++)
            {
                int rowA = r * radialSegments;
                int rowB = (r + 1) * radialSegments;
                for (int s = 0; s < radialSegments; s++)
                {
                    int next = (s + 1) % radialSegments;
                    int a = rowA + s;
                    int b = rowA + next;
                    int c = rowB + s;
                    int d = rowB + next;

                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);

                    triangles.Add(b);
                    triangles.Add(d);
                    triangles.Add(c);
                }
            }

            // Closed start cap (normal -Z).
            int startCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < radialSegments; s++)
            {
                int next = (s + 1) % radialSegments;
                triangles.Add(startCenter);
                triangles.Add(next);
                triangles.Add(s);
            }

            // Closed end cap (normal +Z).
            int lastRow = rings * radialSegments;
            int endCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, length));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < radialSegments; s++)
            {
                int next = (s + 1) % radialSegments;
                triangles.Add(endCenter);
                triangles.Add(lastRow + s);
                triangles.Add(lastRow + next);
            }

            var mesh = new Mesh { name = "ProceduralSleeveSegment" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a short non-stretched flared jacket cuff sitting just behind the wrist (z = -length to +0.005)
        /// so extreme arm extension never distorts the cuff shape around the wrist.
        /// </summary>
        public static Mesh BuildCuffMesh(
            float length = 0.050f,
            float wristRadius = 0.044f,
            float flareRadius = 0.054f,
            int radialSegments = 10)
        {
            radialSegments = Mathf.Max(6, radialSegments);

            float zStart = -length + 0.005f;
            float zEnd = 0.005f;

            float[] zs = { zStart, Mathf.Lerp(zStart, zEnd, 0.35f), Mathf.Lerp(zStart, zEnd, 0.78f), zEnd };
            float[] rs = { flareRadius * 0.96f, flareRadius, wristRadius * 1.10f, wristRadius * 1.02f };

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (int r = 0; r < zs.Length; r++)
            {
                float v = (float)r / (zs.Length - 1);
                for (int s = 0; s < radialSegments; s++)
                {
                    float u = (float)s / radialSegments;
                    float theta = u * Mathf.PI * 2f;
                    float wrinkle = 1f + Mathf.Sin(theta * 4f + r * 0.8f) * 0.025f;
                    float radius = rs[r] * wrinkle;
                    vertices.Add(new Vector3(Mathf.Cos(theta) * radius, Mathf.Sin(theta) * radius, zs[r]));
                    uvs.Add(new Vector2(u, v));
                }
            }

            for (int r = 0; r < zs.Length - 1; r++)
            {
                int rowA = r * radialSegments;
                int rowB = (r + 1) * radialSegments;
                for (int s = 0; s < radialSegments; s++)
                {
                    int next = (s + 1) % radialSegments;
                    triangles.Add(rowA + s);
                    triangles.Add(rowA + next);
                    triangles.Add(rowB + s);

                    triangles.Add(rowA + next);
                    triangles.Add(rowB + next);
                    triangles.Add(rowB + s);
                }
            }

            // Back cap (-Z)
            int backCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, zStart));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < radialSegments; s++)
            {
                int next = (s + 1) % radialSegments;
                triangles.Add(backCenter);
                triangles.Add(next);
                triangles.Add(s);
            }

            // Front cap (+Z)
            int frontRow = (zs.Length - 1) * radialSegments;
            int frontCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, zEnd));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < radialSegments; s++)
            {
                int next = (s + 1) % radialSegments;
                triangles.Add(frontCenter);
                triangles.Add(frontRow + s);
                triangles.Add(frontRow + next);
            }

            var mesh = new Mesh { name = "ProceduralSleeveCuff" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a sculpted, chamfered low-poly wrist stub + palm along +Z (z = 0 wrist to z = 0.088 knuckles).
        /// +Y = dorsal (back of hand), -Y = palm face, medial thumb edge at -X (right hand) or +X (left hand).
        /// </summary>
        public static Mesh BuildPalmMesh(bool isLeft)
        {
            const int ringVerts = 8;

            // Cross-section rings from wrist (-0.014 inside cuff) to knuckle ridge (0.088).
            float[] zVals = { -0.014f, 0.008f, 0.036f, 0.068f, 0.088f };
            float[] halfWidths = { 0.029f, 0.032f, 0.041f, 0.044f, 0.041f };
            float[] halfThicks = { 0.020f, 0.019f, 0.017f, 0.015f, 0.013f };
            float[] xShifts = { 0.000f, 0.000f, -0.003f, -0.002f, 0.000f }; // subtle thenar bulge on -X (right hand)
            float[] yShifts = { 0.000f, 0.000f, 0.001f, 0.002f, 0.001f };

            // Octagonal chamfered profile (angles chosen for clean flat back/palm and beveled edges).
            float[] profileX = { 1.00f, 0.72f, 0.00f, -0.78f, -1.00f, -0.74f, 0.00f, 0.74f };
            float[] profileY = { 0.05f, 0.88f, 1.00f, 0.88f, 0.00f, -0.84f, -0.94f, -0.82f };

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            float mirror = isLeft ? -1f : 1f;

            for (int r = 0; r < zVals.Length; r++)
            {
                float v = (float)r / (zVals.Length - 1);
                for (int s = 0; s < ringVerts; s++)
                {
                    float u = (float)s / ringVerts;
                    float localX = (xShifts[r] + profileX[s] * halfWidths[r]) * mirror;
                    float localY = yShifts[r] + profileY[s] * halfThicks[r];

                    // Slight extra thumb-pad fullness on the palmar-medial corner of the middle ring.
                    if (r == 2 && (s == 4 || s == 5))
                    {
                        localX += -0.005f * mirror;
                        localY -= 0.004f;
                    }

                    // Slight knuckle crest arch on the dorsal edge.
                    if (r == 4 && (s == 1 || s == 2 || s == 3))
                    {
                        localY += 0.0025f;
                    }

                    vertices.Add(new Vector3(localX, localY, zVals[r]));
                    uvs.Add(new Vector2(u, v));
                }
            }

            // Connect rings.
            for (int r = 0; r < zVals.Length - 1; r++)
            {
                int rowA = r * ringVerts;
                int rowB = (r + 1) * ringVerts;
                for (int s = 0; s < ringVerts; s++)
                {
                    int next = (s + 1) % ringVerts;
                    AddTriangle(triangles, rowA + s, rowA + next, rowB + s, isLeft);
                    AddTriangle(triangles, rowA + next, rowB + next, rowB + s, isLeft);
                }
            }

            // Wrist cap (-Z).
            int wristCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, zVals[0]));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < ringVerts; s++)
            {
                int next = (s + 1) % ringVerts;
                AddTriangle(triangles, wristCenter, next, s, isLeft);
            }

            // Knuckle cap (+Z).
            int lastRow = (zVals.Length - 1) * ringVerts;
            int knuckleCenter = vertices.Count;
            vertices.Add(new Vector3(0f, yShifts[zVals.Length - 1], zVals[zVals.Length - 1] + 0.003f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < ringVerts; s++)
            {
                int next = (s + 1) % ringVerts;
                AddTriangle(triangles, knuckleCenter, lastRow + s, lastRow + next, isLeft);
            }

            var mesh = new Mesh { name = isLeft ? "ProceduralPalm_L" : "ProceduralPalm_R" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a tapered 6-sided low-poly finger phalanx segment along +Z (0 to length)
        /// with a closed base and optional rounded fingertip cap.
        /// </summary>
        public static Mesh BuildFingerSegmentMesh(
            float length,
            float baseRadius,
            float tipRadius,
            bool roundedTip,
            int radialSegments = 6)
        {
            radialSegments = Mathf.Max(5, radialSegments);

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            float[] zs = roundedTip
                ? new[] { 0f, length * 0.72f, length * 0.94f }
                : new[] { 0f, length * 0.5f, length };
            float[] rs = roundedTip
                ? new[] { baseRadius, Mathf.Lerp(baseRadius, tipRadius, 0.85f), tipRadius * 0.62f }
                : new[] { baseRadius, Mathf.Lerp(baseRadius, tipRadius, 0.45f), tipRadius };

            for (int r = 0; r < zs.Length; r++)
            {
                float v = (float)r / (zs.Length - 1);
                for (int s = 0; s < radialSegments; s++)
                {
                    float u = (float)s / radialSegments;
                    float theta = u * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(theta) * rs[r], Mathf.Sin(theta) * rs[r] * 0.90f, zs[r]));
                    uvs.Add(new Vector2(u, v));
                }
            }

            for (int r = 0; r < zs.Length - 1; r++)
            {
                int rowA = r * radialSegments;
                int rowB = (r + 1) * radialSegments;
                for (int s = 0; s < radialSegments; s++)
                {
                    int next = (s + 1) % radialSegments;
                    triangles.Add(rowA + s);
                    triangles.Add(rowA + next);
                    triangles.Add(rowB + s);

                    triangles.Add(rowA + next);
                    triangles.Add(rowB + next);
                    triangles.Add(rowB + s);
                }
            }

            // Base cap (-Z)
            int baseCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, -baseRadius * 0.25f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < radialSegments; s++)
            {
                int next = (s + 1) % radialSegments;
                triangles.Add(baseCenter);
                triangles.Add(next);
                triangles.Add(s);
            }

            // Tip cap (+Z)
            int tipRow = (zs.Length - 1) * radialSegments;
            int tipCenter = vertices.Count;
            vertices.Add(new Vector3(0f, 0f, roundedTip ? length : length + tipRadius * 0.22f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < radialSegments; s++)
            {
                int next = (s + 1) % radialSegments;
                triangles.Add(tipCenter);
                triangles.Add(tipRow + s);
                triangles.Add(tipRow + next);
            }

            var mesh = new Mesh { name = roundedTip ? "ProceduralFingerDistal" : "ProceduralFingerProximal" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddTriangle(List<int> triangles, int i0, int i1, int i2, bool flipWinding)
        {
            triangles.Add(i0);
            if (flipWinding)
            {
                triangles.Add(i2);
                triangles.Add(i1);
            }
            else
            {
                triangles.Add(i1);
                triangles.Add(i2);
            }
        }
    }
}
