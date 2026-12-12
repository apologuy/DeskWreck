using System.Collections.Generic;
using UnityEngine;

namespace DeskWreck
{
    public static class Palette
    {
        public static readonly Color Ink = new Color32(0x2B, 0x2D, 0x42, 0xFF);
        public static readonly Color Yellow = new Color32(0xFF, 0xC9, 0x3C, 0xFF);
        public static readonly Color Orange = new Color32(0xFF, 0x9F, 0x43, 0xFF);
        public static readonly Color Coral = new Color32(0xFF, 0x6B, 0x6B, 0xFF);
        public static readonly Color Pink = new Color32(0xFF, 0x8F, 0xB1, 0xFF);
        public static readonly Color Teal = new Color32(0x4E, 0xCD, 0xC4, 0xFF);
        public static readonly Color Blue = new Color32(0x5D, 0xA9, 0xE9, 0xFF);
        public static readonly Color Purple = new Color32(0x8E, 0x7D, 0xFF, 0xFF);
        public static readonly Color Green = new Color32(0x6B, 0xCB, 0x77, 0xFF);
        public static readonly Color White = new Color32(0xF7, 0xF7, 0xF2, 0xFF);
        public static readonly Color Cream = new Color32(0xFF, 0xF4, 0xE0, 0xFF);
        public static readonly Color Wood = new Color32(0xDE, 0xAE, 0x74, 0xFF);
        public static readonly Color Steel = new Color32(0xB8, 0xC1, 0xD1, 0xFF);
        public static readonly Color Charcoal = new Color32(0x4A, 0x4E, 0x5E, 0xFF);
        public static readonly Color MatGreen = new Color32(0x2F, 0x6B, 0x57, 0xFF);
        public static readonly Color MatLine = new Color32(0x6F, 0xA8, 0x8C, 0xFF);

        public static readonly Color[] Books = { Blue, Coral, Teal, Purple, Yellow, Green };
    }

    public enum PieceKind { Ramp, Domino, Book }

    /// <summary>A piece the player placed during Tinker setup.</summary>
    public class TinkerPiece : MonoBehaviour
    {
        public PieceKind kind;
        public Vector3 localPos;
        public float yaw;
    }

    public class SnapPoint
    {
        public PieceKind kind;
        public Vector3 pos;
        public float yaw;
    }

    /// <summary>
    /// Builds level pieces on the play mat. Positions are in metres in the mat's space:
    /// x = right, z = away from the player, y = 0 is the mat surface.
    /// </summary>
    public class LevelKit
    {
        public const float MatWidth = 0.55f, MatDepth = 0.40f, MatThickness = 0.012f;

        public readonly Transform root;
        public readonly List<TargetPiece> targets = new List<TargetPiece>();
        public readonly List<BinGoal> bins = new List<BinGoal>();
        public readonly List<LampSwitch> lamps = new List<LampSwitch>();
        public readonly List<SnapPoint> snaps = new List<SnapPoint>();
        public Rigidbody chainEnd;
        public Collider board;

        public LevelKit(Transform contentRoot)
        {
            root = contentRoot;
            EnsureShared();
        }

        // ------------------------------------------------------------------ shared resources

        static Material baseMat, glassMat, emissiveMat;
        static readonly Dictionary<Color, Material> matCache = new Dictionary<Color, Material>();
        public static PhysicsMaterial Wood, Slick, Rubber, Paper, Metal, Felt, GlassPhys;

        static void EnsureShared()
        {
            if (baseMat) return;
            baseMat = Resources.Load<Material>("Materials/LitBase");
            glassMat = Resources.Load<Material>("Materials/Glass");
            emissiveMat = Resources.Load<Material>("Materials/LitEmissive");
            matCache.Clear();
            Wood = PM("Wood", 0.45f, 0.6f, 0.05f);
            Slick = PM("Slick", 0.15f, 0.2f, 0.05f);
            Rubber = PM("Rubber", 0.6f, 0.8f, 0.85f, PhysicsMaterialCombine.Maximum);
            Paper = PM("Paper", 0.6f, 0.7f, 0.1f);
            Metal = PM("Metal", 0.3f, 0.4f, 0.15f);
            Felt = PM("Felt", 0.6f, 0.75f, 0f);
            GlassPhys = PM("Glass", 0.3f, 0.4f, 0.1f);
        }

