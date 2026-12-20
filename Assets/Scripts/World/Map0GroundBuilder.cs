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
        public static GameObject BuildWorld()
        {
            var root = new GameObject("Map0World");
            var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color");

            // Fallback broad ground plane around Vila Inicial (-10.78, 38.34, -47.46) and surrounding world.
            var broad = GameObject.CreatePrimitive(PrimitiveType.Plane);
            broad.name = "BaseGround";
            broad.transform.SetParent(root.transform, false);
            broad.transform.position = new Vector3(10f, 31.2f, -70f);
            broad.transform.localScale = new Vector3(32f, 1f, 32f);
            var broadRend = broad.GetComponent<Renderer>();
            if (broadRend != null && shader != null)
            {
                var mat = new Material(shader);
                mat.color = new Color(0.26f, 0.44f, 0.24f);
                broadRend.sharedMaterial = mat;
            }

            // Spawn terrace so the Vila Inicial area sits flush at spawn Y.
            var terrace = GameObject.CreatePrimitive(PrimitiveType.Cube);
            terrace.name = "VilaInicialTerrace";
            terrace.transform.SetParent(root.transform, false);
            terrace.transform.position = new Vector3(-10.78f, 37.84f, -47.46f);
            terrace.transform.localScale = new Vector3(36f, 1.0f, 36f);
            var tRend = terrace.GetComponent<Renderer>();
            if (tRend != null && shader != null)
            {
                var mat = new Material(shader);
                mat.color = new Color(0.56f, 0.50f, 0.36f);
                tRend.sharedMaterial = mat;
            }

            // Measured Map0 height patch from LAN/server/siege_map0.json (x: 36..72, z: -136..-100).
            var asset = Resources.Load<TextAsset>("map0_ground");
            if (asset != null && !string.IsNullOrEmpty(asset.text))
            {
                try
                {
                    var data = JsonUtility.FromJson<Map0SurveyData>(asset.text);
                    if (data != null && data.side > 1 && data.ground != null && data.ground.Length == data.side * data.side)
                    {
                        BuildSurveyMesh(root.transform, data, shader);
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
                var r = pillar.GetComponent<Renderer>();
                if (r != null && shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = new Color(0.48f, 0.34f, 0.20f);
                    r.sharedMaterial = mat;
                }
            }

            return root;
        }

        private static void BuildSurveyMesh(Transform parent, Map0SurveyData data, Shader shader)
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
            if (shader != null)
            {
                var mat = new Material(shader);
                mat.color = new Color(0.32f, 0.50f, 0.28f);
                mr.sharedMaterial = mat;
            }
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }
    }
}
