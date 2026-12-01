using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>Anything a checkpoint respawn must put back the way it started (so puzzles can't soft-lock).</summary>
    public interface IResettable
    {
        void ResetState();
    }

    /// <summary>The one weight rule for plates and glass: player Weight is 1/2/3; rigidbodies map mass to 1/2/3.</summary>
    public static class GSWeight
    {
        public const float LightMaxKg = 15f;
        public const float MediumMaxKg = 30f;

        public static int FromMass(float kg) => kg <= LightMaxKg ? 1 : kg <= MediumMaxKg ? 2 : 3;

        public static string Describe(int weight) => weight >= 3 ? "BIG" : weight == 2 ? "NORMAL+" : "ANY";
    }

    /// <summary>
    /// Box-volume tests in a transform's local space (rotation only; volumes are never scaled).
    /// Interactables poll the player's position every frame instead of using trigger callbacks: OnTriggerExit
    /// isn't sent reliably when the player is teleported by a respawn.
    /// </summary>
    public static class GSVolume
    {
        public static Vector3 ToLocal(Transform t, Vector3 world) => Quaternion.Inverse(t.rotation) * (world - t.position);

        public static bool Contains(Transform t, Vector3 center, Vector3 size, Vector3 world, float margin = 0f)
        {
            Vector3 p = ToLocal(t, world) - center;
            return Mathf.Abs(p.x) <= size.x * 0.5f + margin &&
                   Mathf.Abs(p.y) <= size.y * 0.5f + margin &&
                   Mathf.Abs(p.z) <= size.z * 0.5f + margin;
        }

        /// <summary>Middle of the player's capsule in world space.</summary>
        public static Vector3 PlayerCenter(SizeShifter p) => p.transform.position + Vector3.up * (p.Height * 0.5f);

        public static void DrawBox(Transform t, Vector3 center, Vector3 size, Color color)
        {
            Gizmos.matrix = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            Gizmos.color = color;
            Gizmos.DrawWireCube(center, size);
            color.a *= 0.12f;
            Gizmos.color = color;
            Gizmos.DrawCube(center, size);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }

    /// <summary>Per-renderer colour changes without creating material instances.</summary>
    public static class GSTint
    {
        private static MaterialPropertyBlock _block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        public static void Set(Renderer r, Color color, float glow = 0f)
        {
            if (r == null) return;
            _block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, color);
            _block.SetColor(EmissionColor, color * glow);
            r.SetPropertyBlock(_block);
        }
    }

    /// <summary>Breakable pieces: small rigidbodies that fly apart, never collide with the player, and clean up after themselves.</summary>
    public static class GSDebris
    {
        public static void Spawn(Transform parent, Vector3 worldCenter, Quaternion rotation, Vector3 size, Material material,
                                 int countX, int countY, int countZ, Vector3 push, float lifetime)
        {
            var player = SizeShifter.Active;
            Collider playerCol = player != null ? player.Controller : null;
            int layer = LayerMask.NameToLayer("Interactable");
            Vector3 piece = new Vector3(size.x / countX, size.y / countY, size.z / countZ);
            for (int x = 0; x < countX; x++)
            for (int y = 0; y < countY; y++)
            for (int z = 0; z < countZ; z++)
            {
                Vector3 local = new Vector3(
                    -size.x * 0.5f + piece.x * (x + 0.5f),
                    -size.y * 0.5f + piece.y * (y + 0.5f),
                    -size.z * 0.5f + piece.z * (z + 0.5f));
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Debris";
                if (layer >= 0) go.layer = layer;
                go.transform.SetParent(parent, true);
                go.transform.SetPositionAndRotation(worldCenter + rotation * local, rotation * Random.rotation);
                go.transform.localScale = piece * Random.Range(0.6f, 0.9f);
                if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
                var col = go.GetComponent<Collider>();
                if (playerCol != null) Physics.IgnoreCollision(col, playerCol);
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 2f;
                rb.linearVelocity = push + Random.insideUnitSphere * 2.5f;
                rb.angularVelocity = Random.insideUnitSphere * 8f;
                Object.Destroy(go, lifetime * Random.Range(0.8f, 1.2f));
            }
        }
    }

    /// <summary>
    /// Base for interactables whose child geometry is sized from Inspector fields (door opening, plate size...).
    /// Layout() creates any missing part and positions every part; it runs from the editor builders, from
    /// OnValidate (edit a field and the geometry follows) and on Awake.
    /// </summary>
    public abstract class GSLayoutBehaviour : MonoBehaviour
    {
        public abstract void Layout();

        protected virtual void Awake() => Layout();

#if UNITY_EDITOR
        protected virtual void OnValidate()
        {
            if (Application.isPlaying) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && !UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) Layout();
            };
        }
#endif

        [ContextMenu("Apply Layout")]
        private void ApplyLayoutMenu() => Layout();

        protected Transform Part(string partName, PrimitiveType? shape, bool collider, Transform parent = null)
        {
            parent ??= transform;
            Transform t = parent.Find(partName);
            if (t != null) return t;
            GameObject go = shape.HasValue ? GameObject.CreatePrimitive(shape.Value) : new GameObject();
            go.name = partName;
            if (!collider && go.TryGetComponent(out Collider c)) DestroyImmediate(c);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>A cube part with its centre and size in this object's local space.</summary>
        protected Transform Box(string partName, Vector3 center, Vector3 size, Material material, bool collider = true, Transform parent = null)
        {
            Transform t = Part(partName, PrimitiveType.Cube, collider, parent);
            bool visible = size.x > 0.001f && size.y > 0.001f && size.z > 0.001f;
            if (t.gameObject.activeSelf != visible) t.gameObject.SetActive(visible);
            t.localPosition = center;
            t.localRotation = Quaternion.identity;
            t.localScale = visible ? size : Vector3.one * 0.01f;
            if (material != null && t.TryGetComponent(out Renderer r) && r.sharedMaterial != material) r.sharedMaterial = material;
            // Paneled wall/floor textures tile in world space instead of stretching over the scaled cube (play mode
            // only: a generated mesh can't be saved into the scene or prefab).
            if (Application.isPlaying && visible && t.TryGetComponent(out MeshFilter mf))
            {
                var assets = GSAssets.Instance;
                if (assets != null && assets.IsTiled(material)) mf.sharedMesh = GSBoxMesh.World(t, assets.tileSize);
            }
            return t;
        }

        /// <summary>A world-space TextMeshPro part.</summary>
        protected TextMeshPro Text(string partName, Vector3 localPos, Quaternion localRot, string text, float fontSize, Color color)
        {
            Transform t = transform.Find(partName);
            if (t == null)
            {
                var go = new GameObject(partName, typeof(RectTransform));
                go.transform.SetParent(transform, false);
                t = go.transform;
            }
            t.localPosition = localPos;
            t.localRotation = localRot;
            var tmp = t.GetComponent<TextMeshPro>();
            if (tmp == null) tmp = t.gameObject.AddComponent<TextMeshPro>();
            var assets = GSAssets.Instance;
            if (assets != null && assets.font != null && tmp.font != assets.font) tmp.font = assets.font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = color;
            tmp.rectTransform.sizeDelta = new Vector2(fontSize * 6f, fontSize * 1.6f);
            return tmp;
        }

        protected static Renderer RendererOf(Transform t) => t != null ? t.GetComponent<Renderer>() : null;
    }
}
