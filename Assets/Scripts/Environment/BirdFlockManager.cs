using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Perimeter.Core;

namespace Perimeter.Environment
{
    /// <summary>
    /// Ambient flocks of birds circling above the taiga. Birds are procedural
    /// low-poly meshes with flapping wings, and the flocks slowly orbit so the
    /// sky never feels static.
    /// </summary>
    public class BirdFlockManager : MonoBehaviour
    {
        [Header("Flocks")]
        [SerializeField] private int flockCount = 8;
        [SerializeField] private Vector2 birdsPerFlock = new Vector2(5, 9);
        [SerializeField] private Vector2 orbitRadius = new Vector2(35.0f, 95.0f);
        [SerializeField] private Vector2 altitudeRange = new Vector2(32.0f, 62.0f);
        [SerializeField] private float respawnDistance = 320.0f;

        private class BirdInstance
        {
            public Transform root;
            public Transform leftWing;
            public Transform rightWing;
            public Vector3 offset;
            public float phase;
            public float flapSpeed;
            public float glideTimer;
            public float bank;
        }

        private class Flock
        {
            public Vector3 home;
            public Vector3 center;
            public float radius;
            public float altitude;
            public float angle;
            public float angularSpeed;
            public float direction;
            public readonly List<BirdInstance> birds = new List<BirdInstance>();
        }

        private readonly List<Flock> flocks = new List<Flock>();
        private Transform player;
        private Transform birdsRoot;
        private float chirpT;
        private static Material birdMaterial;
        private static Mesh bodyMesh;
        private static Mesh wingMeshRight;
        private static Mesh wingMeshLeft;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            HandleSceneLoaded(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),
                UnityEngine.SceneManagement.LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene,
            UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (scene.name == "MainMenu" || string.IsNullOrEmpty(scene.name)) return;
            if (FindFirstObjectByType<BirdFlockManager>() != null) return;
            new GameObject("BirdFlockManager").AddComponent<BirdFlockManager>();
        }

        private void Start()
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            player = playerObject != null ? playerObject.transform : null;

            birdsRoot = new GameObject("Birds").transform;
            birdsRoot.SetParent(transform, false);

            BuildSharedAssets();

            for (int i = 0; i < flockCount; i++)
            {
                CreateFlock(i);
            }

            chirpT = Random.Range(4f, 9f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (player == null)
            {
                GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
                player = playerObject != null ? playerObject.transform : null;
            }

            Vector3 playerPos = player != null ? player.position : Vector3.zero;

            for (int f = 0; f < flocks.Count; f++)
            {
                Flock flock = flocks[f];
                if (HorizontalDistance(flock.home, playerPos) > respawnDistance)
                {
                    RehomeFlock(flock, playerPos);
                }

                flock.angle += flock.angularSpeed * flock.direction * dt;
                Vector3 orbit = new Vector3(Mathf.Cos(flock.angle), 0f, Mathf.Sin(flock.angle)) * flock.radius;
                Vector3 tangent = new Vector3(-Mathf.Sin(flock.angle), 0f, Mathf.Cos(flock.angle)) * flock.direction;
                Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                flock.center = flock.home + orbit + Vector3.up * (flock.altitude + Mathf.Sin(Time.time * 0.23f + f) * 2.5f);

                for (int b = 0; b < flock.birds.Count; b++)
                {
                    BirdInstance bird = flock.birds[b];
                    if (bird.root == null) continue;

                    Vector3 target = flock.center
                                     + right * bird.offset.x
                                     + tangent * bird.offset.z
                                     + Vector3.up * (bird.offset.y + Mathf.Sin(Time.time * 0.9f + bird.phase) * 0.45f);

                    Vector3 toTarget = target - bird.root.position;
                    Vector3 forward = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : tangent;
                    float speed = 5.5f + Mathf.Sin(Time.time * 0.6f + bird.phase) * 0.8f;
                    bird.root.position = Vector3.MoveTowards(bird.root.position, target, speed * dt);

                    Vector3 flatForward = forward;
                    flatForward.y *= 0.35f;
                    if (flatForward.sqrMagnitude > 0.001f)
                    {
                        Quaternion wanted = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
                        float side = Vector3.Dot(transform.right, forward) * 18f;
                        bird.bank = Mathf.Lerp(bird.bank, Mathf.Clamp(-side, -32f, 32f), dt * 2.2f);
                        wanted *= Quaternion.Euler(0f, 0f, bird.bank);
                        bird.root.rotation = Quaternion.Slerp(bird.root.rotation, wanted, dt * 3.0f);
                    }

                    UpdateWings(bird, dt);
                }
            }

            UpdateChirps(playerPos, dt);
        }