        static PhysicsMaterial PM(string n, float dyn, float stat, float bounce,
            PhysicsMaterialCombine bounceCombine = PhysicsMaterialCombine.Average)
        {
            return new PhysicsMaterial(n)
            {
                dynamicFriction = dyn, staticFriction = stat, bounciness = bounce, bounceCombine = bounceCombine
            };
        }

        public static Material Mat(Color c)
        {
            EnsureShared();
            if (!matCache.TryGetValue(c, out var m) || !m)
            {
                m = new Material(baseMat) { name = "Lit " + ColorUtility.ToHtmlStringRGB(c) };
                m.SetColor("_BaseColor", c);
                matCache[c] = m;
            }
            return m;
        }

        public static Material GlassMat { get { EnsureShared(); return glassMat; } }
        public static Material EmissiveMat { get { EnsureShared(); return emissiveMat; } }

        // ------------------------------------------------------------------ primitives

        public GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Quaternion localRot,
            Vector3 scale, Material mat, PhysicsMaterial pm, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (!collider) { Object.DestroyImmediate(col); col = null; }
            else if (type == PrimitiveType.Cylinder)
            {
                // Unity's cylinder ships with a capsule collider, which can't stand or stack. Use a convex mesh.
                Object.DestroyImmediate(col);
                var mc = go.AddComponent<MeshCollider>();
                mc.convex = true;
                col = mc;
            }
            if (col) col.sharedMaterial = pm;
            go.transform.SetParent(parent ? parent : root, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Adds a rigidbody. Pose and scale must already be set (interpolation overwrites later moves).</summary>
        public static Rigidbody Body(GameObject go, float mass)
        {
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(mass, 0.001f);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.solverIterations = 16;
            rb.solverVelocityIterations = 4;
            rb.sleepThreshold = 0.0005f;
            rb.maxDepenetrationVelocity = 0.5f;
            // So the fast continuous-collision projectiles can't tunnel through thin pieces.
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            return rb;
        }

        public TargetPiece Target(GameObject go)
        {
            var t = go.AddComponent<TargetPiece>();
            targets.Add(t);
            return t;
        }

        Transform Holder(string name, Vector3 pos, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        public GameObject Box(string name, Vector3 pos, Vector3 size, Color col, float density = 0f,
            PhysicsMaterial pm = null, float yaw = 0f, Transform parent = null)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, pos, Quaternion.Euler(0f, yaw, 0f), size, Mat(col), pm ?? Wood);
            if (density > 0f) Body(go, density * size.x * size.y * size.z);
            return go;
        }

        /// <summary>A static book lying flat (or a stack), its bottom on the mat at pos.</summary>
        public GameObject Book(Vector3 pos, Vector3 size, Color col, float yaw = 0f)
        {
            var b = Box("Book", new Vector3(pos.x, pos.y + size.y * 0.5f, pos.z), size, col, 0f, Wood, yaw);
            // pages strip on one side for a bit of character
            Prim(PrimitiveType.Cube, "Pages", b.transform, new Vector3(0.02f, 0f, 0f), Quaternion.identity,
                new Vector3(0.97f, 0.8f, 1.004f), Mat(Palette.Cream), null, false);
            return b;
        }

        // ------------------------------------------------------------------ the mat

        public void BuildMat()
        {
            var b = Prim(PrimitiveType.Cube, "Board", root, new Vector3(0f, -MatThickness * 0.5f, 0f), Quaternion.identity,
                new Vector3(MatWidth, MatThickness, MatDepth), Mat(Palette.MatGreen), Felt);
            board = b.GetComponent<Collider>();
            // Cutting-mat grid lines (thin raised strips so they never z-fight with the surface).
            var lineMat = Mat(Palette.MatLine);
            for (float x = -MatWidth * 0.5f + 0.025f; x < MatWidth * 0.5f; x += 0.05f)
                Prim(PrimitiveType.Cube, "GridX", root, new Vector3(x, 0.0005f, 0f), Quaternion.identity,
                    new Vector3(0.002f, 0.001f, MatDepth - 0.02f), lineMat, null, false);
            for (float z = -MatDepth * 0.5f + 0.025f; z < MatDepth * 0.5f; z += 0.05f)
                Prim(PrimitiveType.Cube, "GridZ", root, new Vector3(0f, 0.0005f, z), Quaternion.identity,
                    new Vector3(MatWidth - 0.02f, 0.001f, 0.002f), lineMat, null, false);
        }

        // ------------------------------------------------------------------ classic pieces

