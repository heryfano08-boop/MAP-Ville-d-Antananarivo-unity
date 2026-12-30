using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Antananarivo
{
    [ExecuteAlways]
    public sealed class AntananarivoSceneBuilder : MonoBehaviour
    {
        [Header("World")]
        [Min(300f)] public float worldSize = 900f;
        [Range(32, 192)] public int terrainResolution = 112;
        [Min(0.1f)] public float terrainHeight = 32f;
        public int seed = 1208;
        public Cubemap sunsetHdri;
        public bool buildOnPlay = true;

        [Header("City")]
        [Range(20, 220)] public int buildingCount = 130;
        [Range(30, 240)] public int treeCount = 145;

        private Transform generated;
        private Cubemap generatedSunsetHdri;
        private readonly List<Vector3> occlusionVertices = new List<Vector3>();
        private readonly List<Vector2> occlusionUvs = new List<Vector2>();
        private readonly List<int> occlusionTriangles = new List<int>();

        private void Start()
        {
            if (Application.isPlaying && buildOnPlay && transform.childCount == 0)
                Build();
        }

        [ContextMenu("Build Antananarivo")]
        public void Build()
        {
            ClearGenerated();
            Random.InitState(seed);
            occlusionVertices.Clear();
            occlusionUvs.Clear();
            occlusionTriangles.Clear();
            generated = new GameObject("Generated Antananarivo").transform;
            generated.SetParent(transform, false);

            Material terrainMaterial = MakeMaterial("Laterite terrain", new Color(0.38f, 0.25f, 0.15f), 0.02f, 0.12f);
            Material asphaltMaterial = MakeMaterial("Worn asphalt", new Color(0.105f, 0.12f, 0.12f), 0.02f, 0.06f);
            Material waterMaterial = MakeMaterial("Lake water", new Color(0.22f, 0.34f, 0.37f), 0.78f, 0.92f);
            Shader waterShader = Shader.Find("Antananarivo/Planar Water");
            if (waterShader != null) waterMaterial.shader = waterShader;
            Material rockMaterial = MakeMaterial("Basalt", new Color(0.23f, 0.22f, 0.20f), 0.04f, 0.15f);
            Material barkMaterial = MakeMaterial("Tree bark", new Color(0.22f, 0.12f, 0.065f), 0f, 0.12f);
            Material leafMaterial = MakeMaterial("Foliage", new Color(0.12f, 0.25f, 0.105f), 0f, 0.18f);
            Shader foliageShader = Shader.Find("Antananarivo/Translucent Foliage");
            if (foliageShader != null) leafMaterial.shader = foliageShader;
            Material contactShadow = MakeContactShadowMaterial();

            CreateTerrain(terrainMaterial);
            CreateRoad(asphaltMaterial);
            CreateLake(waterMaterial);
            CreateCity(contactShadow);
            CreateTrees(barkMaterial, leafMaterial, contactShadow);
            CreateRocks(rockMaterial);
            FinalizeContactShadows(contactShadow);
            SetupLighting();
            Transform vehicle = CreateVehicle(contactShadow);
            CreateEnvironmentProbe();
            GameObject grade = new GameObject("Cinematic color grade");
            grade.transform.SetParent(generated, false);
            grade.AddComponent<AntananarivoCinematicVolume>().focusTarget = vehicle;
        }

        private void ClearGenerated()
        {
            Transform old = transform.Find("Generated Antananarivo");
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        private float HeightAt(float x, float z)
        {
            float scale = worldSize;
            float broad = Mathf.PerlinNoise((x + seed * 1.7f) / scale * 2.8f, (z - seed * 2.1f) / scale * 2.8f);
            float hills = Mathf.PerlinNoise((x - seed) / scale * 10f, (z + seed) / scale * 10f);
            float rocks = Mathf.PerlinNoise((x + 73f) / scale * 42f, (z - 41f) / scale * 42f);
            float bumps = Mathf.PerlinNoise((x - 19f) / scale * 115f, (z + 11f) / scale * 115f);
            float lakeDistance = Mathf.Sqrt(Mathf.Pow((x - 110f) / 170f, 2f) + Mathf.Pow((z + 150f) / 110f, 2f));
            float lakeBasin = 1f - Mathf.SmoothStep(0.68f, 1.05f, lakeDistance);
            return terrainHeight * (broad * 0.62f + hills * 0.23f + rocks * 0.10f + bumps * 0.05f) - lakeBasin * 6f;
        }

        private void CreateTerrain(Material material)
        {
            int side = terrainResolution + 1;
            Vector3[] vertices = new Vector3[side * side];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[terrainResolution * terrainResolution * 6];
            float step = worldSize / terrainResolution;
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                int i = z * side + x;
                float px = -worldSize * 0.5f + x * step;
                float pz = -worldSize * 0.5f + z * step;
                vertices[i] = new Vector3(px, HeightAt(px, pz), pz);
                uv[i] = new Vector2(x / (float)terrainResolution * 18f, z / (float)terrainResolution * 18f);
            }

            int t = 0;
            for (int z = 0; z < terrainResolution; z++)
            for (int x = 0; x < terrainResolution; x++)
            {
                int i = z * side + x;
                triangles[t++] = i;
                triangles[t++] = i + side;
                triangles[t++] = i + 1;
                triangles[t++] = i + 1;
                triangles[t++] = i + side;
                triangles[t++] = i + side + 1;
            }

            Mesh mesh = new Mesh { name = "Multi-scale Antananarivo terrain" };
            mesh.indexFormat = vertices.Length > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GameObject terrain = new GameObject("Uneven laterite terrain", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            terrain.transform.SetParent(generated, false);
            terrain.GetComponent<MeshFilter>().sharedMesh = mesh;
            terrain.GetComponent<MeshRenderer>().sharedMaterial = material;
            terrain.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void CreateRoad(Material asphalt)
        {
            CreateRoadAxis(asphalt, true, 0f, "Independence avenue");
            CreateRoadAxis(asphalt, true, 220f, "Upper town road");
            CreateRoadAxis(asphalt, true, -300f, "Anosy south road");
            CreateRoadAxis(asphalt, false, -220f, "West district road");
            CreateRoadAxis(asphalt, false, 320f, "East district road");
        }

        private void CreateRoadAxis(Material asphalt, bool horizontal, float offset, string roadName)
        {
            const int segments = 180;
            const float width = 12f;
            Vector3[] vertices = new Vector3[(segments + 1) * 2];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[segments * 6];
            Vector3 tangent = horizontal ? Vector3.right : Vector3.forward;
            Vector3 side = Vector3.Cross(tangent, Vector3.up);
            for (int i = 0; i <= segments; i++)
            {
                float along = Mathf.Lerp(-worldSize * 0.5f, worldSize * 0.5f, i / (float)segments);
                Vector3 center = horizontal ? new Vector3(along, 0f, offset) : new Vector3(offset, 0f, along);
                center.y = HeightAt(center.x, center.z) + 0.18f;
                center.z += horizontal ? 0.015f * Mathf.Sin(i * 0.33f) : 0f;
                center.x += horizontal ? 0f : 0.015f * Mathf.Sin(i * 0.33f);
                vertices[i * 2] = center - side * (width * 0.5f);
                vertices[i * 2 + 1] = center + side * (width * 0.5f);
                uv[i * 2] = new Vector2(i * 0.7f, 0);
                uv[i * 2 + 1] = new Vector2(i * 0.7f, 1);
                if (i == segments) continue;
                int v = i * 2;
                int q = i * 6;
                triangles[q] = v;
                triangles[q + 1] = v + 1;
                triangles[q + 2] = v + 2;
                triangles[q + 3] = v + 1;
                triangles[q + 4] = v + 3;
                triangles[q + 5] = v + 2;
            }

            Mesh mesh = new Mesh { name = roadName };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            GameObject road = new GameObject(roadName, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            road.transform.SetParent(generated, false);
            road.GetComponent<MeshFilter>().sharedMesh = mesh;
            road.GetComponent<MeshRenderer>().sharedMaterial = asphalt;
            road.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void CreateLake(Material material)
        {
            float waterY = HeightAt(110f, -150f) + 1.3f;
            GameObject lake = GameObject.CreatePrimitive(PrimitiveType.Plane);
            lake.name = "Lake Anosy reflective surface";
            lake.transform.SetParent(generated, false);
            lake.transform.localPosition = new Vector3(110f, waterY, -150f);
            lake.transform.localScale = new Vector3(34f, 1f, 22f);
            lake.layer = 4;
            lake.GetComponent<Renderer>().sharedMaterial = material;
            lake.GetComponent<Collider>().enabled = false;
            lake.AddComponent<PlanarWaterReflection>().Initialize(lake.GetComponent<Renderer>(), waterY);
        }

        private void CreateCity(Material contactShadow)
        {
            Material[] walls =
            {
                MakeMaterial("Ochre plaster", new Color(0.67f, 0.39f, 0.21f), 0f, 0.1f),
                MakeMaterial("Warm limewash", new Color(0.72f, 0.64f, 0.48f), 0f, 0.1f),
                MakeMaterial("Faded red plaster", new Color(0.48f, 0.22f, 0.16f), 0f, 0.1f)
            };
            Material roofs = MakeMaterial("Terracotta roofs", new Color(0.33f, 0.13f, 0.075f), 0f, 0.16f);
            for (int i = 0; i < buildingCount; i++)
            {
                float x = Random.Range(-worldSize * 0.45f, worldSize * 0.45f);
                float z = Random.Range(-worldSize * 0.43f, worldSize * 0.43f);
                if (IsRoadCorridor(x, z, 14f) || IsLakeArea(x, z)) continue;
                float y = HeightAt(x, z);
                float w = Random.Range(7f, 17f);
                float d = Random.Range(7f, 15f);
                float h = Random.Range(4f, 19f);
                GameObject house = GameObject.CreatePrimitive(PrimitiveType.Cube);
                house.name = "Antananarivo house";
                house.transform.SetParent(generated, false);
                house.transform.position = new Vector3(x, y + h * 0.5f, z);
                house.transform.localScale = new Vector3(w, h, d);
                house.transform.rotation = Quaternion.Euler(0, Random.Range(-3f, 3f), 0);
                house.GetComponent<Renderer>().sharedMaterial = walls[Random.Range(0, walls.Length)];
                CreateContactShadow("House contact occlusion", x, y + 0.025f, z, w * 0.12f, d * 0.12f, contactShadow);
                GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                roof.name = "Low terracotta roof";
                roof.transform.SetParent(generated, false);
                roof.transform.position = new Vector3(x, y + h + 0.5f, z);
                roof.transform.localScale = new Vector3(w + 1f, 1f, d + 1f);
                roof.transform.rotation = house.transform.rotation;
                roof.GetComponent<Renderer>().sharedMaterial = roofs;
                roof.GetComponent<Collider>().enabled = false;
            }
        }

        private void CreateTrees(Material bark, Material leaves, Material contactShadow)
        {
            for (int i = 0; i < treeCount; i++)
            {
                float x = Random.Range(-worldSize * 0.46f, worldSize * 0.46f);
                float z = Random.Range(-worldSize * 0.46f, worldSize * 0.46f);
                if (IsRoadCorridor(x, z, 9f) || IsLakeArea(x, z)) continue;
                float y = HeightAt(x, z);
                float height = Random.Range(5f, 11f);
                CreateContactShadow("Tree base occlusion", x, y + 0.025f, z, height * 0.11f, height * 0.11f, contactShadow);
                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Tree trunk";
                trunk.transform.SetParent(generated, false);
                trunk.transform.position = new Vector3(x, y + height * 0.35f, z);
                trunk.transform.localScale = new Vector3(0.65f, height * 0.35f, 0.65f);
                trunk.GetComponent<Renderer>().sharedMaterial = bark;
                trunk.GetComponent<Collider>().enabled = false;
                GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                canopy.name = "Leaf canopy";
                canopy.transform.SetParent(generated, false);
                canopy.transform.position = new Vector3(x, y + height * 0.82f, z);
                canopy.transform.localScale = new Vector3(height * 0.72f, height * 0.6f, height * 0.72f);
                canopy.GetComponent<Renderer>().sharedMaterial = leaves;
                canopy.GetComponent<Collider>().enabled = false;
            }
        }

        private void CreateRocks(Material material)
        {
            for (int i = 0; i < 80; i++)
            {
                float x = Random.Range(-worldSize * 0.48f, worldSize * 0.48f);
                float z = Random.Range(-worldSize * 0.48f, worldSize * 0.48f);
                if (IsRoadCorridor(x, z, 20f) || IsLakeArea(x, z)) continue;
                float size = Random.Range(0.7f, 3.2f);
                GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rock.name = "Weathered laterite rock";
                rock.transform.SetParent(generated, false);
                rock.transform.position = new Vector3(x, HeightAt(x, z) + size * 0.35f, z);
                rock.transform.localScale = new Vector3(size * 1.4f, size * 0.7f, size);
                rock.transform.rotation = Random.rotation;
                rock.GetComponent<Renderer>().sharedMaterial = material;
            }
        }

        private void SetupLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.38f, 0.43f, 0.58f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.34f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.15f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.69f, 0.48f, 0.35f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00055f;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 180f;
            QualitySettings.shadowCascades = 4;

            GameObject sunObject = new GameObject("Low golden-hour sun", typeof(Light));
            sunObject.transform.SetParent(generated, false);
            sunObject.transform.rotation = Quaternion.Euler(12f, -32f, 0f);
            Light sun = sunObject.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.72f, 0.48f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;

            Cubemap skyCubemap = sunsetHdri;
            if (skyCubemap == null)
            {
                if (generatedSunsetHdri == null)
                    generatedSunsetHdri = CreateSunsetCubemap(sunObject.transform);
                skyCubemap = generatedSunsetHdri;
            }
            Material sky = new Material(Shader.Find("Skybox/Cubemap")) { name = "Antananarivo golden-hour sky" };
            sky.SetTexture("_Tex", skyCubemap);
            sky.SetFloat("_Exposure", 1f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            DynamicGI.UpdateEnvironment();
        }

        private static Cubemap CreateSunsetCubemap(Transform sunTransform)
        {
            const int size = 128;
            TextureFormat format = SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf)
                ? TextureFormat.RGBAHalf
                : TextureFormat.RGBA32;
            Cubemap cubemap = new Cubemap(size, format, true)
            {
                name = "Procedural Antananarivo sunset HDRI",
                hideFlags = HideFlags.DontSave
            };
            Vector3 sunDirection = -sunTransform.forward;
            CubemapFace[] faces =
            {
                CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY,
                CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ
            };
            Color[] pixels = new Color[size * size];
            for (int faceIndex = 0; faceIndex < faces.Length; faceIndex++)
            {
                CubemapFace face = faces[faceIndex];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = 2f * x / (size - 1f) - 1f;
                    float v = 2f * y / (size - 1f) - 1f;
                    Vector3 direction = CubeDirection(face, u, v).normalized;
                    float horizon = Mathf.SmoothStep(-0.2f, 0.6f, direction.y);
                    Color color = Color.Lerp(new Color(0.82f, 0.34f, 0.18f), new Color(0.11f, 0.20f, 0.40f), horizon);
                    float cloud = Mathf.PerlinNoise((direction.x + direction.y * 0.3f) * 3.2f + 8f,
                        (direction.z - direction.y * 0.2f) * 3.2f + 17f);
                    float cloudBand = Mathf.SmoothStep(0.66f, 0.84f, cloud) * (1f - horizon) * 0.18f;
                    color = Color.Lerp(color, new Color(0.92f, 0.47f, 0.28f), cloudBand);

                    float sunDot = Mathf.Max(0f, Vector3.Dot(direction, sunDirection));
                    color += new Color(1f, 0.46f, 0.18f) * Mathf.Pow(sunDot, 12f) * 0.7f;
                    color += new Color(1f, 0.76f, 0.46f) * Mathf.Pow(sunDot, 512f) * 2.2f;
                    pixels[y * size + x] = color;
                }
                cubemap.SetPixels(pixels, face);
            }
            cubemap.Apply(true, false);
            return cubemap;
        }

        private static Vector3 CubeDirection(CubemapFace face, float u, float v)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, -v, -u);
                case CubemapFace.NegativeX: return new Vector3(-1f, -v, u);
                case CubemapFace.PositiveY: return new Vector3(u, 1f, v);
                case CubemapFace.NegativeY: return new Vector3(u, -1f, -v);
                case CubemapFace.PositiveZ: return new Vector3(u, -v, 1f);
                default: return new Vector3(-u, -v, -1f);
            }
        }

        private void CreateEnvironmentProbe()
        {
            GameObject probeObject = new GameObject("Golden-hour reflection probe", typeof(ReflectionProbe));
            probeObject.transform.SetParent(generated, false);
            ReflectionProbe probe = probeObject.GetComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.size = new Vector3(worldSize, 100f, worldSize);
            probe.boxProjection = true;
        }

        private static bool IsRoadCorridor(float x, float z, float margin)
        {
            return Mathf.Abs(z) < margin || Mathf.Abs(z - 220f) < margin || Mathf.Abs(z + 300f) < margin ||
                   Mathf.Abs(x + 220f) < margin || Mathf.Abs(x - 320f) < margin;
        }

        private static bool IsLakeArea(float x, float z)
        {
            return x > -65f && x < 285f && z > -265f && z < -35f;
        }

        private Transform CreateVehicle(Material contactShadow)
        {
            GameObject car = new GameObject("Antananarivo rally car", typeof(Rigidbody), typeof(BoxCollider), typeof(AntananarivoDriveController));
            car.transform.SetParent(generated, false);
            car.transform.position = new Vector3(0f, HeightAt(0f, -3f) + 0.5f, -3f);
            car.transform.rotation = Quaternion.identity;
            Rigidbody body = car.GetComponent<Rigidbody>();
            body.mass = 1250f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.centerOfMass = new Vector3(0f, -0.25f, 0f);
            BoxCollider collider = car.GetComponent<BoxCollider>();
            collider.size = new Vector3(1.9f, 0.75f, 4.1f);
            collider.center = new Vector3(0f, 0.52f, 0f);

            CreateContactShadow("Car underside occlusion", 0f, -0.34f, 0f, 0.21f, 0.43f, contactShadow, car.transform);
            Material paint = MakeMaterial("Varnished rally paint", new Color(0.72f, 0.12f, 0.045f), 0.22f, 0.82f);
            GameObject bodyMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bodyMesh.name = "Car body";
            bodyMesh.transform.SetParent(car.transform, false);
            bodyMesh.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            bodyMesh.transform.localScale = new Vector3(1.85f, 0.65f, 4f);
            bodyMesh.GetComponent<Renderer>().sharedMaterial = paint;
            bodyMesh.GetComponent<Collider>().enabled = false;

            Material chrome = MakeMaterial("Polished chrome", new Color(0.72f, 0.75f, 0.78f), 0.95f, 0.96f);
            for (int end = -1; end <= 1; end += 2)
            {
                GameObject bumper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bumper.name = "Chrome bumper";
                bumper.transform.SetParent(car.transform, false);
                bumper.transform.localPosition = new Vector3(0f, 0.28f, end * 2.02f);
                bumper.transform.localScale = new Vector3(1.72f, 0.12f, 0.11f);
                bumper.GetComponent<Renderer>().sharedMaterial = chrome;
                bumper.GetComponent<Collider>().enabled = false;
            }

            Material headlightGlass = MakeMaterial("Headlight glass", new Color(1f, 0.72f, 0.42f), 0.05f, 0.9f);
            if (headlightGlass.HasProperty("_EmissionColor"))
            {
                headlightGlass.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.2f) * 2f);
                headlightGlass.EnableKeyword("_EMISSION");
            }
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lamp.name = "Headlight lens";
                lamp.transform.SetParent(car.transform, false);
                lamp.transform.localPosition = new Vector3(side * 0.58f, 0.52f, 2.02f);
                lamp.transform.localScale = new Vector3(0.28f, 0.16f, 0.06f);
                lamp.GetComponent<Renderer>().sharedMaterial = headlightGlass;
                lamp.GetComponent<Collider>().enabled = false;

                GameObject lightObject = new GameObject("Headlight beam");
                lightObject.transform.SetParent(car.transform, false);
                lightObject.transform.localPosition = new Vector3(side * 0.58f, 0.45f, 2.04f);
                Light headlight = lightObject.AddComponent<Light>();
                headlight.type = LightType.Spot;
                headlight.color = new Color(1f, 0.78f, 0.54f);
                headlight.intensity = 5f;
                headlight.range = 42f;
                headlight.spotAngle = 36f;
                headlight.shadows = LightShadows.None;
            }

            Material tire = MakeMaterial("Matte rubber", new Color(0.045f, 0.045f, 0.045f), 0f, 0.08f);
            for (int side = -1; side <= 1; side += 2)
            for (int axle = -1; axle <= 1; axle += 2)
            {
                GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = "Wheel visual";
                wheel.transform.SetParent(car.transform, false);
                wheel.transform.localPosition = new Vector3(side * 0.96f, 0f, axle * 1.3f);
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = new Vector3(0.65f, 0.22f, 0.65f);
                wheel.GetComponent<Renderer>().sharedMaterial = tire;
                wheel.GetComponent<Collider>().enabled = false;
            }

            AntananarivoCameraRig rig = new GameObject("Spring chase camera", typeof(Camera), typeof(AntananarivoCameraRig))
                .GetComponent<AntananarivoCameraRig>();
            rig.gameObject.tag = "MainCamera";
            rig.transform.SetParent(generated, false);
            rig.target = car.transform;
            rig.controller = car.GetComponent<AntananarivoDriveController>();
            Camera mainCamera = rig.GetComponent<Camera>();
            mainCamera.farClipPlane = 1100f;
            UniversalAdditionalCameraData cameraData = rig.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            if (Camera.main != null && Camera.main != rig.GetComponent<Camera>())
                Camera.main.enabled = false;
            return car.transform;
        }

        private Material MakeMaterial(string label, Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader) { name = label };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            material.enableInstancing = true;
            if (label.Contains("terrain") || label.Contains("asphalt") || label.Contains("Basalt") || label.Contains("bark"))
            {
                Texture2D albedo = BuildDetailTexture(label, 96);
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", albedo);
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", albedo);
            }
            if (label.Contains("asphalt") || label.Contains("Basalt") || label.Contains("bark"))
            {
                Texture2D normal = BuildNormalMap(label, 96, 0.035f);
                if (material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap", normal);
                    material.EnableKeyword("_NORMALMAP");
                }
            }
            return material;
        }

        private Material MakeContactShadowMaterial()
        {
            Shader shader = Shader.Find("Antananarivo/Contact Occlusion");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            Material material = new Material(shader) { name = "Soft contact occlusion" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(0.035f, 0.025f, 0.02f, 0.72f));
            if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(0.035f, 0.025f, 0.02f, 0.72f));
            return material;
        }

        private void CreateContactShadow(string label, float x, float y, float z, float scaleX, float scaleZ,
            Material material, Transform parent = null)
        {
            if (parent == null)
            {
                float halfX = scaleX * 5f;
                float halfZ = scaleZ * 5f;
                int start = occlusionVertices.Count;
                occlusionVertices.Add(new Vector3(x - halfX, y, z - halfZ));
                occlusionVertices.Add(new Vector3(x - halfX, y, z + halfZ));
                occlusionVertices.Add(new Vector3(x + halfX, y, z - halfZ));
                occlusionVertices.Add(new Vector3(x + halfX, y, z + halfZ));
                occlusionUvs.Add(new Vector2(0f, 0f));
                occlusionUvs.Add(new Vector2(0f, 1f));
                occlusionUvs.Add(new Vector2(1f, 0f));
                occlusionUvs.Add(new Vector2(1f, 1f));
                occlusionTriangles.Add(start);
                occlusionTriangles.Add(start + 1);
                occlusionTriangles.Add(start + 2);
                occlusionTriangles.Add(start + 2);
                occlusionTriangles.Add(start + 1);
                occlusionTriangles.Add(start + 3);
                return;
            }

            GameObject shadow = GameObject.CreatePrimitive(PrimitiveType.Plane);
            shadow.name = label;
            shadow.transform.SetParent(parent, false);
            shadow.transform.localPosition = new Vector3(x, y, z);
            shadow.transform.localScale = new Vector3(scaleX, 1f, scaleZ);
            shadow.GetComponent<Renderer>().sharedMaterial = material;
            shadow.GetComponent<Collider>().enabled = false;
        }

        private void FinalizeContactShadows(Material material)
        {
            Mesh mesh = new Mesh { name = "Batched contact occlusion" };
            mesh.indexFormat = occlusionVertices.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(occlusionVertices);
            mesh.SetUVs(0, occlusionUvs);
            mesh.SetTriangles(occlusionTriangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GameObject shadows = new GameObject("Batched contact occlusion", typeof(MeshFilter), typeof(MeshRenderer));
            shadows.transform.SetParent(generated, false);
            shadows.GetComponent<MeshFilter>().sharedMesh = mesh;
            shadows.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Texture2D BuildNormalMap(string label, int size, float strength)
        {
            int seedValue = StableHash(label);
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = label + " normal detail",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;
                float left = Mathf.PerlinNoise((u - 0.01f) * 24f + seedValue, v * 24f);
                float right = Mathf.PerlinNoise((u + 0.01f) * 24f + seedValue, v * 24f);
                float down = Mathf.PerlinNoise(u * 24f + seedValue, (v - 0.01f) * 24f);
                float up = Mathf.PerlinNoise(u * 24f + seedValue, (v + 0.01f) * 24f);
                Vector3 n = new Vector3((left - right) * strength * 30f, (down - up) * strength * 30f, 1f).normalized;
                texture.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f));
            }
            texture.Apply(true, false);
            return texture;
        }

        private static Texture2D BuildDetailTexture(string label, int size)
        {
            int seedValue = StableHash(label);
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = label + " procedural albedo",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float v = y / (float)size;
                float broad = Mathf.PerlinNoise(u * 7f + seedValue, v * 7f);
                float grain = Mathf.PerlinNoise(u * 39f + seedValue, v * 39f);
                float value = Mathf.Lerp(0.78f, 1.12f, broad * 0.7f + grain * 0.3f);
                texture.SetPixel(x, y, new Color(value, value, value, 1f));
            }
            texture.Apply(true, false);
            return texture;
        }

        private static int StableHash(string value)
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < value.Length; i++)
                    hash = hash * 31 + value[i];
                return hash & 0x7fffffff;
            }
        }

        private void OnDestroy()
        {
            if (generatedSunsetHdri == null) return;
            if (Application.isPlaying) Destroy(generatedSunsetHdri);
            else DestroyImmediate(generatedSunsetHdri);
        }
    }

    public sealed class PlanarWaterReflection : MonoBehaviour
    {
        private Renderer waterRenderer;
        private Camera reflectionCamera;
        private RenderTexture reflectionTexture;
        private float waterHeight;
        private int frame;
        private bool previousInvertCulling;

        public void Initialize(Renderer targetRenderer, float planeHeight)
        {
            waterRenderer = targetRenderer;
            waterHeight = planeHeight;
            reflectionTexture = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32)
            {
                name = "Lake planar reflection",
                useMipMap = true,
                autoGenerateMips = true
            };
            Material material = waterRenderer.sharedMaterial;
            if (material.HasProperty("_ReflectionTex")) material.SetTexture("_ReflectionTex", reflectionTexture);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", reflectionTexture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", reflectionTexture);
            GameObject cameraObject = new GameObject("Planar reflection camera");
            cameraObject.hideFlags = HideFlags.HideAndDontSave;
            reflectionCamera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            reflectionCamera.enabled = false;
            reflectionCamera.targetTexture = reflectionTexture;
            reflectionCamera.cullingMask &= ~(1 << gameObject.layer);
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        }

        private void LateUpdate()
        {
            if (reflectionCamera == null) return;
            if ((++frame & 1) != 0 || Camera.main == null)
            {
                reflectionCamera.enabled = false;
                return;
            }
            Camera source = Camera.main;
            Vector3 position = source.transform.position;
            position.y = 2f * waterHeight - position.y;
            reflectionCamera.CopyFrom(source);
            reflectionCamera.transform.position = position;
            Vector3 forward = Vector3.Reflect(source.transform.forward, Vector3.up);
            Vector3 up = Vector3.Reflect(source.transform.up, Vector3.up);
            reflectionCamera.transform.rotation = Quaternion.LookRotation(forward, up);
            reflectionCamera.targetTexture = reflectionTexture;
            reflectionCamera.cullingMask &= ~(1 << gameObject.layer);
            Vector3 clipPosition = new Vector3(0f, waterHeight, 0f) + Vector3.up * 0.02f;
            Vector3 cameraClipPosition = reflectionCamera.worldToCameraMatrix.MultiplyPoint(clipPosition);
            Vector3 cameraClipNormal = reflectionCamera.worldToCameraMatrix.MultiplyVector(Vector3.up).normalized;
            Vector4 clipPlane = new Vector4(cameraClipNormal.x, cameraClipNormal.y, cameraClipNormal.z,
                -Vector3.Dot(cameraClipPosition, cameraClipNormal));
            reflectionCamera.projectionMatrix = reflectionCamera.CalculateObliqueMatrix(clipPlane);
            Shader.SetGlobalMatrix("_ReflectionVP",
                GL.GetGPUProjectionMatrix(reflectionCamera.projectionMatrix, true) * reflectionCamera.worldToCameraMatrix);
            reflectionCamera.enabled = true;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext _, Camera camera)
        {
            if (camera == reflectionCamera)
            {
                previousInvertCulling = GL.invertCulling;
                GL.invertCulling = true;
            }
        }

        private void OnEndCameraRendering(ScriptableRenderContext _, Camera camera)
        {
            if (camera == reflectionCamera)
                GL.invertCulling = previousInvertCulling;
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            if (reflectionCamera != null) Destroy(reflectionCamera.gameObject);
            if (reflectionTexture != null)
            {
                reflectionTexture.Release();
                Destroy(reflectionTexture);
            }
        }
    }
}