        private void UpdateWings(BirdInstance bird, float dt)
        {
            bird.glideTimer -= dt;
            if (bird.glideTimer <= 0f)
            {
                bird.glideTimer = Random.Range(1.6f, 4.5f);
            }

            bool gliding = bird.glideTimer < 1.0f;
            bird.phase += dt * (gliding ? 2.0f : bird.flapSpeed);
            float amplitude = gliding ? 7f : 32f;
            float flap = Mathf.Sin(bird.phase) * amplitude;
            float wingFold = gliding ? 14f : 0f;

            if (bird.leftWing != null) bird.leftWing.localRotation = Quaternion.Euler(0f, 0f, -flap + wingFold);
            if (bird.rightWing != null) bird.rightWing.localRotation = Quaternion.Euler(0f, 0f, flap - wingFold);
        }

        private void UpdateChirps(Vector3 playerPos, float dt)
        {
            chirpT -= dt;
            if (chirpT > 0f || flocks.Count == 0) return;
            chirpT = Random.Range(6f, 16f);

            Flock flock = flocks[Random.Range(0, flocks.Count)];
            if (flock.birds.Count == 0) return;
            BirdInstance bird = flock.birds[Random.Range(0, flock.birds.Count)];
            if (bird.root == null) return;
            if (HorizontalDistance(bird.root.position, playerPos) > 150f) return;

            AudioManager.Instance?.PlaySFX3D("bird_chirp", bird.root.position, 0.22f, 160f);
        }

        private void CreateFlock(int index)
        {
            Flock flock = new Flock();
            RehomeFlock(flock, player != null ? player.position : Vector3.zero);

            int count = Random.Range(Mathf.RoundToInt(birdsPerFlock.x), Mathf.RoundToInt(birdsPerFlock.y) + 1);
            for (int i = 0; i < count; i++)
            {
                float row = Mathf.Ceil(i * 0.5f);
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector3 offset = new Vector3(side * row * 0.95f, Random.Range(-0.6f, 0.9f), row * 0.75f);
                flock.birds.Add(CreateBird(flock, offset));
            }
            flocks.Add(flock);
        }

        private BirdInstance CreateBird(Flock flock, Vector3 offset)
        {
            GameObject root = new GameObject("Bird");
            root.transform.SetParent(birdsRoot, false);
            float scale = Random.Range(0.85f, 1.25f);
            root.transform.localScale = Vector3.one * scale;

            GameObject body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            MeshRenderer bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = BirdMaterial;
            bodyRenderer.shadowCastingMode = ShadowCastingMode.Off;
            bodyRenderer.receiveShadows = false;

            GameObject left = new GameObject("WingLeft");
            left.transform.SetParent(root.transform, false);
            left.transform.localPosition = new Vector3(-0.08f, 0.02f, 0f);
            left.AddComponent<MeshFilter>().sharedMesh = wingMeshLeft;
            MeshRenderer leftRenderer = left.AddComponent<MeshRenderer>();
            leftRenderer.sharedMaterial = BirdMaterial;
            leftRenderer.shadowCastingMode = ShadowCastingMode.Off;
            leftRenderer.receiveShadows = false;

            GameObject right = new GameObject("WingRight");
            right.transform.SetParent(root.transform, false);
            right.transform.localPosition = new Vector3(0.08f, 0.02f, 0f);
            right.AddComponent<MeshFilter>().sharedMesh = wingMeshRight;
            MeshRenderer rightRenderer = right.AddComponent<MeshRenderer>();
            rightRenderer.sharedMaterial = BirdMaterial;
            rightRenderer.shadowCastingMode = ShadowCastingMode.Off;
            rightRenderer.receiveShadows = false;

            // Start in the air immediately rather than gliding up from the ground.
            Vector3 start = flock.center + offset;
            root.transform.position = start;

            return new BirdInstance
            {
                root = root.transform,
                leftWing = left.transform,
                rightWing = right.transform,
                offset = offset,
                phase = Random.Range(0f, Mathf.PI * 2f),
                flapSpeed = Random.Range(7.0f, 10.5f),
                glideTimer = Random.Range(1.0f, 4.0f),
                bank = 0f
            };
        }

