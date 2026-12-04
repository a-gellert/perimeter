using UnityEngine;
using UnityEngine.Rendering;

namespace Perimeter.Environment
{
    /// <summary>
    /// Tiny runtime effects shared by harvesting, fishing and projectiles.
    /// Everything is procedural so it needs no extra prefabs or art assets.
    /// </summary>
    public static class RuntimeFX
    {
        private static Material chipMaterial;
        private static Material barkMaterial;
        private static Material waterMaterial;
        private static Material leafMaterial;

        public static void SpawnWoodChips(Vector3 point, Vector3 normal, int count = 10, float scale = 1.0f)
        {
            // Runtime-only effect. Skipping in edit mode prevents test/bake
            // debris from being serialized into the scene.
            if (!Application.isPlaying) return;

            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            normal.Normalize();

            int amount = Mathf.Clamp(count, 4, 22);
            for (int i = 0; i < amount; i++)
            {
                GameObject chip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chip.name = "WoodChip";
                chip.hideFlags = HideFlags.DontSave;
                Collider collider = chip.GetComponent<Collider>();
                if (collider != null) Object.Destroy(collider);

                chip.transform.position = point + Random.insideUnitSphere * 0.08f;
                chip.transform.rotation = Random.rotation;
                float size = Random.Range(0.025f, 0.07f) * scale;
                chip.transform.localScale = new Vector3(size, size * Random.Range(0.35f, 0.8f), size * Random.Range(0.8f, 1.8f));

                MeshRenderer renderer = chip.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = ChipMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                Rigidbody body = chip.AddComponent<Rigidbody>();
                body.mass = 0.035f;
                body.useGravity = true;
                body.interpolation = RigidbodyInterpolation.None;
                body.linearVelocity = normal * Random.Range(1.2f, 2.8f)
                                       + Random.onUnitSphere * Random.Range(0.6f, 1.6f)
                                       + Vector3.up * Random.Range(0.5f, 1.6f);
                body.angularVelocity = Random.onUnitSphere * Random.Range(6f, 16f);
                body.linearDamping = 0.15f;
                body.angularDamping = 0.1f;

                Object.Destroy(chip, Random.Range(1.1f, 2.1f));
            }
        }

        public static void SpawnLeafBurst(Vector3 point, Color tint, int count = 16)
        {
            if (!Application.isPlaying) return;

            for (int i = 0; i < count; i++)
            {
                GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leaf.name = "NeedleFragment";
                leaf.hideFlags = HideFlags.DontSave;
                Collider collider = leaf.GetComponent<Collider>();
                if (collider != null) Object.Destroy(collider);

                leaf.transform.position = point + Random.insideUnitSphere * 0.9f;
                leaf.transform.rotation = Random.rotation;
                leaf.transform.localScale = new Vector3(0.05f, 0.008f, 0.14f);

                MeshRenderer renderer = leaf.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = LeafMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                Rigidbody body = leaf.AddComponent<Rigidbody>();
                body.mass = 0.01f;
                body.useGravity = true;
                body.linearVelocity = Random.onUnitSphere * Random.Range(0.3f, 1.1f) + Vector3.up * Random.Range(0.2f, 1.2f);
                body.angularVelocity = Random.onUnitSphere * Random.Range(1f, 4f);
                body.linearDamping = 1.2f;
                Object.Destroy(leaf, Random.Range(2.0f, 4.0f));
            }
        }

