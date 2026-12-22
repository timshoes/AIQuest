using System.Collections.Generic;
using UnityEngine;

namespace Ri.AIQuest.Hands
{
    /// <summary>
    /// Builds the player's gloves in code: one smooth skin wrapped round the bones of
    /// <see cref="HandLayout"/>, with a cuff, a knuckle guard as a second part, and weights so the
    /// fingers bend. AIQuest > Setup All saves the result as a mesh asset, so it costs nothing at play time.
    /// </summary>
    public static class GloveMesh
    {
        struct Rod { public Vector3 A, B; public float Ra, Rb; }

        const float Cell = 0.0034f;
        static Rod R(Vector3 a, Vector3 b, float ra, float rb) => new Rod { A = a, B = b, Ra = ra, Rb = rb };

        static float Distance(in Rod r, Vector3 p)
        {
            Vector3 ab = r.B - r.A;
            float t = Mathf.Clamp01(Vector3.Dot(p - r.A, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
            return (p - r.A - ab * t).magnitude - (r.Ra + (r.Rb - r.Ra) * t);
        }

        static float Blend(float a, float b, float k)
        {
            float h = Mathf.Max(0f, k - Mathf.Abs(a - b)) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        class Shape
        {
            public Rod[] Palm;
            public Rod[][] Finger;
            public float At(Vector3 p)
            {
                float palm = 1f;
                foreach (var r in Palm) palm = Blend(palm, Distance(r, p), 0.012f);
                if (Finger == null) return palm;
                float all = palm;
                foreach (var f in Finger)
                {
                    float d = 1f;
                    foreach (var r in f) d = Blend(d, Distance(r, p), 0.002f);
                    all = Mathf.Min(all, Blend(d, palm, 0.009f));   // fingers melt into the palm but not into each other
                }
                return all;
            }
            public Vector3 Normal(Vector3 p)
            {
                const float e = 0.0012f;
                return new Vector3(At(p + Vector3.right * e) - At(p - Vector3.right * e), At(p + Vector3.up * e) - At(p - Vector3.up * e),
                                   At(p + Vector3.forward * e) - At(p - Vector3.forward * e)).normalized;
            }
        }

        public static Mesh Build(bool left)
        {
            // Bones, hand flat.
            var bind = new Matrix4x4[HandLayout.Bones];
            var starts = new Vector3[HandLayout.Bones];
            var ends = new Vector3[HandLayout.Bones];
            bind[0] = Matrix4x4.identity;
            starts[0] = new Vector3(0f, 0f, -0.02f);
            ends[0] = new Vector3(0f, 0f, 0.075f);
            for (int f = 0; f < HandLayout.Fingers; f++)
            {
                var m = Matrix4x4.identity;
                for (int j = 0; j < 3; j++)
                {
                    HandLayout.Rest(f, j, left, out var pos, out var rot);
                    m = m * Matrix4x4.TRS(pos, rot, Vector3.one);
                    int b = HandLayout.Bone(f, j);
                    bind[b] = m;
                    starts[b] = m.MultiplyPoint3x4(Vector3.zero);
                    ends[b] = m.MultiplyPoint3x4(Vector3.forward * HandLayout.Length(f, j));
                }
            }

            float s = left ? -1f : 1f;
            Vector3 P(float x, float y, float z) => new Vector3(s * x, y, z);
            var palm = new List<Rod>
            {
                R(P(-0.013f, 0f, -0.05f), P(-0.012f, 0f, 0.01f), 0.0215f, 0.0185f),       // wrist, wider than deep
                R(P(0.013f, 0f, -0.05f), P(0.013f, 0f, 0.01f), 0.0215f, 0.0185f),
                R(P(-0.014f, 0f, -0.052f), P(-0.014f, 0f, -0.03f), 0.0245f, 0.0245f),     // the cuff's rolled edge
                R(P(0.014f, 0f, -0.052f), P(0.014f, 0f, -0.03f), 0.0245f, 0.0245f),
                R(P(-0.012f, -0.012f, 0.028f), P(-0.034f, -0.014f, 0.058f), 0.0165f, 0.0135f),   // ball of the thumb
                R(P(0.022f, -0.009f, 0.02f), P(0.029f, -0.009f, 0.06f), 0.0145f, 0.0125f),       // heel of the hand
            };
            for (int f = 1; f < HandLayout.Fingers; f++)
                palm.Add(R(P(-0.016f + 0.011f * (f - 1), 0f, 0.012f), starts[HandLayout.Bone(f, 0)], 0.0165f, HandLayout.Radius(f, 0) + 0.0015f));
            var fingers = new Rod[HandLayout.Fingers][];
            for (int f = 0; f < HandLayout.Fingers; f++)
            {
                fingers[f] = new Rod[3];
                for (int j = 0; j < 3; j++)
                {
                    int b = HandLayout.Bone(f, j);
                    // The last bone's round end is the fingertip, so it stops a radius short.
                    Vector3 end = j < 2 ? ends[b] : ends[b] - (ends[b] - starts[b]).normalized * (HandLayout.Radius(f, 3) * 0.8f);
                    fingers[f][j] = R(starts[b], end, HandLayout.Radius(f, j), HandLayout.Radius(f, j + 1));
                }
            }
            var skin = new Shape { Palm = palm.ToArray(), Finger = fingers };
            // The guard: a ridge over the four knuckles and a pad on the back of the hand.
            var guard = new List<Rod>();
            for (int f = 1; f < 4; f++)
                guard.Add(R(starts[HandLayout.Bone(f, 0)] + P(0f, 0.0085f, -0.009f), starts[HandLayout.Bone(f + 1, 0)] + P(0f, 0.0085f, -0.009f), 0.0068f, 0.0068f));
            guard.Add(R(P(-0.012f, 0.0145f, 0.035f), P(-0.014f, 0.0125f, 0.066f), 0.0065f, 0.006f));
            guard.Add(R(P(0.012f, 0.0145f, 0.035f), P(0.013f, 0.0125f, 0.066f), 0.0065f, 0.006f));

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var soft = Wrap(skin, new Vector3(-0.10f, -0.05f, -0.085f), new Vector3(0.10f, 0.05f, 0.20f), verts, normals);
            int guardFrom = verts.Count;
            var hard = Wrap(new Shape { Palm = guard.ToArray() }, new Vector3(-0.06f, -0.01f, 0.02f), new Vector3(0.06f, 0.035f, 0.11f), verts, normals);

            var mesh = new Mesh { name = left ? "Left Glove" : "Right Glove" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(soft, 0);
            mesh.SetTriangles(hard, 1);
            var weights = Weights(verts, starts, ends);
            // The guard is stiff: it stays with the back of the hand.
            for (int v = guardFrom; v < weights.Length; v++) weights[v] = new BoneWeight { weight0 = 1f };
            mesh.boneWeights = weights;
            var inverse = new Matrix4x4[bind.Length];
            for (int i = 0; i < bind.Length; i++) inverse[i] = bind[i].inverse;
            mesh.bindposes = inverse;
            mesh.RecalculateBounds();
            return mesh;
        }

        static BoneWeight[] Weights(List<Vector3> verts, Vector3[] starts, Vector3[] ends)
        {
            var weights = new BoneWeight[verts.Count];
            var d = new float[HandLayout.Bones];
            for (int v = 0; v < verts.Count; v++)
            {
                int near = 0;
                for (int b = 0; b < d.Length; b++)
                {
                    float r = b == 0 ? 0.022f : HandLayout.Radius((b - 1) / 3, (b - 1) % 3);
                    d[b] = Distance(R(starts[b], ends[b], r, r), verts[v]);
                    if (d[b] < d[near]) near = b;
                }
                // Only the finger this point is on, and the palm: a finger never drags its neighbour.
                int finger = near == 0 ? -1 : (near - 1) / 3;
                if (finger < 0)
                    for (int b = 1; b < d.Length; b++)
                        if (finger < 0 || d[b] < d[HandLayout.Bone(finger, 0)]) { if ((b - 1) % 3 == 0) finger = (b - 1) / 3; }
                float W(int b) { float x = (d[b] - d[near]) / 0.006f; return Mathf.Exp(-x * x); }
                int b0 = HandLayout.Bone(finger, 0);
                float w0 = W(0), w1 = W(b0), w2 = W(b0 + 1), w3 = W(b0 + 2), sum = w0 + w1 + w2 + w3;
                weights[v] = new BoneWeight
                {
                    boneIndex0 = 0, boneIndex1 = b0, boneIndex2 = b0 + 1, boneIndex3 = b0 + 2,
                    weight0 = w0 / sum, weight1 = w1 / sum, weight2 = w2 / sum, weight3 = w3 / sum,
                };
            }
            return weights;
        }

        /// <summary>
        /// Wraps a surface round the shape (surface nets): one point in every small cell the surface runs
        /// through, joined to the points in the cells beside it.
        /// </summary>
        static List<int> Wrap(Shape shape, Vector3 min, Vector3 max, List<Vector3> verts, List<Vector3> normals)
        {
            int nx = Mathf.CeilToInt((max.x - min.x) / Cell) + 1, ny = Mathf.CeilToInt((max.y - min.y) / Cell) + 1, nz = Mathf.CeilToInt((max.z - min.z) / Cell) + 1;
            var value = new float[nx * ny * nz];
            // Far from the surface, its distance says how many cells can be skipped along the row.
            for (int z = 0; z < nz; z++)
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx;)
                    {
                        float d = shape.At(min + new Vector3(x, y, z) * Cell);
                        int run = Mathf.Max(1, (int)(Mathf.Abs(d) / Cell * 0.7f));
                        for (int k = 0; k < run && x < nx; k++, x++) value[(z * ny + y) * nx + x] = d;
                    }

            var cell = new int[nx * ny * nz];
            var tris = new List<int>();
            for (int z = 0; z < nz - 1; z++)
                for (int y = 0; y < ny - 1; y++)
                    for (int x = 0; x < nx - 1; x++)
                    {
                        int at = (z * ny + y) * nx + x;
                        cell[at] = -1;
                        Vector3 sum = Vector3.zero;
                        int crossings = 0;
                        for (int c = 0; c < 8; c++)
                            for (int axis = 0; axis < 3; axis++)
                            {
                                if ((c >> axis & 1) != 0) continue;
                                int o = c | 1 << axis;
                                float a = value[at + Corner(c, nx, ny)], b = value[at + Corner(o, nx, ny)];
                                if (a < 0f == b < 0f) continue;
                                sum += Vector3.Lerp(Offset(c), Offset(o), a / (a - b));
                                crossings++;
                            }
                        if (crossings == 0) continue;
                        Vector3 p = min + (new Vector3(x, y, z) + sum / crossings) * Cell;
                        Vector3 n = shape.Normal(p);
                        p -= n * shape.At(p);                       // exactly onto the surface
                        cell[at] = verts.Count;
                        verts.Add(p);
                        normals.Add(n);
                    }

            for (int z = 1; z < nz - 1; z++)
                for (int y = 1; y < ny - 1; y++)
                    for (int x = 1; x < nx - 1; x++)
                    {
                        int at = (z * ny + y) * nx + x;
                        bool inside = value[at] < 0f;
                        int dx = 1, dy = nx, dz = nx * ny;
                        if (inside != value[at + dx] < 0f) Quad(tris, verts, normals, cell[at], cell[at - dy], cell[at - dy - dz], cell[at - dz]);
                        if (inside != value[at + dy] < 0f) Quad(tris, verts, normals, cell[at], cell[at - dz], cell[at - dz - dx], cell[at - dx]);
                        if (inside != value[at + dz] < 0f) Quad(tris, verts, normals, cell[at], cell[at - dx], cell[at - dx - dy], cell[at - dy]);
                    }
            return tris;
        }

        static int Corner(int c, int nx, int ny) => (c & 1) + (c >> 1 & 1) * nx + (c >> 2 & 1) * nx * ny;
        static Vector3 Offset(int c) => new Vector3(c & 1, c >> 1 & 1, c >> 2 & 1);

        static void Quad(List<int> tris, List<Vector3> verts, List<Vector3> normals, int a, int b, int c, int d)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0) return;
            // Unity shows the side from which the corners run clockwise: its normal is cross(b - a, c - a).
            bool right = Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), normals[a] + normals[c]) > 0f;
            if (right) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
            else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c); }
        }
    }
}
