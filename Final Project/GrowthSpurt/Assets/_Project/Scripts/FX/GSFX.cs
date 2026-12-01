using UnityEngine;

namespace GrowthSpurt
{
    /// <summary>
    /// Shared particle bursts (made at runtime, one system per kind, world space, so any number of bursts can
    /// overlap): sparks/shards that fall, glows that float, rings that spread along the floor, and confetti.
    /// </summary>
    public static class GSFX
    {
        private static ParticleSystem _falling, _floating;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _falling = null;
            _floating = null;
        }

        private static ParticleSystem Falling => _falling != null ? _falling : _falling = Make("GS_FX_Falling", 1.2f, 600);
        private static ParticleSystem Floating => _floating != null ? _floating : _floating = Make("GS_FX_Floating", -0.05f, 600);

        private static ParticleSystem Make(string name, float gravity, int max)
        {
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; // stays "playing" (emission is off; particles only come from Emit calls)
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = max;
            main.startLifetime = 1f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            var assets = GSAssets.Instance;
            if (assets != null && assets.particleMaterial != null) r.sharedMaterial = assets.particleMaterial;
            ps.Play();
            return ps;
        }

        private static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, Color color, float size, float life)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startColor = color,
                startSize = size,
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                applyShapeToPosition = false,
            };
            ps.Emit(p, 1);
        }

        /// <summary>Bits flying out of a point (glass shards, sparks, chips).</summary>
        public static void Burst(Vector3 center, Color color, int count, float speed, float size, Vector3 bias = default, float radius = 0.3f)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                Emit(Falling, center + dir * radius, dir * speed * Random.Range(0.4f, 1f) + bias, color,
                     size * Random.Range(0.6f, 1.3f), Random.Range(0.6f, 1.2f));
            }
        }

        /// <summary>Soft glowing motes rising from an area (size change, checkpoint).</summary>
        public static void Glow(Vector3 center, Color color, int count, float radius, float rise, float size)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 c = Random.insideUnitCircle * radius;
                Vector3 pos = center + new Vector3(c.x, Random.Range(0f, radius), c.y);
                Vector3 vel = new Vector3(c.x, 0f, c.y) * 0.8f + Vector3.up * rise * Random.Range(0.5f, 1f);
                Emit(Floating, pos, vel, color, size * Random.Range(0.6f, 1.2f), Random.Range(0.5f, 1f));
            }
        }

        /// <summary>A ring of dust spreading along the floor (heavy landings).</summary>
        public static void Ring(Vector3 center, Color color, int count, float speed, float size)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value * 0.5f) / count * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Emit(Floating, center + dir * 0.4f + Vector3.up * 0.1f, dir * speed * Random.Range(0.7f, 1.1f) + Vector3.up * Random.Range(0.2f, 1f),
                     color, size * Random.Range(0.7f, 1.3f), Random.Range(0.5f, 0.9f));
            }
        }

        /// <summary>Colourful confetti popping up around a point (victory).</summary>
        public static void Confetti(Vector3 center, int count, float spread)
        {
            if (!Application.isPlaying) return;
            Color[] palette = { new Color(1f, 0.85f, 0.2f), new Color(0.36f, 0.86f, 0.62f), new Color(0.3f, 0.8f, 1f), new Color(1f, 0.4f, 0.5f), Color.white };
            for (int i = 0; i < count; i++)
            {
                Vector2 c = Random.insideUnitCircle * spread;
                Vector3 vel = new Vector3(c.x, Random.Range(5f, 10f), c.y);
                Emit(Falling, center + Vector3.up * 0.5f, vel, palette[i % palette.Length], Random.Range(0.08f, 0.16f), Random.Range(1.6f, 2.6f));
            }
        }
    }
}