        public static void SpawnSplash(Vector3 point, float scale = 1.0f)
        {
            if (!Application.isPlaying) return;

            int count = Mathf.RoundToInt(10 + 8 * Mathf.Clamp(scale, 0.3f, 2f));
            for (int i = 0; i < count; i++)
            {
                GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                drop.name = "WaterDrop";
                drop.hideFlags = HideFlags.DontSave;
                Collider collider = drop.GetComponent<Collider>();
                if (collider != null) Object.Destroy(collider);

                drop.transform.position = point + Random.insideUnitSphere * 0.05f;
                drop.transform.localScale = Vector3.one * Random.Range(0.02f, 0.055f) * Mathf.Clamp(scale, 0.5f, 1.6f);

                MeshRenderer renderer = drop.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = WaterMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }

                Rigidbody body = drop.AddComponent<Rigidbody>();
                body.mass = 0.01f;
                body.useGravity = true;
                body.linearVelocity = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(1.6f, 3.6f), Random.Range(-1.2f, 1.2f)) * scale;
                body.angularVelocity = Random.onUnitSphere * 4f;
                Object.Destroy(drop, Random.Range(0.7f, 1.2f));
            }
        }

        public static void SpawnWaterRipple(Vector3 point, float radius)
        {
            WaterRippleFx.Spawn(point, radius, new Color(0.72f, 0.88f, 0.94f));
        }

        public static void SpawnWaterRipple(Vector3 point, float radius, Color color)
        {
            WaterRippleFx.Spawn(point, radius, color);
        }

        public static void SpawnCatchFish(Vector3 point, Color tint, float size)
        {
            CatchFishVisual.Spawn(point, tint, size);
        }

        public static GameObject CreateStump(Vector3 basePosition, Quaternion rotation, float radius, float height)
        {
            // Runtime-only prop; edit-mode tests must not serialize stumps.
            if (!Application.isPlaying) return null;

            GameObject stump = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stump.name = "TreeStump";
            stump.hideFlags = HideFlags.DontSave;
            stump.transform.position = basePosition + Vector3.up * (height * 0.5f);
            stump.transform.rotation = rotation;
            stump.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);

            MeshRenderer renderer = stump.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = BarkMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }

            return stump;
        }

        private static Material ChipMaterial
        {
            get
            {
                if (chipMaterial == null)
                {
                    chipMaterial = MakeMaterial("RuntimeWoodChips", new Color(0.44f, 0.28f, 0.14f), 0.05f);
                }
                return chipMaterial;
            }
        }

        private static Material BarkMaterial
        {
            get
            {
                if (barkMaterial == null)
                {
                    barkMaterial = MakeMaterial("RuntimeBark", new Color(0.25f, 0.16f, 0.09f), 0.03f);
                }
                return barkMaterial;
            }
        }

        private static Material WaterMaterial
        {
            get
            {
                if (waterMaterial == null)
                {
                    waterMaterial = MakeMaterial("RuntimeSplash", new Color(0.70f, 0.86f, 0.92f), 0.75f);
                }
                return waterMaterial;
            }
        }

        private static Material LeafMaterial
        {
            get
            {
                if (leafMaterial == null)
                {
                    leafMaterial = MakeMaterial("RuntimeNeedles", new Color(0.22f, 0.36f, 0.16f), 0.05f);
                }
                return leafMaterial;
            }
        }

        private static Material MakeMaterial(string name, Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }
    }

    /// <summary>
    /// Cheap expanding water ring used for fishing nibbles, bites and splashes.
    /// One mesh renderer per ripple, one shared mesh and material; colour fades
    /// through a MaterialPropertyBlock so no per-ripple material is allocated.
    /// </summary>
    public class WaterRippleFx : MonoBehaviour
    {
        private const float Lifetime = 0.95f;
        private const int Segments = 32;

        private static Mesh ringMesh;
        private static Material ringMaterial;

        private float age;
        private float startRadius;
        private float endRadius;
        private Color tint;
        private MaterialPropertyBlock block;
        private Renderer ringRenderer;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public static void Spawn(Vector3 position, float radius, Color color)
        {
            if (!Application.isPlaying) return;

            GameObject go = new GameObject("WaterRipple");
            go.hideFlags = HideFlags.DontSave;
            go.transform.position = position + Vector3.up * 0.012f;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = GetRingMesh();

            var meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = GetRingMaterial();
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.sortingOrder = 1;

            WaterRippleFx ripple = go.AddComponent<WaterRippleFx>();
            ripple.startRadius = Mathf.Max(0.08f, radius * 0.45f);
            ripple.endRadius = Mathf.Max(0.2f, radius);
            ripple.tint = color;
            ripple.ringRenderer = meshRenderer;
            ripple.block = new MaterialPropertyBlock();
            ripple.Apply(0f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / Lifetime);
            Apply(t);

            if (t >= 1f) Destroy(gameObject);
        }

        private void Apply(float t)
        {
            float radius = Mathf.Lerp(startRadius, endRadius, Mathf.SmoothStep(0f, 1f, t));
            transform.localScale = new Vector3(radius, radius, radius);

            float alpha = (1f - t) * 0.55f;
            Color color = new Color(tint.r, tint.g, tint.b, alpha);
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(ColorId, color);
            if (ringRenderer != null) ringRenderer.SetPropertyBlock(block);
        }

        private static Mesh GetRingMesh()
        {
            if (ringMesh != null) return ringMesh;

            var vertices = new Vector3[Segments * 2];
            var triangles = new int[Segments * 6];

            for (int i = 0; i < Segments; i++)
            {
                float angle = (i / (float)Segments) * Mathf.PI * 2f;
                float sin = Mathf.Sin(angle);
                float cos = Mathf.Cos(angle);

                // The transform is rotated -90 degrees on X, so the ring lies
                // flat on the water in local XY and faces upward.
                vertices[i * 2] = new Vector3(cos * 0.55f, sin * 0.55f, 0f);
                vertices[i * 2 + 1] = new Vector3(cos, sin, 0f);
            }

            for (int i = 0; i < Segments; i++)
            {
                int next = (i + 1) % Segments;
                int v0 = i * 2;
                int v1 = i * 2 + 1;
                int v2 = next * 2;
                int v3 = next * 2 + 1;

                int t = i * 6;
                triangles[t] = v0;
                triangles[t + 1] = v1;
                triangles[t + 2] = v2;
                triangles[t + 3] = v1;
                triangles[t + 4] = v3;
                triangles[t + 5] = v2;
            }

            ringMesh = new Mesh { name = "RuntimeWaterRipple" };
            ringMesh.SetVertices(vertices);
            ringMesh.SetTriangles(triangles, 0);
            ringMesh.RecalculateNormals();
            ringMesh.RecalculateBounds();
            ringMesh.hideFlags = HideFlags.DontSave;
            return ringMesh;
        }

        private static Material GetRingMaterial()
        {
            if (ringMaterial != null) return ringMaterial;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Standard");

            ringMaterial = new Material(shader) { name = "RuntimeWaterRippleMat" };
            ringMaterial.hideFlags = HideFlags.DontSave;
            ringMaterial.renderQueue = 3000;
            ringMaterial.SetColor(ColorId, new Color(0.75f, 0.9f, 0.95f, 0.55f));
            return ringMaterial;
        }
    }

    /// <summary>
    /// Cheap fish body that leaps out of the water when the catch is landed.
    /// Uses one primitive and a shared material with per-instance tint.
    /// </summary>
    public class CatchFishVisual : MonoBehaviour
    {
        private static Material bodyMaterial;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Vector3 velocity;
        private Vector3 initialScale;
        private float age;
        private float lifetime = 1.55f;
        private float spinSpeed;

        public static void Spawn(Vector3 point, Color tint, float size)
        {
            if (!Application.isPlaying) return;

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "CaughtFish";
            go.hideFlags = HideFlags.DontSave;

            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }

            go.transform.position = point + Vector3.up * 0.08f;
            go.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = new Vector3(0.09f, 0.30f, 0.065f) * size;

            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetBodyMaterial();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                Color lightTint = Color.Lerp(tint, Color.white, 0.35f);
                lightTint.a = 1f;
                var propertyBlock = new MaterialPropertyBlock();
                propertyBlock.SetColor(BaseColorId, lightTint);
                propertyBlock.SetColor(ColorId, lightTint);
                renderer.SetPropertyBlock(propertyBlock);
            }

            CatchFishVisual visual = go.AddComponent<CatchFishVisual>();
            visual.initialScale = go.transform.localScale;
            visual.velocity = Vector3.up * Random.Range(3.2f, 4.6f) + Random.insideUnitSphere * 0.9f;
            visual.spinSpeed = Random.Range(360f, 760f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;

            velocity.y -= 13.5f * dt;
            transform.position += velocity * dt;
            transform.Rotate(Vector3.right, spinSpeed * dt, Space.World);
            transform.Rotate(Vector3.up, spinSpeed * 0.35f * dt, Space.World);

            if (age > lifetime - 0.35f)
            {
                float t = Mathf.Clamp01((lifetime - age) / 0.35f);
                transform.localScale = initialScale * t;
            }

            if (age >= lifetime) Destroy(gameObject);
        }

        private static Material GetBodyMaterial()
        {
            if (bodyMaterial != null) return bodyMaterial;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            bodyMaterial = new Material(shader) { name = "RuntimeCaughtFish" };
            bodyMaterial.hideFlags = HideFlags.DontSave;
            bodyMaterial.SetFloat("_Smoothness", 0.7f);
            bodyMaterial.SetFloat("_Metallic", 0.15f);
            return bodyMaterial;
        }
    }
}