        /// <summary>A run of dominoes growing in size, heading along yaw (0 = away from the player).</summary>
        public Transform DominoRun(Vector3 start, int count, float h0, float growth = 1.12f, float spacing = 0.7f, float yaw = 0f)
        {
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 p = start;
            float h = h0;
            Transform last = null;
            for (int i = 0; i < count; i++)
            {
                var d = Box("Domino" + i, new Vector3(p.x, h * 0.5f, p.z), new Vector3(h * 0.55f, h, h * 0.16f),
                    i % 2 == 0 ? Palette.Coral : Palette.White, 2000f, Slick, yaw);
                last = d.transform;
                if (i < count - 1) { p += dir * (h * spacing); h *= growth; }
            }
            return last;
        }

        public void BlockTower(Vector3 center, int layers = 6, float density = 500f)
        {
            const float bh = 0.018f;
            for (int layer = 0; layer < layers; layer++)
            {
                bool alongZ = layer % 2 == 0;
                for (int k = -1; k <= 1; k++)
                {
                    var pos = new Vector3(center.x + (alongZ ? k * 0.03f : 0f), bh * 0.5f + layer * bh,
                        center.z + (alongZ ? 0f : k * 0.03f));
                    var size = alongZ ? new Vector3(0.029f, bh, 0.09f) : new Vector3(0.09f, bh, 0.029f);
                    Target(Box($"Block{layer}_{k + 1}", pos, size, Palette.Wood, density, Wood));
                }
            }
        }

        public const float CanR = 0.024f, CanH = 0.07f;

        public GameObject Can(Vector3 pos, Color col, bool lying = false, float yaw = 0f, bool target = true)
        {
            var rot = lying ? Quaternion.Euler(0f, yaw, 90f) : Quaternion.Euler(0f, yaw, 0f);
            float y = lying ? CanR : CanH * 0.5f;
            var go = Prim(PrimitiveType.Cylinder, "Can", null, new Vector3(pos.x, pos.y + y, pos.z), rot,
                new Vector3(CanR * 2f, CanH * 0.5f, CanR * 2f), Mat(col), Metal);
            // silver rims
            Prim(PrimitiveType.Cylinder, "Rim", go.transform, new Vector3(0f, 0.985f, 0f), Quaternion.identity,
                new Vector3(1.03f, 0.05f, 1.03f), Mat(Palette.Steel), null, false);
            Body(go, 80f * Mathf.PI * CanR * CanR * CanH);  // light empty can, ~10 g
            if (target) Target(go);
            return go;
        }

        public void CanPyramid(Vector3 center, int baseCount = 3)
        {
            Color[] cols = { Palette.Coral, Palette.Teal, Palette.Yellow, Palette.Blue, Palette.Purple, Palette.Green };
            int c = 0;
            for (int row = 0; row < baseCount; row++)
            {
                int n = baseCount - row;
                for (int i = 0; i < n; i++)
                {
                    float x = center.x + (i - (n - 1) * 0.5f) * (CanR * 2f + 0.004f);
                    Can(new Vector3(x, row * CanH, center.z), cols[c++ % cols.Length]);
                }
            }
        }

