using UnityEngine;

namespace DeskWreck
{
    public enum ProjectileType { Paper, Rubber, Eraser, Plane }

    /// <summary>The four things you can throw, and how each one flies.</summary>
    public static class Projectiles
    {
        public static string Name(ProjectileType t)
        {
            switch (t)
            {
                case ProjectileType.Rubber: return "Rubber-band ball";
                case ProjectileType.Eraser: return "Eraser";
                case ProjectileType.Plane: return "Paper plane";
                default: return "Paper ball";
            }
        }

        public static string IconName(ProjectileType t)
        {
            switch (t)
            {
                case ProjectileType.Rubber: return "proj_rubber";
                case ProjectileType.Eraser: return "proj_eraser";
                case ProjectileType.Plane: return "proj_plane";
                default: return "proj_paper";
            }
        }

        /// <summary>Multiplier on flick speed.</summary>
        public static float SpeedScale(ProjectileType t) =>
            t == ProjectileType.Eraser ? 1.15f : t == ProjectileType.Plane ? 0.75f : 1f;

        /// <summary>Extra upward angle added to every throw.</summary>
        public static float PitchUp(ProjectileType t) =>
            t == ProjectileType.Eraser ? 8f : t == ProjectileType.Plane ? 3f : 12f;

        public static GameObject Spawn(ProjectileType t, Vector3 position, Vector3 velocity)
        {
            GameObject go;
            Rigidbody rb;
            switch (t)
            {
                case ProjectileType.Rubber:
                    go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.transform.localScale = Vector3.one * 0.036f;
                    go.GetComponent<Renderer>().sharedMaterial = LevelKit.Mat(Palette.Coral);
                    go.GetComponent<Collider>().sharedMaterial = LevelKit.Rubber;
                    go.transform.position = position;
                    rb = Body(go, 0.035f, 0.03f);
                    go.AddComponent<Windable>().factor = 0.15f;
                    break;

                case ProjectileType.Eraser:
                    go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.transform.localScale = new Vector3(0.026f, 0.018f, 0.05f);
                    go.GetComponent<Renderer>().sharedMaterial = LevelKit.Mat(Palette.Pink);
                    go.GetComponent<Collider>().sharedMaterial = LevelKit.Felt;
                    go.transform.position = position;
                    go.transform.rotation = Quaternion.LookRotation(velocity);
                    var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(band.GetComponent<Collider>());
                    band.transform.SetParent(go.transform, false);
                    band.transform.localPosition = new Vector3(0f, 0f, 0.25f);
                    band.transform.localScale = new Vector3(1.02f, 1.02f, 0.5f);
                    band.GetComponent<Renderer>().sharedMaterial = LevelKit.Mat(Palette.Blue);
                    rb = Body(go, 0.07f, 0.02f);
                    go.AddComponent<Windable>().factor = 0.05f;
                    break;

                case ProjectileType.Plane:
                    go = new GameObject("PaperPlane");
                    go.AddComponent<MeshFilter>().sharedMesh = PlaneMesh();
                    go.AddComponent<MeshRenderer>().sharedMaterial = LevelKit.Mat(Palette.White);
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.004f, 0f);
                    bc.size = new Vector3(0.06f, 0.012f, 0.08f);
                    bc.sharedMaterial = LevelKit.Paper;
                    go.transform.position = position;
                    go.transform.rotation = Quaternion.LookRotation(velocity, Vector3.up);
                    rb = Body(go, 0.008f, 0.1f);
                    rb.angularDamping = 2f;
                    go.AddComponent<Windable>().factor = 2.2f;
                    go.AddComponent<PaperPlaneFlight>();
                    break;

                default:
                    go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.transform.localScale = Vector3.one * 0.04f;
                    go.GetComponent<Renderer>().sharedMaterial = LevelKit.Mat(Palette.White);
                    go.GetComponent<Collider>().sharedMaterial = LevelKit.Paper;
                    go.transform.position = position;
                    rb = Body(go, 0.03f, 0.15f);
                    go.AddComponent<Windable>().factor = 1f;
                    break;
            }
            go.name = Name(t);
            go.AddComponent<Projectile>().type = t;
            rb.linearVelocity = velocity;
            if (t != ProjectileType.Plane) rb.angularVelocity = Random.insideUnitSphere * 8f;
            return go;
        }

        // Position the object before calling this: with interpolation on, a later transform move gets overwritten.
        static Rigidbody Body(GameObject go, float mass, float drag)
        {
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = drag;
            rb.angularDamping = 0.5f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            return rb;
        }

        static Mesh planeMesh;

        /// <summary>A folded paper plane: two wings and a keel, nose along +z.</summary>
        static Mesh PlaneMesh()
        {
            if (planeMesh) return planeMesh;
            var nose = new Vector3(0f, 0.004f, 0.045f);
            var tailL = new Vector3(-0.032f, 0.008f, -0.035f);
            var tailR = new Vector3(0.032f, 0.008f, -0.035f);
            var tailC = new Vector3(0f, 0.004f, -0.035f);
            var keel = new Vector3(0f, -0.006f, -0.03f);
            var v = new[] { nose, tailL, tailC, nose, tailC, tailR, nose, keel, tailC };
            // double-sided
            var verts = new Vector3[v.Length * 2];
            var tris = new int[v.Length * 2];
            for (int i = 0; i < v.Length; i++) { verts[i] = v[i]; tris[i] = i; }
            for (int i = 0; i < v.Length; i += 3)
            {
                verts[v.Length + i] = v[i];
                verts[v.Length + i + 1] = v[i + 2];
                verts[v.Length + i + 2] = v[i + 1];
            }
            for (int i = v.Length; i < verts.Length; i++) tris[i] = i;
            planeMesh = new Mesh { name = "PaperPlane", vertices = verts, triangles = tris };
            planeMesh.RecalculateNormals();
            planeMesh.RecalculateBounds();
            return planeMesh;
        }
    }
}
