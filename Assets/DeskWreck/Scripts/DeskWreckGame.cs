using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace DeskWreck
{
    /// <summary>
    /// Game flow: pick a level, place the mat on a real table, then flick throwables to wreck targets
    /// or land things in the bin. Stars and the throw-power option are saved on the device.
    /// </summary>
    public class DeskWreckGame : MonoBehaviour
    {
        [Header("Scene references")]
        public ARRaycastManager raycastManager;
        public ARPlaneManager planeManager;
        public Camera arCamera;
        public Material reticleMaterial;

        [Header("Throw tuning")]
        [Tooltip("Speed (m/s) added per screen-height-per-second of flick speed.")]
        public float speedPerScreenPerSec = 1.1f;
        public float baseSpeed = 0.8f;
        public float minSpeed = 1.2f;
        public float maxSpeed = 5.5f;
        [Tooltip("How much a sideways flick turns the throw (0 = ignore, 1 = follow the flick angle exactly).")]
        public float yawFollow = 0.6f;

        static readonly float[] PowerScale = { 0.8f, 1f, 1.25f };

        enum State { Menu, Placing, Playing, Result }

        State state = State.Menu;
        GameUI ui;
        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
        GameObject reticle;
        Pose placementPose;
        bool poseValid;

        bool hasPose;
        Pose levelPose;
        int levelIndex;
        LevelDef def;
        LevelKit kit;
        Transform levelRoot;

        readonly Dictionary<ProjectileType, int> ammo = new Dictionary<ProjectileType, int>();
        ProjectileType selected;
        int throwsUsed;
        float lastThrowTime;
        readonly List<GameObject> thrown = new List<GameObject>();
        int power = 1;

        bool pressValid;
        Vector2 pressStart;
        float pressStartTime;

        float wreck;
        bool chainShown;
        float goalTime = -1f;
        bool planesVisible = true;
        float planeTimer;

        const float BoardTop = LevelKit.MatThickness + 0.002f; // mat floats 2 mm above the AR plane: no z-fighting

        // ================================================================== lifecycle

        void Awake()
        {
            // Small objects (1-10 cm) need tighter physics settings than the defaults.
            Physics.defaultContactOffset = 0.002f;
            Physics.defaultSolverIterations = 12;
            Physics.defaultSolverVelocityIterations = 4;
            Physics.bounceThreshold = 0.3f;
            Physics.sleepThreshold = 0.0005f;
            Time.fixedDeltaTime = 1f / 90f;
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;

            if (!arCamera) arCamera = Camera.main;
            reticle = MakeReticle();
            reticle.SetActive(false);
            power = Mathf.Clamp(PlayerPrefs.GetInt("dw_power", 1), 0, 2);
            // The level list changed in v4: clear stars saved for the old levels.
            if (PlayerPrefs.GetInt("dw_levels_version", 0) != 4)
            {
                for (int i = 0; i < 16; i++) PlayerPrefs.DeleteKey("dw_stars_" + i);
                PlayerPrefs.SetInt("dw_levels_version", 4);
                PlayerPrefs.Save();
            }

            // AR planes live on their own layer: the camera never draws them (no grid or occlusion over the
            // game) and nothing in the game collides with them (a plane that ARCore nudges upward can't
            // shove the pieces around).
            planeLayer = LayerMask.NameToLayer("ARPlane");
            if (planeLayer >= 0)
            {
                arCamera.cullingMask &= ~(1 << planeLayer);
                for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(planeLayer, i, true);
            }

            ui = gameObject.AddComponent<GameUI>();
            ui.Init();
            ui.SetPower(power);
            ui.OnPlacingHome = ShowMenu;
            ui.OnHome = ShowMenu;
            ui.OnRetry = () => { if (hasPose) BuildLevel(); };
            ui.OnMove = BeginPlacing;
            ui.OnSelectProjectile = t => { if (ammo.TryGetValue(t, out int n) && n > 0) { selected = t; ui.UpdateAmmo(ammo, selected); } };
            ui.OnThrowPower = p => { power = p; PlayerPrefs.SetInt("dw_power", p); PlayerPrefs.Save(); };
            ui.OnResetStars = () =>
            {
                for (int i = 0; i < Levels.All.Count; i++) PlayerPrefs.DeleteKey("dw_stars_" + i);
                PlayerPrefs.Save();
                if (state == State.Menu) ShowMenu();
            };
            GameEvents.Toast += ui.Toast;
        }

        void OnDestroy() { if (ui) GameEvents.Toast -= ui.Toast; }

        void Start() => ShowMenu();

        void Update()
        {
            UpdatePlaneVisibility();
            if (ui.OptionsOpen) { pressValid = false; return; }
            switch (state)
            {
                case State.Placing: UpdatePlacing(); break;
                case State.Playing: UpdatePlaying(); break;
            }
        }

        // ================================================================== flow

        public static int GetStars(int i) => PlayerPrefs.GetInt("dw_stars_" + i, 0);

        void ShowMenu()
        {
            state = State.Menu;
            ClearLevel();
            reticle.SetActive(false);
            SetPlanesVisible(true);
            var levels = Levels.All;
            var stars = new int[levels.Count];
            for (int i = 0; i < stars.Length; i++) stars[i] = GetStars(i);
            ui.ShowMenu(levels, stars, StartLevel);
        }

        public void StartLevel(int index)
        {
            levelIndex = Mathf.Clamp(index, 0, Levels.All.Count - 1);
            def = Levels.All[levelIndex];
            if (hasPose) BuildLevel();
            else BeginPlacing();
        }

        void BeginPlacing()
        {
            ClearLevel();
            hasPose = false;
            state = State.Placing;
            SetPlanesVisible(true);
            ui.ShowPlacing(false);
        }

        /// <summary>Builds the current level at the saved pose and starts play.</summary>
        public void BuildLevel()
        {
            ClearLevel();
            levelRoot = new GameObject("Level").transform;
            levelRoot.SetPositionAndRotation(levelPose.position, levelPose.rotation);
            var content = new GameObject("Content").transform;
            content.SetParent(levelRoot, false);
            content.localPosition = new Vector3(0f, BoardTop, 0f);

            kit = new LevelKit(content);
            kit.BuildMat();
            def.build(kit);
            foreach (var t in kit.targets) t.Init();
            // Start everything asleep so towers and stacks stand perfectly still until something hits them.
            foreach (var rb in content.GetComponentsInChildren<Rigidbody>())
                if (!rb.isKinematic) rb.Sleep();

            ammo.Clear();
            foreach (var a in def.ammo) ammo[a.Key] = a.Value;
            selected = def.ammo[0].Key;
            throwsUsed = 0;
            wreck = 0f;
            chainShown = false;
            goalTime = -1f;
            pressValid = false;
            SetPlanesVisible(false);
            reticle.SetActive(false);

            state = State.Playing;
            ui.ShowHud(def, levelIndex, ammo, selected);
            ui.SetHint("Flick up to throw!");
        }

        void ClearLevel()
        {
            if (levelRoot) Destroy(levelRoot.gameObject);
            levelRoot = null;
            kit = null;
            foreach (var b in thrown) if (b) Destroy(b);
            thrown.Clear();
        }

        // ================================================================== placing

        void UpdatePlacing()
        {
            poseValid = FindPlacementPose(out placementPose);
            if (poseValid)
            {
                Vector3 away = placementPose.position - arCamera.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
                placementPose.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                reticle.SetActive(true);
                reticle.transform.SetPositionAndRotation(placementPose.position, placementPose.rotation);
            }
            else reticle.SetActive(false);
            ui.ShowPlacing(poseValid);

            var p = Pointer.current;
            if (poseValid && p != null && p.press.wasPressedThisFrame && !ui.IsOverUI(p.position.ReadValue()))
            {
                levelPose = placementPose;
                hasPose = true;
                BuildLevel();
            }
        }

        bool FindPlacementPose(out Pose pose)
        {
            pose = default;
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            if (raycastManager && raycastManager.Raycast(center, hits, TrackableType.PlaneWithinPolygon))
            {
                foreach (var h in hits)
                {
                    var plane = planeManager ? planeManager.GetPlane(h.trackableId) : null;
                    if (plane && plane.alignment != PlaneAlignment.HorizontalUp) continue;
                    pose = h.pose;
                    return true;
                }
            }
            // Fallback for testing without AR planes: any upward-facing collider.
            var ray = arCamera.ScreenPointToRay(center);
            if (Physics.Raycast(ray, out var hit, 10f) && hit.normal.y > 0.8f)
            {
                pose = new Pose(hit.point, Quaternion.identity);
                return true;
            }
            return false;
        }

        /// <summary>Preview of the mat: a see-through yellow panel with a bright outline and a front marker.</summary>
        GameObject MakeReticle()
        {
            var root = new GameObject("PlacementReticle");
            const float t = 0.01f, y = 0.008f;
            float w = LevelKit.MatWidth, d = LevelKit.MatDepth;
            GameObject Part(Vector3 pos, Vector3 size, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = pos;
                go.transform.localScale = size;
                go.GetComponent<Renderer>().sharedMaterial = mat;
                return go;
            }
            var fill = LevelKit.GlassMat ? new Material(LevelKit.GlassMat) : reticleMaterial;
            if (fill != reticleMaterial) fill.SetColor("_BaseColor", new Color(1f, 0.79f, 0.24f, 0.28f));
            Part(new Vector3(0f, 0.004f, 0f), new Vector3(w, 0.002f, d), fill);
            Part(new Vector3(0f, y, d * 0.5f), new Vector3(w + t, 0.004f, t), reticleMaterial);
            Part(new Vector3(0f, y, -d * 0.5f), new Vector3(w + t, 0.004f, t), reticleMaterial);
            Part(new Vector3(w * 0.5f, y, 0f), new Vector3(t, 0.004f, d), reticleMaterial);
            Part(new Vector3(-w * 0.5f, y, 0f), new Vector3(t, 0.004f, d), reticleMaterial);
            // arrow on the front edge pointing at the player
            var a = Part(new Vector3(-0.012f, y, -d * 0.5f - 0.025f), new Vector3(0.008f, 0.004f, 0.045f), reticleMaterial);
            a.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);
            var b = Part(new Vector3(0.012f, y, -d * 0.5f - 0.025f), new Vector3(0.008f, 0.004f, 0.045f), reticleMaterial);
            b.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            return root;
        }

        // ================================================================== playing

        void UpdatePlaying()
        {
            var p = Pointer.current;
            if (p != null)
            {
                Vector2 pos = p.position.ReadValue();
                if (p.press.wasPressedThisFrame)
                {
                    pressValid = goalTime < 0f && AmmoLeft() > 0 && !ui.IsOverUI(pos);
                    pressStart = pos;
                    pressStartTime = Time.unscaledTime;
                }
                if (p.press.wasReleasedThisFrame && pressValid)
                {
                    pressValid = false;
                    TryThrow(pressStart, pos, Time.unscaledTime - pressStartTime);
                }
            }

            if (kit == null) return;

            int wrecked = 0;
            float killY = levelRoot.position.y - 0.4f;
            foreach (var t in kit.targets)
            {
                if (!t || t.IsWrecked) wrecked++;
                // pieces knocked off the mat fall away (planes don't collide); clear them once well below the mat
                if (t && t.transform.position.y < killY) Destroy(t.gameObject);
            }
            wreck = kit.targets.Count > 0 ? (float)wrecked / kit.targets.Count : 0f;
            ui.SetWreckProgress(wreck, def);

            if (!chainShown && kit.chainEnd && Vector3.Angle(kit.chainEnd.transform.up, levelRoot.up) > 45f)
            {
                chainShown = true;
                GameEvents.RaiseToast("CHAIN!", Palette.Yellow);
            }

            for (int i = thrown.Count - 1; i >= 0; i--)
            {
                var b = thrown[i];
                if (!b) { thrown.RemoveAt(i); continue; }
                if (b.transform.position.y < levelPose.position.y - 3f) { Destroy(b); thrown.RemoveAt(i); }
            }

            if (goalTime < 0f && GoalMet()) goalTime = Time.time;
            if (goalTime >= 0f && Time.time - goalTime > 1.8f) { Finish(); return; }
            if (goalTime < 0f && AmmoLeft() == 0 && throwsUsed > 0 && Time.time - lastThrowTime > 2.5f && Settled())
                Finish();
        }

        bool GoalMet()
        {
            if (def.goal == GoalKind.Bin)
            {
                foreach (var b in kit.bins) if (b.Scored) return true;
                return false;
            }
            return wreck >= 0.999f;
        }

        int AmmoLeft()
        {
            int n = 0;
            foreach (var kv in ammo) n += kv.Value;
            return n;
        }

        bool Settled()
        {
            if (Time.time - lastThrowTime > 9f) return true;
            foreach (var rb in levelRoot.GetComponentsInChildren<Rigidbody>())
                if (!rb.isKinematic && !rb.IsSleeping() && rb.linearVelocity.sqrMagnitude > 0.0009f
                    && rb.position.y > levelRoot.position.y - 0.3f) return false;
            foreach (var b in thrown)
                if (b && b.TryGetComponent<Rigidbody>(out var rb) && !rb.IsSleeping() && rb.linearVelocity.sqrMagnitude > 0.0009f) return false;
            return true;
        }

        void TryThrow(Vector2 start, Vector2 end, float duration)
        {
            Vector2 d = end - start;
            if (d.y < Screen.height * 0.04f) return; // needs an upward flick
            if (!ammo.TryGetValue(selected, out int left) || left <= 0) return;

            duration = Mathf.Max(duration, 0.04f);
            float screensPerSec = d.magnitude / Screen.height / duration;
            float speed = Mathf.Clamp(baseSpeed + screensPerSec * speedPerScreenPerSec, minSpeed, maxSpeed)
                          * Projectiles.SpeedScale(selected) * PowerScale[power];
            float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg * yawFollow;

            Transform cam = arCamera.transform;
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * cam.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-4f) right = cam.right;
            dir = Quaternion.AngleAxis(-Projectiles.PitchUp(selected), right.normalized) * dir;

            Launch(selected, cam.position + cam.forward * 0.12f - cam.up * 0.03f, dir.normalized * speed);
        }

        /// <summary>Spawns a throwable and uses up one of that type. Also used by editor tests.</summary>
        public GameObject Launch(ProjectileType type, Vector3 position, Vector3 velocity)
        {
            if (!ammo.TryGetValue(type, out int left) || left <= 0) return null;
            var go = Projectiles.Spawn(type, position, velocity);
            thrown.Add(go);
            ammo[type] = left - 1;
            throwsUsed++;
            lastThrowTime = Time.time;
            if (ammo[type] == 0)
                foreach (var a in def.ammo) if (ammo[a.Key] > 0) { selected = a.Key; break; }
            ui.UpdateAmmo(ammo, selected);
            ui.SetHint("");
            return go;
        }

        void Finish()
        {
            state = State.Result;
            int stars;
            string detail;
            if (def.goal == GoalKind.Wreck)
            {
                stars = 0;
                foreach (var s in def.stars) if (wreck >= s - 0.0001f) stars++;
                detail = $"You wrecked {Mathf.RoundToInt(wreck * 100f)}% of the desk";
                if (chainShown) detail += "\nwith a chain reaction!";
            }
            else
            {
                bool success = GoalMet();
                stars = success ? (throwsUsed <= 1 ? 3 : throwsUsed <= 2 ? 2 : 1) : 0;
                detail = success
                    ? $"In the bin in {throwsUsed} throw{(throwsUsed == 1 ? "" : "s")}!"
                    : "Nothing landed in the bin this time.";
            }
            string title = stars == 3 ? "PERFECT!" : stars == 2 ? "GREAT JOB!" : stars == 1 ? "NICE ONE!" : "SO CLOSE!";
            if (stars > GetStars(levelIndex)) { PlayerPrefs.SetInt("dw_stars_" + levelIndex, stars); PlayerPrefs.Save(); }
            bool hasNext = levelIndex < Levels.All.Count - 1;
            ui.ShowResult(stars, title, detail, hasNext,
                () => { ui.HideResult(); BuildLevel(); },
                () => { ui.HideResult(); StartLevel(levelIndex + 1); },
                () => { ui.HideResult(); ShowMenu(); });
        }

        // ================================================================== planes

        int planeLayer = -1;

        void SetPlanesVisible(bool visible) => planesVisible = visible;

        void UpdatePlaneVisibility()
        {
            planeTimer -= Time.deltaTime;
            if (planeTimer > 0f) return;
            planeTimer = 0.2f;
            ApplyPlaneVisibility();
        }

        /// <summary>Moves newly found AR planes onto the hidden, non-colliding plane layer.</summary>
        void ApplyPlaneVisibility()
        {
            if (!planeManager) return;
            foreach (var plane in planeManager.trackables)
            {
                if (planeLayer >= 0 && plane.gameObject.layer != planeLayer)
                    foreach (var tr in plane.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = planeLayer;
                if (planeLayer < 0)
                    foreach (var r in plane.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
        }
    }
}
