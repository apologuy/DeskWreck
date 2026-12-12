using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeskWreck
{
    /// <summary>Lightweight event hub so mechanics can pop up toasts without knowing about the UI.</summary>
    public static class GameEvents
    {
        public static event Action<string, Color> Toast;
        public static void RaiseToast(string text, Color color) => Toast?.Invoke(text, color);
    }

    /// <summary>Marks a body the desk fan can push. Higher factor = lighter / more sail-like.</summary>
    public class Windable : MonoBehaviour
    {
        public float factor = 1f;
    }

    /// <summary>Thrown objects. Used by goals (bins, balloons, lamp) to tell throws apart from level pieces.</summary>
    public class Projectile : MonoBehaviour
    {
        public ProjectileType type;
    }

    /// <summary>Wind volume in front of a desk fan. Lives on the trigger collider; wind blows along its forward.</summary>
    public class DeskFan : MonoBehaviour
    {
        public float strength = 5f;      // acceleration (m/s²) for a Windable with factor 1
        public Transform blades;
        public readonly List<Transform> streaks = new List<Transform>();
        public float reach = 0.4f;

        float[] streakPhase;

        void Update()
        {
            if (blades) blades.Rotate(0f, 0f, 1400f * Time.deltaTime, Space.Self);
            if (streakPhase == null || streakPhase.Length != streaks.Count)
            {
                streakPhase = new float[streaks.Count];
                for (int i = 0; i < streakPhase.Length; i++) streakPhase[i] = i / (float)Mathf.Max(1, streakPhase.Length);
            }
            for (int i = 0; i < streaks.Count; i++)
            {
                streakPhase[i] = (streakPhase[i] + Time.deltaTime * 0.9f) % 1f;
                var p = streaks[i].localPosition;
                p.z = Mathf.Lerp(-reach * 0.45f, reach * 0.45f, streakPhase[i]);
                streaks[i].localPosition = p;
                float fade = Mathf.Sin(streakPhase[i] * Mathf.PI);
                streaks[i].localScale = new Vector3(0.002f, 0.002f, 0.05f * fade + 0.001f);
            }
        }

        void OnTriggerStay(Collider c)
        {
            var rb = c.attachedRigidbody;
            if (!rb || rb.isKinematic) return;
            var w = rb.GetComponent<Windable>();
            if (!w) return;
            rb.AddForce(transform.forward * strength * w.factor, ForceMode.Acceleration);
        }
    }

    /// <summary>Stapler spring: anything landing on top gets flung along a fixed, repeatable arc.</summary>
    public class SpringPad : MonoBehaviour
    {
        public Vector3 launchVelocityLocal = new Vector3(0f, 1.5f, 0.55f);
        public Transform animTarget;
        readonly Dictionary<Rigidbody, float> cooldown = new Dictionary<Rigidbody, float>();
        Vector3 baseScale;
        float squash;

        void Start() { if (animTarget) baseScale = animTarget.localScale; }

        void Update()
        {
            if (!animTarget || squash <= 0f) return;
            squash = Mathf.Max(0f, squash - Time.deltaTime * 4f);
            float s = 1f - 0.35f * Mathf.Sin(squash * Mathf.PI);
            animTarget.localScale = new Vector3(baseScale.x, baseScale.y * s, baseScale.z);
        }

        void OnCollisionEnter(Collision c)
        {
            var rb = c.rigidbody;
            if (!rb || rb.isKinematic) return;
            if (cooldown.TryGetValue(rb, out float t) && Time.time < t) return;
            float top = GetComponent<Collider>().bounds.max.y;
            if (rb.worldCenterOfMass.y < top - 0.004f) return;   // only things landing on top
            cooldown[rb] = Time.time + 0.4f;
            rb.linearVelocity = transform.TransformDirection(launchVelocityLocal);
            rb.angularVelocity *= 0.3f;
            squash = 1f;
            GameEvents.RaiseToast("BOING!", Palette.Teal);
        }
    }

    /// <summary>Seesaw: when the plank gets whacked, the load on the far end is launched on a fixed arc.</summary>
    public class SeesawLauncher : MonoBehaviour
    {
        public Rigidbody load;
        public Vector3 launchVelocityWorld;
        public float triggerAngularSpeed = 2.5f;
        bool fired;
        Rigidbody rb;

        float armTime;
        void Awake() { rb = GetComponent<Rigidbody>(); armTime = Time.time + 0.4f; }

        void FixedUpdate()
        {
            if (fired || !load || Time.time < armTime) return;
            if (rb.angularVelocity.magnitude < triggerAngularSpeed) return;
            fired = true;
            load.linearVelocity = launchVelocityWorld;
            load.angularVelocity = UnityEngine.Random.insideUnitSphere * 6f;
            GameEvents.RaiseToast("LAUNCH!", Palette.Purple);
        }
    }

    /// <summary>Helium balloon on a string. Pops when hit by a throw or anything fast, blasting nearby pieces.</summary>
    public class Balloon : MonoBehaviour
    {
        public Vector3 anchorWorld;
        public float stringLength = 0.12f;
        public float lift = 2.5f;
        public float popRadius = 0.13f;
        public float popStrength = 1.3f;
        public Transform stringVisual;
        Rigidbody rb;
        bool popped;

        void Awake() { rb = GetComponent<Rigidbody>(); }

        void FixedUpdate()
        {
            rb.AddForce(Vector3.up * lift, ForceMode.Acceleration);
            Vector3 d = rb.position - anchorWorld;
            float len = d.magnitude;
            if (len > stringLength)
            {
                Vector3 n = d / len;
                float vOut = Vector3.Dot(rb.linearVelocity, n);
                if (vOut > 0f) rb.linearVelocity -= n * vOut;
                rb.AddForce(-n * (len - stringLength) * 600f, ForceMode.Acceleration);
            }
        }

        void LateUpdate()
        {
            if (!stringVisual) return;
            Vector3 top = transform.position - Vector3.up * transform.lossyScale.y * 0.5f;
            Vector3 mid = (top + anchorWorld) * 0.5f;
            Vector3 dir = top - anchorWorld;
            stringVisual.position = mid;
            stringVisual.rotation = Quaternion.FromToRotation(Vector3.up, dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up);
            stringVisual.localScale = new Vector3(0.0015f, dir.magnitude * 0.5f, 0.0015f);
        }

        void OnCollisionEnter(Collision c)
        {
            if (popped) return;
            bool thrown = c.rigidbody && c.rigidbody.GetComponent<Projectile>();
            if (thrown || c.relativeVelocity.magnitude > 1.2f) Pop();
        }

        public void Pop()
        {
            if (popped) return;
            popped = true;
            var hit = new HashSet<Rigidbody>();
            foreach (var col in Physics.OverlapSphere(transform.position, popRadius))
            {
                var r = col.attachedRigidbody;
                if (!r || r == rb || !hit.Add(r)) continue;
                if (r.TryGetComponent<Dormant>(out var dz)) dz.Wake(Vector3.zero);
                if (r.isKinematic) continue;
                r.AddExplosionForce(popStrength, transform.position, popRadius, 0.2f, ForceMode.VelocityChange);
            }
            GameEvents.RaiseToast("POP!", Palette.Coral);
            if (stringVisual) Destroy(stringVisual.gameObject);
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Newton's cradle. The end balls swing on hinges; the middle ones stay put. When an end ball swings back
    /// into the row, its speed is handed to the ball at the other end, like the real toy.
    /// </summary>
    public class NewtonsCradle : MonoBehaviour
    {
        public Rigidbody[] balls;
        public Vector3[] restPos;       // world space
        public Vector3 axisDir;         // world direction of the row (first -> last)
        public Transform[] strings;     // two per ball
        public Vector3[] stringTops;    // world space, two per ball
        public float maxSpeed = 1.1f;
        public float keep = 0.9f;

        void FixedUpdate()
        {
            if (balls == null || balls.Length < 2) return;
            int last = balls.Length - 1;
            foreach (var b in new[] { balls[0], balls[last] })
                if (b.linearVelocity.magnitude > maxSpeed) b.linearVelocity = b.linearVelocity.normalized * maxSpeed;

            var first = balls[0];
            var end = balls[last];
            float v0 = Vector3.Dot(first.linearVelocity, axisDir);
            float d0 = Vector3.Dot(first.position - restPos[0], axisDir);
            if (v0 > 0.05f && d0 >= -0.0015f) Transfer(first, end, 0);

            float vE = Vector3.Dot(end.linearVelocity, axisDir);
            float dE = Vector3.Dot(end.position - restPos[last], axisDir);
            if (vE < -0.05f && dE <= 0.0015f) Transfer(end, first, last);
        }

        void Transfer(Rigidbody from, Rigidbody to, int fromIndex)
        {
            Vector3 v = from.linearVelocity;
            from.linearVelocity = Vector3.zero;
            from.angularVelocity = Vector3.zero;
            from.position = restPos[fromIndex];
            to.linearVelocity = v * keep;
            to.WakeUp();
        }

        void LateUpdate()
        {
            if (strings == null) return;
            for (int i = 0; i < strings.Length; i++)
            {
                var ball = balls[i / 2].transform.position;
                var top = stringTops[i];
                var dir = ball - top;
                strings[i].position = (ball + top) * 0.5f;
                strings[i].rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                strings[i].localScale = new Vector3(0.001f, dir.magnitude * 0.5f, 0.001f);
            }
        }
    }

    /// <summary>Pull-chain bead of the desk lamp. Anything (except a thrown object) touching it switches the lamp on.</summary>
    public class LampSwitch : MonoBehaviour
    {
        public Renderer bulb;
        public Material onMaterial;
        public Light lamp;
        public bool IsOn { get; private set; }

        void OnTriggerEnter(Collider c)
        {
            if (IsOn) return;
            var rb = c.attachedRigidbody;
            if (!rb || rb.GetComponent<Projectile>()) return;
            IsOn = true;
            if (bulb && onMaterial) bulb.sharedMaterial = onMaterial;
            if (lamp) lamp.enabled = true;
            GameEvents.RaiseToast("LIGHTS ON!", Palette.Yellow);
        }
    }

    public enum BinFilter { Projectile, Item }

    /// <summary>Marks a level object that counts when it lands in a bin.</summary>
    public class BinItem : MonoBehaviour { }

    /// <summary>Trigger inside a wastebasket.</summary>
    public class BinGoal : MonoBehaviour
    {
        public BinFilter filter;
        public bool Scored { get; private set; }

        void OnTriggerEnter(Collider c)
        {
            if (Scored) return;
            var rb = c.attachedRigidbody;
            if (!rb) return;
            bool ok = filter == BinFilter.Projectile ? rb.GetComponent<Projectile>() : rb.GetComponent<BinItem>();
            if (!ok) return;
            Scored = true;
            GameEvents.RaiseToast("IN THE BIN!", Palette.Teal);
        }
    }

    /// <summary>
    /// Keeps a fragile piece (like a playing card) frozen in place until something moving touches it,
    /// so card houses never collapse on their own. On waking it gets a share of the hit's speed.
    /// </summary>
    public class Dormant : MonoBehaviour
    {
        Rigidbody rb;
        bool awake;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.isKinematic = true;
        }

        void OnCollisionEnter(Collision c)
        {
            if (awake) return;
            var o = c.rigidbody;
            if (!o || o.isKinematic) return;
            float share = o.mass / (o.mass + rb.mass);
            Vector3 push = rb.worldCenterOfMass - c.GetContact(0).point;
            push = push.sqrMagnitude > 1e-8f ? push.normalized : Vector3.up;
            Wake(push * c.relativeVelocity.magnitude * share);
        }

        public void Wake(Vector3 velocity)
        {
            if (awake) return;
            awake = true;
            rb.isKinematic = false;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.linearVelocity = velocity;
            rb.WakeUp();
        }
    }

    /// <summary>Glass and ceramics: shatters into shards when hit hard enough.</summary>
    public class Breakable : MonoBehaviour
    {
        public float breakSpeed = 0.9f;
        public int shardCount = 9;
        bool broken;
        float armTime;

        void Start() { armTime = Time.time + 0.4f; }

        void OnCollisionEnter(Collision c)
        {
            if (broken || Time.time < armTime) return;
            if (c.relativeVelocity.magnitude >= breakSpeed) Break();
        }

        public void Break()
        {
            if (broken) return;
            broken = true;
            var rb = GetComponent<Rigidbody>();
            var rends = GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) { Destroy(gameObject); return; }
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            var mat = rends[0].sharedMaterial;
            float size = Mathf.Max(b.size.x, b.size.z);
            Vector3 baseVel = rb ? rb.linearVelocity : Vector3.zero;
            float shardMass = rb ? rb.mass / shardCount : 0.003f;

            for (int i = 0; i < shardCount; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                s.name = "Shard";
                s.transform.SetParent(transform.parent, true);
                Vector3 off = Vector3.Scale(UnityEngine.Random.insideUnitSphere * 0.45f, b.size);
                s.transform.position = b.center + off;
                s.transform.rotation = UnityEngine.Random.rotation;
                float sz = size * UnityEngine.Random.Range(0.22f, 0.4f);
                s.transform.localScale = new Vector3(sz, sz * UnityEngine.Random.Range(0.5f, 1.3f), Mathf.Max(0.003f, sz * 0.25f));
                s.GetComponent<Renderer>().sharedMaterial = mat;
                var srb = s.AddComponent<Rigidbody>();
                srb.mass = shardMass;
                srb.interpolation = RigidbodyInterpolation.Interpolate;
                srb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                srb.linearVelocity = baseVel * 0.5f + (off.sqrMagnitude > 1e-6f ? off.normalized : Vector3.up) * UnityEngine.Random.Range(0.3f, 0.8f) + Vector3.up * 0.3f;
                srb.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
            }
            GameEvents.RaiseToast("SMASH!", Palette.Coral);
            Destroy(gameObject);
        }
    }

    /// <summary>Simple glider: lift that grows with speed, nose follows the flight path, crumples on first hit.</summary>
    public class PaperPlaneFlight : MonoBehaviour
    {
        public float liftFactor = 0.85f;
        public float fullLiftSpeed = 2.2f;
        public float turnRate = 10f;
        bool crashed;
        Rigidbody rb;

        void Awake() { rb = GetComponent<Rigidbody>(); }

        void FixedUpdate()
        {
            if (crashed) return;
            Vector3 v = rb.linearVelocity;
            float s = v.magnitude;
            if (s < 0.2f) return;
            rb.AddForce(-Physics.gravity * liftFactor * Mathf.Clamp01(s / fullLiftSpeed), ForceMode.Acceleration);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(v, Vector3.up), turnRate * Time.fixedDeltaTime));
            rb.angularVelocity = Vector3.zero;
        }

        void OnCollisionEnter(Collision c) { crashed = true; }
    }
}
