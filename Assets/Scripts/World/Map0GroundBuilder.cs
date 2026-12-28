using System;
using UnityEngine;

namespace Pindorama.World
{
    [Serializable]
    internal class Map0SurveyData
    {
        public int seed;
        public int x;
        public int z;
        public int side;
        public int[] ground;
        public int[] top;
    }

    public static class Map0GroundBuilder
    {
        private static GameObject _world, _landing;

        // Never move a returning account to the village just because its terrain is absent.
        public static void PrepareLanding(Vector3 point)
        {
            if (_landing != null) _landing.SetActive(false);
            _world.SetActive(true);
            Physics.SyncTransforms();
            if (Physics.Raycast(point + Vector3.up * 0.3f, Vector3.down, 0.65f, 1 << 0)) return;
            _world.SetActive(false);
            if (_landing == null)
            {
                _landing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _landing.name = "ResumeGround";
                _landing.transform.localScale = new Vector3(48, 1, 48);
                ApplyColorMaterial(_landing.GetComponent<Renderer>(), new Color(0.23f, 0.40f, 0.26f));
            }
            _landing.transform.position = point - Vector3.up * 0.5f;
            _landing.SetActive(true);
        }

        public static bool CanStand(Vector3 point)
        {
            if (_landing != null && _landing.activeSelf)
            {
                var offset = point - _landing.transform.position;
                return Mathf.Abs(offset.x) <= 23 && Mathf.Abs(offset.z) <= 23 && offset.y >= 0;
            }
            return Mathf.Abs(point.x - 10) < 159 && Mathf.Abs(point.z + 70) < 159 && point.y >= 30f;
        }

        public static Material ApplyColorMaterial(Renderer renderer, Color color)
        {
            if (renderer == null) return null;

            Material mat = null;
            var template = Resources.Load<Material>("PindoramaLit") ?? Resources.Load<Material>("PindoramaUnlit");
            if (template != null)
            {
                mat = new Material(template);
            }
            else
            {
                var shader = Shader.Find("Standard")
                    ?? Shader.Find("Legacy Shaders/Diffuse")
                    ?? Shader.Find("Unlit/Color")
                    ?? Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null)
                {
                    mat = new Material(shader);
                }
                else if (renderer.sharedMaterial != null)
                {
                    mat = new Material(renderer.sharedMaterial);
                }
            }

            if (mat != null)
            {
                mat.color = color;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                renderer.sharedMaterial = mat;
            }
            return mat;
        }

        public static GameObject BuildWorld()
        {
            var root = new GameObject("Map0World");
            _world = root;

            // Fallback broad ground plane around Vila Inicial (-10.78, 38.34, -47.46) and surrounding world.
            var broad = GameObject.CreatePrimitive(PrimitiveType.Plane);
            broad.name = "BaseGround";
            broad.transform.SetParent(root.transform, false);
            broad.transform.position = new Vector3(10f, 31.2f, -70f);
            broad.transform.localScale = new Vector3(32f, 1f, 32f);
            ApplyColorMaterial(broad.GetComponent<Renderer>(), new Color(0.26f, 0.44f, 0.24f));

            // Spawn terrace so the Vila Inicial area sits flush at spawn Y.
            var terrace = GameObject.CreatePrimitive(PrimitiveType.Cube);
            terrace.name = "VilaInicialTerrace";
            terrace.transform.SetParent(root.transform, false);
            terrace.transform.position = new Vector3(-10.78f, 37.84f, -47.46f);
            terrace.transform.localScale = new Vector3(36f, 1.0f, 36f);
            ApplyColorMaterial(terrace.GetComponent<Renderer>(), new Color(0.56f, 0.50f, 0.36f));

            // Measured Map0 height patch from LAN/server/siege_map0.json (x: 36..72, z: -136..-100).
            var asset = Resources.Load<TextAsset>("map0_ground");
            if (asset != null && !string.IsNullOrEmpty(asset.text))
            {
                try
                {
                    var data = JsonUtility.FromJson<Map0SurveyData>(asset.text);
                    if (data != null && data.side > 1 && data.ground != null && data.ground.Length == data.side * data.side)
                    {
                        BuildSurveyMesh(root.transform, data);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[PindoramaIOS] Falha ao carregar map0_ground.json: " + ex.Message);
                }
            }

            // Decorative reference markers around spawn (village lantern pillars).
            var markerCoords = new[]
            {
                new Vector3(-16f, 38.35f, -42f),
                new Vector3(-5f, 38.35f, -42f),
                new Vector3(-16f, 38.35f, -53f),
                new Vector3(-5f, 38.35f, -53f),
            };
            for (var i = 0; i < markerCoords.Length; i++)
            {
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = "VillageMarker_" + i;
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.position = markerCoords[i] + new Vector3(0f, 1.5f, 0f);
                pillar.transform.localScale = new Vector3(0.45f, 1.5f, 0.45f);
                ApplyColorMaterial(pillar.GetComponent<Renderer>(), new Color(0.48f, 0.34f, 0.20f));
            }

            return root;
        }

        private static void BuildSurveyMesh(Transform parent, Map0SurveyData data)
        {
            var n = data.side;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            var tris = new int[(n - 1) * (n - 1) * 6];
            for (var iz = 0; iz < n; iz++)
            {
                for (var ix = 0; ix < n; ix++)
                {
                    var idx = iz * n + ix;
                    var wx = data.x + ix * 0.5f;
                    var wz = data.z + iz * 0.5f;
                    var wy = data.ground[idx] * 0.01f;
                    verts[idx] = new Vector3(wx, wy, wz);
                    uvs[idx] = new Vector2((float)ix / (n - 1), (float)iz / (n - 1));
                }
            }
            var t = 0;
            for (var iz = 0; iz < n - 1; iz++)
            {
                for (var ix = 0; ix < n - 1; ix++)
                {
                    var a = iz * n + ix;
                    var b = a + 1;
                    var c = a + n;
                    var d = c + 1;
                    tris[t++] = a;
                    tris[t++] = c;
                    tris[t++] = b;
                    tris[t++] = b;
                    tris[t++] = c;
                    tris[t++] = d;
                }
            }
            var mesh = new Mesh { name = "Map0SurveyMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("Map0MeasuredPatch");
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            ApplyColorMaterial(mr, new Color(0.32f, 0.50f, 0.28f));
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }
    }
}