        /// <summary>Static ruler ramp from top to bottom (surface points), with side rails and a support.</summary>
        public GameObject Ramp(Vector3 top, Vector3 bottom, float width = 0.07f, Transform parent = null, string name = "Ramp")
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent ? parent : root, false);
            Vector3 d = bottom - top;
            float len = d.magnitude;
            var rot = Quaternion.LookRotation(d / len, Vector3.up);
            Vector3 mid = (top + bottom) * 0.5f;
            Prim(PrimitiveType.Cube, "Plank", holder, mid - rot * Vector3.up * 0.003f, rot,
                new Vector3(width, 0.006f, len), Mat(Palette.Yellow), Wood);
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, "Rail", holder, mid + rot * new Vector3(s * (width * 0.5f + 0.003f), 0.006f, 0f), rot,
                    new Vector3(0.006f, 0.018f, len), Mat(Palette.Orange), Slick);
            float supportH = top.y - 0.006f;
            if (supportH > 0.005f)
            {
                Vector3 flat = new Vector3(d.x, 0f, d.z).normalized;
                Prim(PrimitiveType.Cube, "Support", holder, new Vector3(top.x, supportH * 0.5f, top.z) + flat * 0.012f,
                    Quaternion.LookRotation(flat), new Vector3(width, supportH, 0.02f), Mat(Palette.Charcoal), Wood);
            }
            float lowH = bottom.y - 0.006f;
            if (lowH > 0.005f)
            {
                Vector3 flat = new Vector3(d.x, 0f, d.z).normalized;
                Prim(PrimitiveType.Cube, "Leg", holder, new Vector3(bottom.x, lowH * 0.5f, bottom.z) - flat * 0.015f,
                    Quaternion.LookRotation(flat), new Vector3(width, lowH, 0.012f), Mat(Palette.Charcoal), Wood);
            }
            return holder.gameObject;
        }

        // ------------------------------------------------------------------ mechanics

        /// <summary>
        /// Pencil seesaw along x with the left end raised. Hitting the left end launches the load on the right end
        /// along launchVelocity (mat space).
        /// </summary>
        public Rigidbody Seesaw(Vector3 pivot, float length, Vector3 launchVelocity)
        {
            const float pencilR = 0.006f, plankT = 0.006f;
            float tilt = Mathf.Asin((pencilR * 2f + plankT * 0.5f) / (length * 0.5f)) * Mathf.Rad2Deg;
            Prim(PrimitiveType.Cylinder, "Pencil", null, new Vector3(pivot.x, pencilR, pivot.z), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(pencilR * 2f, 0.05f, pencilR * 2f), Mat(Palette.Yellow), Wood);
            Prim(PrimitiveType.Cylinder, "PencilTip", null, new Vector3(pivot.x, pencilR, pivot.z + 0.054f), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(pencilR * 1.2f, 0.004f, pencilR * 1.2f), Mat(Palette.Pink), null, false);

            var rot = Quaternion.Euler(0f, 0f, -tilt); // left end up
            var centre = new Vector3(pivot.x, pencilR * 2f + plankT * 0.5f, pivot.z);
            var plank = Prim(PrimitiveType.Cube, "Ruler", null, centre, rot, new Vector3(length, plankT, 0.035f), Mat(Palette.Blue), Wood);
            // a bright pad marks the end you should hit
            Prim(PrimitiveType.Cube, "HitPad", plank.transform, new Vector3(-0.42f, 0.6f, 0f), Quaternion.identity,
                new Vector3(0.16f, 0.4f, 0.9f), Mat(Palette.Yellow), null, false);
            var rb = Body(plank, 0.02f);
            var hj = plank.AddComponent<HingeJoint>();
            hj.autoConfigureConnectedAnchor = false;
            Vector3 pivotWorld = root.TransformPoint(new Vector3(pivot.x, pencilR * 2f, pivot.z));
            hj.anchor = plank.transform.InverseTransformPoint(pivotWorld);
            hj.connectedAnchor = pivotWorld;
            hj.axis = plank.transform.InverseTransformDirection(root.forward);
            hj.useLimits = true;
            hj.limits = new JointLimits { min = -2f * tilt - 4f, max = 2f * tilt + 4f };

            // the load: a rubber block on the low end
            float along = length * 0.5f - 0.02f;
            Vector3 loadPos = centre + rot * new Vector3(along, plankT * 0.5f + 0.011f, 0f);
            var load = Prim(PrimitiveType.Cube, "Load", null, loadPos, rot, Vector3.one * 0.022f, Mat(Palette.Purple), Felt);
            var lrb = Body(load, 0.01f);
            var launcher = plank.AddComponent<SeesawLauncher>();
            launcher.load = lrb;
            launcher.launchVelocityWorld = root.TransformDirection(launchVelocity);
            return rb;
        }

        public DeskFan Fan(Vector3 pos, float yaw, float reach = 0.42f, float width = 0.18f, float height = 0.22f, float strength = 5f)
        {
            var h = Holder("Fan", pos, yaw);
            Prim(PrimitiveType.Cylinder, "Base", h, new Vector3(0f, 0.006f, 0f), Quaternion.identity,
                new Vector3(0.08f, 0.006f, 0.08f), Mat(Palette.Charcoal), Metal);
            Prim(PrimitiveType.Cube, "Neck", h, new Vector3(0f, 0.045f, -0.005f), Quaternion.identity,
                new Vector3(0.012f, 0.08f, 0.012f), Mat(Palette.Steel), Metal);
            var head = new GameObject("Head").transform;
            head.SetParent(h, false);
            head.localPosition = new Vector3(0f, 0.09f, 0f);
            Prim(PrimitiveType.Cylinder, "Motor", head, new Vector3(0f, 0f, -0.016f), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.04f, 0.014f, 0.04f), Mat(Palette.Teal), Metal);
            Prim(PrimitiveType.Cylinder, "Ring", head, new Vector3(0f, 0f, 0.002f), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.11f, 0.0015f, 0.11f), Mat(Palette.Steel), null, false).transform.localScale = new Vector3(0.11f, 0.0015f, 0.11f);
            var blades = new GameObject("Blades").transform;
            blades.SetParent(head, false);
            blades.localPosition = new Vector3(0f, 0f, 0.006f);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, 0f, i * 90f);
                Prim(PrimitiveType.Cube, "Blade", blades, q * new Vector3(0f, 0.026f, 0f), q * Quaternion.Euler(0f, 25f, 0f),
                    new Vector3(0.022f, 0.042f, 0.002f), Mat(Palette.White), null, false);
            }
            Prim(PrimitiveType.Sphere, "Hub", blades, Vector3.zero, Quaternion.identity, Vector3.one * 0.016f, Mat(Palette.Coral), null, false);

            var wind = new GameObject("Wind");
            wind.transform.SetParent(h, false);
            wind.transform.localPosition = new Vector3(0f, height * 0.5f, reach * 0.5f + 0.03f);
            var bc = wind.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(width, height, reach);
            var fan = wind.AddComponent<DeskFan>();
            fan.strength = strength;
            fan.blades = blades;
            fan.reach = reach;
            for (int i = 0; i < 5; i++)
            {
                var s = Prim(PrimitiveType.Cube, "Breeze", wind.transform,
                    new Vector3(Random.Range(-0.4f, 0.4f) * width, Random.Range(-0.1f, 0.25f) * height, 0f),
                    Quaternion.identity, Vector3.one * 0.002f, GlassMat, null, false);
                fan.streaks.Add(s.transform);
            }
            return fan;
        }

        /// <summary>Stapler spring pad. launchLocal is relative to the stapler (z = its forward).</summary>
        public SpringPad Stapler(Vector3 pos, float yaw, Vector3 launchLocal)
        {
            var h = Holder("Stapler", pos, yaw);
            Prim(PrimitiveType.Cube, "Base", h, new Vector3(0f, 0.007f, 0f), Quaternion.identity,
                new Vector3(0.05f, 0.014f, 0.15f), Mat(Palette.Charcoal), Metal);
            var arm = Prim(PrimitiveType.Cube, "Arm", h, new Vector3(0f, 0.026f, -0.004f), Quaternion.identity,
                new Vector3(0.046f, 0.022f, 0.14f), Mat(Palette.Coral), Rubber);
            Prim(PrimitiveType.Cube, "Strip", arm.transform, new Vector3(0f, 0.52f, 0.35f), Quaternion.identity,
                new Vector3(0.7f, 0.06f, 0.25f), Mat(Palette.Steel), null, false);
            Prim(PrimitiveType.Cylinder, "Spring", h, new Vector3(0f, 0.016f, -0.06f), Quaternion.identity,
                new Vector3(0.012f, 0.006f, 0.012f), Mat(Palette.Steel), null, false);
            var pad = arm.AddComponent<SpringPad>();
            pad.launchVelocityLocal = launchLocal;
            pad.animTarget = arm.transform;
            return pad;
        }

        public GameObject Mug(Vector3 pos, Color col, float yaw = 0f, bool breakable = true)
        {
            var mug = Holder("Mug", pos + new Vector3(0f, 0.04f, 0f), yaw).gameObject;
            Prim(PrimitiveType.Cylinder, "Body", mug.transform, Vector3.zero, Quaternion.identity,
                new Vector3(0.06f, 0.04f, 0.06f), Mat(col), Wood);
            Prim(PrimitiveType.Cylinder, "Coffee", mug.transform, new Vector3(0f, 0.0405f, 0f), Quaternion.identity,
                new Vector3(0.05f, 0.0008f, 0.05f), Mat(new Color32(0x6B, 0x3E, 0x26, 0xFF)), null, false);
            Prim(PrimitiveType.Cube, "Handle", mug.transform, new Vector3(0.036f, 0f, 0f), Quaternion.identity,
                new Vector3(0.012f, 0.045f, 0.018f), Mat(col), Wood);
            Body(mug, 0.12f);
            Target(mug);
            if (breakable) mug.AddComponent<Breakable>().breakSpeed = 1.6f;
            return mug;
        }

        /// <summary>Newton's cradle with its row running away from the player (+z).</summary>
        public NewtonsCradle Cradle(Vector3 center, int n = 5)
        {
            const float r = 0.012f, L = 0.065f, topY = 0.095f, halfW = 0.03f;
            float spacing = r * 2f + 0.0004f;
            float rowLen = (n - 1) * spacing;
            var h = Holder("Cradle", center, 0f);
            Prim(PrimitiveType.Cube, "Base", h, new Vector3(0f, 0.004f, 0f), Quaternion.identity,
                new Vector3(halfW * 2f + 0.02f, 0.008f, rowLen + 0.05f), Mat(Palette.Charcoal), Wood);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                    Prim(PrimitiveType.Cube, "Post", h, new Vector3(sx * halfW, topY * 0.5f + 0.004f, sz * (rowLen * 0.5f + 0.02f)),
                        Quaternion.identity, new Vector3(0.005f, topY, 0.005f), Mat(Palette.Steel), Metal);
                Prim(PrimitiveType.Cube, "Bar", h, new Vector3(sx * halfW, topY + 0.004f, 0f), Quaternion.identity,
                    new Vector3(0.005f, 0.005f, rowLen + 0.045f), Mat(Palette.Steel), Metal);
            }

            var balls = new Rigidbody[n];
            var rest = new Vector3[n];
            var strings = new Transform[n * 2];
            var tops = new Vector3[n * 2];
            for (int i = 0; i < n; i++)
            {
                float z = -rowLen * 0.5f + i * spacing;
                var ball = Prim(PrimitiveType.Sphere, "Ball" + i, h, new Vector3(0f, topY - L, z), Quaternion.identity,
                    Vector3.one * r * 2f, Mat(Palette.Steel), Metal);
                var rb = Body(ball, 0.03f);
                rb.angularDamping = 0.5f;
                rb.linearDamping = 0.02f;
                if (i > 0 && i < n - 1) rb.isKinematic = true;
                else
                {
                    var hj = ball.AddComponent<HingeJoint>();
                    hj.autoConfigureConnectedAnchor = false;
                    Vector3 pivotWorld = h.TransformPoint(new Vector3(0f, topY, z));
                    hj.anchor = ball.transform.InverseTransformPoint(pivotWorld);
                    hj.connectedAnchor = pivotWorld;
                    hj.axis = ball.transform.InverseTransformDirection(h.right);
                }
                balls[i] = rb;
                rest[i] = ball.transform.position;
                for (int s = 0; s < 2; s++)
                {
                    tops[i * 2 + s] = h.TransformPoint(new Vector3((s == 0 ? -1 : 1) * halfW, topY + 0.004f, z));
                    strings[i * 2 + s] = Prim(PrimitiveType.Cylinder, "String", root, Vector3.zero, Quaternion.identity,
                        Vector3.one * 0.001f, Mat(Palette.Charcoal), null, false).transform;
                }
            }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    Physics.IgnoreCollision(balls[i].GetComponent<Collider>(), balls[j].GetComponent<Collider>());

            var nc = h.gameObject.AddComponent<NewtonsCradle>();
            nc.balls = balls;
            nc.restPos = rest;
            nc.axisDir = h.forward;
            nc.strings = strings;
            nc.stringTops = tops;
            return nc;
        }

        public Balloon Balloon(Vector3 anchor, float height, Color col)
        {
            Prim(PrimitiveType.Cube, "Weight", null, anchor + new Vector3(0f, 0.006f, 0f), Quaternion.identity,
                new Vector3(0.02f, 0.012f, 0.02f), Mat(Palette.Charcoal), Wood);
            var ball = Prim(PrimitiveType.Sphere, "Balloon", null, anchor + Vector3.up * height, Quaternion.identity,
                new Vector3(0.06f, 0.07f, 0.06f), Mat(col), Rubber);
            Prim(PrimitiveType.Sphere, "Knot", ball.transform, new Vector3(0f, -0.52f, 0f), Quaternion.identity,
                new Vector3(0.15f, 0.12f, 0.15f), Mat(col), null, false);
            var rb = Body(ball, 0.004f);
            rb.useGravity = false;
            rb.linearDamping = 3f;
            rb.angularDamping = 2f;
            var b = ball.AddComponent<Balloon>();
            b.anchorWorld = root.TransformPoint(anchor + new Vector3(0f, 0.012f, 0f));
            b.stringLength = height - 0.045f;
            b.stringVisual = Prim(PrimitiveType.Cylinder, "String", null, anchor, Quaternion.identity, Vector3.one * 0.001f,
                Mat(Palette.White), null, false).transform;
            ball.AddComponent<Windable>().factor = 0.08f; // sways in the breeze without being blown away
            var tp = Target(ball);
            tp.moveThreshold = 100f;  // balloons drift; they only count once popped
            tp.angleThreshold = 360f;
            return b;
        }

        /// <summary>Desk lamp standing at basePos whose pull-chain bead hangs at beadPos.</summary>
        public LampSwitch Lamp(Vector3 basePos, Vector3 beadPos)
        {
            Vector3 toBead = new Vector3(beadPos.x - basePos.x, 0f, beadPos.z - basePos.z);
            float reachLen = toBead.magnitude;
            var h = Holder("Lamp", basePos, Quaternion.LookRotation(toBead.normalized).eulerAngles.y);
            const float poleH = 0.2f;
            Prim(PrimitiveType.Cylinder, "LampBase", h, new Vector3(0f, 0.008f, 0f), Quaternion.identity,
                new Vector3(0.07f, 0.008f, 0.07f), Mat(Palette.Charcoal), Metal);
            Prim(PrimitiveType.Cube, "Pole", h, new Vector3(0f, poleH * 0.5f + 0.016f, 0f), Quaternion.identity,
                new Vector3(0.01f, poleH, 0.01f), Mat(Palette.Steel), Metal);
            Prim(PrimitiveType.Cube, "Arm", h, new Vector3(0f, poleH + 0.016f, reachLen * 0.5f), Quaternion.identity,
                new Vector3(0.01f, 0.01f, reachLen + 0.01f), Mat(Palette.Steel), Metal);
            float shadeY = poleH + 0.005f;
            Prim(PrimitiveType.Cylinder, "Shade", h, new Vector3(0f, shadeY, reachLen), Quaternion.identity,
                new Vector3(0.075f, 0.022f, 0.075f), Mat(Palette.Coral), Metal);
            var bulb = Prim(PrimitiveType.Sphere, "Bulb", h, new Vector3(0f, shadeY - 0.026f, reachLen), Quaternion.identity,
                Vector3.one * 0.032f, Mat(Palette.Steel), null, false);
            var lightGO = new GameObject("Light");
            lightGO.transform.SetParent(h, false);
            lightGO.transform.localPosition = new Vector3(0f, shadeY - 0.04f, reachLen);
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 0.5f;
            light.intensity = 2f;
            light.color = new Color(1f, 0.85f, 0.55f);
            light.enabled = false;

            float chainTop = shadeY - 0.02f;
            float chainLen = chainTop - beadPos.y;
            Prim(PrimitiveType.Cylinder, "Chain", null, new Vector3(beadPos.x, beadPos.y + chainLen * 0.5f, beadPos.z), Quaternion.identity,
                new Vector3(0.002f, chainLen * 0.5f, 0.002f), Mat(Palette.Steel), null, false);
            var bead = Prim(PrimitiveType.Sphere, "PullBead", null, beadPos, Quaternion.identity, Vector3.one * 0.014f,
                Mat(Palette.Yellow), null);
            var sc = bead.GetComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 1f; // 14 mm trigger: generous
            var sw = bead.AddComponent<LampSwitch>();
            sw.bulb = bulb.GetComponent<Renderer>();
            sw.onMaterial = EmissiveMat;
            sw.lamp = light;
            lamps.Add(sw);
            return sw;
        }

        public BinGoal Bin(Vector3 pos, float radius, float height, BinFilter filter, Color col)
        {
            var h = Holder("Bin", pos, 0f);
            const int segs = 16;
            float segW = 2f * Mathf.PI * radius / segs * 1.15f;
            for (int i = 0; i < segs; i++)
            {
                float a = i * 360f / segs;
                var q = Quaternion.Euler(0f, a, 0f);
                Prim(PrimitiveType.Cube, "Wall", h, q * new Vector3(0f, height * 0.5f, radius), q,
                    new Vector3(segW, height, 0.005f), Mat(i % 2 == 0 ? col : Color.Lerp(col, Color.white, 0.25f)), Slick);
            }
            Prim(PrimitiveType.Cylinder, "Bottom", h, new Vector3(0f, 0.002f, 0f), Quaternion.identity,
                new Vector3(radius * 2f, 0.002f, radius * 2f), Mat(Color.Lerp(col, Color.black, 0.3f)), Felt);
            var goal = new GameObject("Goal");
            goal.transform.SetParent(h, false);
            goal.transform.localPosition = new Vector3(0f, height * 0.35f, 0f);
            var bc = goal.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(radius * 1.3f, height * 0.6f, radius * 1.3f);
            var g = goal.AddComponent<BinGoal>();
            g.filter = filter;
            bins.Add(g);
            return g;
        }

        /// <summary>Breakable glass vase or cup (a target).</summary>
        public GameObject Glass(Vector3 pos, float radius = 0.022f, float height = 0.09f)
        {
            var go = Prim(PrimitiveType.Cylinder, "Glass", null, new Vector3(pos.x, pos.y + height * 0.5f, pos.z), Quaternion.identity,
                new Vector3(radius * 2f, height * 0.5f, radius * 2f), GlassMat, GlassPhys);
            Body(go, 0.04f);
            Target(go);
            go.AddComponent<Breakable>().breakSpeed = 0.85f;
            return go;
        }

        /// <summary>House of cards: each storey is two standing cards with one lying on top.</summary>
        public void CardHouse(Vector3 center, int storeys = 2)
        {
            const float w = 0.063f, ch = 0.088f, t = 0.003f, gap = 0.028f;
            for (int s = 0; s < storeys; s++)
            {
                float y0 = center.y + s * (ch + t);
                for (int k = -1; k <= 1; k += 2)
                {
                    var c = Box("Card", new Vector3(center.x + k * gap, y0 + ch * 0.5f, center.z), new Vector3(t, ch, w),
                        k < 0 ? Palette.White : Palette.Cream, 0f, Paper);
                    Body(c, 0.0025f);
                    c.AddComponent<Dormant>();
                    Target(c);
                }
                var top = Box("Card", new Vector3(center.x, y0 + ch + t * 0.5f, center.z), new Vector3(gap * 2f + 0.012f, t, w),
                    Palette.Coral, 0f, Paper);
                Body(top, 0.0025f);
                top.AddComponent<Dormant>();
                Target(top);
            }
        }

        public void FileStack(Vector3 center, int count)
        {
            const float fh = 0.012f;
            Color[] cols = { Palette.Blue, Palette.Yellow, Palette.Coral, Palette.Teal, Palette.Purple };
            for (int i = 0; i < count; i++)
            {
                var pos = new Vector3(center.x + Random.Range(-0.004f, 0.004f), center.y + fh * 0.5f + i * fh,
                    center.z + Random.Range(-0.004f, 0.004f));
                Target(Box("Folder", pos, new Vector3(0.085f, fh, 0.062f), cols[i % cols.Length], 600f, Paper, Random.Range(-6f, 6f)));
            }
        }

        // ------------------------------------------------------------------ tinker pieces

        public GameObject TinkerPiece(PieceKind kind, Vector3 pos, float yaw, bool allowSnap)
        {
            if (allowSnap)
            {
                foreach (var s in snaps)
                {
                    if (s.kind != kind) continue;
                    var d = s.pos - pos;
                    d.y = 0f;
                    if (d.magnitude < 0.07f) { pos = s.pos; yaw = s.yaw; break; }
                }
            }
            GameObject go;
            switch (kind)
            {
                case PieceKind.Ramp:
                    var h = Holder("TinkerRamp", pos, yaw);
                    Ramp(new Vector3(0f, 0.11f, -0.08f), new Vector3(0f, 0.058f, 0.08f), 0.07f, h, "Ramp");
                    go = h.gameObject;
                    break;
                case PieceKind.Domino:
                    go = Box("TinkerDomino", new Vector3(pos.x, 0.03f, pos.z), new Vector3(0.033f, 0.06f, 0.01f), Palette.Purple, 2000f, Slick, yaw);
                    break;
                default:
                    go = Book(pos, new Vector3(0.12f, 0.04f, 0.085f), Palette.Green, yaw);
                    go.name = "TinkerBook";
                    break;
            }
            var tp = go.AddComponent<TinkerPiece>();
            tp.kind = kind;
            tp.localPos = pos;
            tp.yaw = yaw;
            return go;
        }

        public static string PieceIcon(PieceKind k) =>
            k == PieceKind.Ramp ? "piece_ramp" : k == PieceKind.Domino ? "piece_domino" : "piece_book";
    }
}