        private void RehomeFlock(Flock flock, Vector3 playerPos)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float distance = Random.Range(orbitRadius.x, orbitRadius.y);
            flock.home = playerPos + new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
            flock.radius = Random.Range(orbitRadius.x * 0.55f, orbitRadius.y * 0.9f);
            flock.altitude = Random.Range(altitudeRange.x, altitudeRange.y);
            flock.angle = Random.Range(0f, Mathf.PI * 2f);
            flock.angularSpeed = Random.Range(0.045f, 0.12f);
            flock.direction = Random.value < 0.5f ? -1f : 1f;
            flock.center = flock.home + new Vector3(Mathf.Cos(flock.angle), 0f, Mathf.Sin(flock.angle)) * flock.radius
                           + Vector3.up * flock.altitude;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Material BirdMaterial
        {
            get
            {
                if (birdMaterial != null) return birdMaterial;
                Shader shader = Shader.Find("Custom/VertexColorLit");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                birdMaterial = new Material(shader) { name = "RuntimeBirds" };
                birdMaterial.SetFloat("_Smoothness", 0.08f);
                birdMaterial.SetFloat("_Metallic", 0f);
                return birdMaterial;
            }
        }

        private static void BuildSharedAssets()
        {
            if (bodyMesh != null) return;

            Color dark = new Color(0.12f, 0.13f, 0.15f);
            Color mid = new Color(0.22f, 0.23f, 0.25f);
            Color belly = new Color(0.34f, 0.33f, 0.31f);

            var body = new Mesh { name = "RuntimeBirdBody" };
            body.SetVertices(new List<Vector3>
            {
                new Vector3(0f, 0f, 0.34f),
                new Vector3(0f, 0f, -0.34f),
                new Vector3(0f, 0.11f, 0.02f),
                new Vector3(0f, -0.09f, 0.02f),
                new Vector3(-0.09f, 0f, 0.02f),
                new Vector3(0.09f, 0f, 0.02f)
            });
            body.SetColors(new List<Color> { dark, dark, mid, belly, mid, mid });
            body.SetTriangles(new List<int>
            {
                0, 5, 2, 0, 2, 4, 0, 4, 3, 0, 3, 5,
                1, 2, 5, 1, 4, 2, 1, 3, 4, 1, 5, 3
            }, 0);
            body.RecalculateNormals();
            body.RecalculateBounds();
            bodyMesh = body;

            wingMeshRight = BuildWing(true);
            wingMeshLeft = BuildWing(false);
        }

        private static Mesh BuildWing(bool right)
        {
            float sign = right ? 1f : -1f;
            Color rootColor = new Color(0.20f, 0.21f, 0.23f);
            Color tipColor = new Color(0.09f, 0.10f, 0.12f);

            Vector3 a = new Vector3(0f, 0f, 0.12f);
            Vector3 b = new Vector3(sign * 1.05f, 0.03f, 0.22f);
            Vector3 c = new Vector3(sign * 0.95f, 0.01f, -0.32f);
            Vector3 d = new Vector3(0f, 0f, -0.20f);

            var mesh = new Mesh { name = right ? "RuntimeBirdWingR" : "RuntimeBirdWingL" };
            mesh.SetVertices(new List<Vector3> { a, b, c, d });
            mesh.SetColors(new List<Color> { rootColor, tipColor, tipColor, rootColor });

            if (right)
            {
                mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            }
            else
            {
                mesh.SetTriangles(new List<int> { 0, 2, 1, 0, 3, 2 }, 0);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
