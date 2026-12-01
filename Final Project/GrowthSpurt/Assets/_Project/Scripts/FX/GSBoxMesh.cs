using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Box meshes whose UVs come from WORLD positions (tile = <c>tileSize</c> metres per texture repeat), so paneled
    /// textures keep their size on any box and line up across neighbouring boxes instead of stretching like the
    /// built-in cube's 0..1 UVs. Same shape as the built-in cube (unit size, centred), so it drops onto a scaled
    /// cube transform. Each face is projected on its dominant world axis (a cheap baked "triplanar").
    /// </summary>
    public static class GSBoxMesh
    {
        private static readonly Vector3[] FaceNormals =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back,
        };

        /// <summary>A world-UV cube mesh for the box at <paramref name="t"/> (its current position, rotation and scale).</summary>
        public static Mesh World(Transform t, float tileSize)
        {
            string key = KeyFor(t, tileSize);
            if (t.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null && mf.sharedMesh.name == key) return mf.sharedMesh;
            return Build(t.localToWorldMatrix, tileSize, key);
        }

        public static string KeyFor(Transform t, float tileSize)
        {
            Vector3 p = t.position, s = t.lossyScale, r = t.eulerAngles;
            return $"GSBox_{p.x:0.##}_{p.y:0.##}_{p.z:0.##}_{s.x:0.##}_{s.y:0.##}_{s.z:0.##}_{r.y:0}_{tileSize:0.##}";
        }

        public static Mesh Build(Matrix4x4 localToWorld, float tileSize, string name)
        {
            var verts = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector2[24];
            var tris = new int[36];
            float inv = 1f / Mathf.Max(0.01f, tileSize);
            int v = 0, ti = 0;
            foreach (var n in FaceNormals)
            {
                // two axes spanning the face
                Vector3 a = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 b = Vector3.Cross(n, a);
                Vector3 c = n * 0.5f;
                Vector3[] corners =
                {
                    c - a * 0.5f - b * 0.5f, c + a * 0.5f - b * 0.5f, c + a * 0.5f + b * 0.5f, c - a * 0.5f + b * 0.5f,
                };
                Vector3 worldN = localToWorld.MultiplyVector(n).normalized;
                for (int i = 0; i < 4; i++)
                {
                    verts[v + i] = corners[i];
                    normals[v + i] = n;
                    Vector3 w = localToWorld.MultiplyPoint3x4(corners[i]);
                    uvs[v + i] = Project(w, worldN) * inv;
                }
                // Seen from outside (looking along -n) a is "up" and b is "right", so 0 -> 1 -> 2 is clockwise: front face.
                tris[ti++] = v; tris[ti++] = v + 1; tris[ti++] = v + 2;
                tris[ti++] = v; tris[ti++] = v + 2; tris[ti++] = v + 3;
                v += 4;
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Pick the world plane the face mostly lies in; u runs along the horizontal axis, v up (or along z on floors).
        private static Vector2 Project(Vector3 w, Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ay >= ax && ay >= az) return new Vector2(w.x, w.z);
            if (ax >= az) return new Vector2(w.z * Mathf.Sign(n.x), w.y);
            return new Vector2(-w.x * Mathf.Sign(n.z), w.y);
        }
    }
}
