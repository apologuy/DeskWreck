using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeskWreck
{
    /// <summary>Squishes a button face down while it's held.</summary>
    public class PressSquish : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float depth = 8f;
        RectTransform rt;
        Vector2 baseMin, baseMax;
        bool down;

        void Awake() { rt = (RectTransform)transform; baseMin = rt.offsetMin; baseMax = rt.offsetMax; }

        public void OnPointerDown(PointerEventData e)
        {
            if (down) return;
            down = true;
            rt.offsetMin = baseMin - new Vector2(0f, depth);
            rt.offsetMax = baseMax - new Vector2(0f, depth);
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) => Release();
        void OnDisable() => Release();

        void Release()
        {
            if (!down) return;
            down = false;
            rt.offsetMin = baseMin;
            rt.offsetMax = baseMax;
        }
    }

    /// <summary>
    /// All of DeskWreck's screens, built in code with uGUI + TextMeshPro.
    /// The canvas is always 1080 units wide (scaled by screen width), so layouts are designed for that width
    /// and stretch vertically to fit any phone shape. Everything sits inside the device's safe area.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public const float RefWidth = 1080f;

        TMP_FontAsset font;
        Sprite round, circle;
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        RectTransform safe, menuLayer, placingLayer, hudLayer, resultLayer, optionsLayer, toastLayer;
        RectTransform optionsCard, creditsCard;
        Rect lastSafeArea;
        Vector2Int lastScreen;

        // placing
        TMP_Text placingText;
        // hud
        TMP_Text hudTitle, hudObjective, hintText;
        Image hudTypeIcon, hudTypeBadge;
        RectTransform progressFill, progressRoot, trayRoot;
        readonly List<TrayItem> tray = new List<TrayItem>();
        // result
        TMP_Text resultTitle, resultDetail;
        readonly Image[] resultStars = new Image[3];
        RectTransform resultCard;
        GameObject nextButton;
        Action onResultRetry, onResultNext, onResultHome;
        // options
        readonly Image[] powerFaces = new Image[3];
        readonly TMP_Text[] powerLabels = new TMP_Text[3];
        TMP_Text resetLabel;
        float resetArmedUntil;

        public Action OnPlacingHome, OnHome, OnRetry, OnMove;
        public Action<ProjectileType> OnSelectProjectile;
        public Action<int> OnThrowPower;
        public Action OnResetStars;

        class TrayItem
        {
            public int key;
            public RectTransform root;
            public Image ring, face, icon;
            public TMP_Text count;
        }

        // ================================================================== setup

        public void Init()
        {
            font = Resources.Load<TMP_FontAsset>("UI/LilitaOne SDF");
            round = S("ui_round");
            circle = S("ui_circle");

            var go = new GameObject("DeskWreck UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefWidth, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f; // always 1080 units across, whatever the phone

            safe = NewRect("Safe", go.transform);
            Stretch(safe);
            menuLayer = Layer("Menu");
            placingLayer = Layer("Placing");
            hudLayer = Layer("HUD");
            resultLayer = Layer("Result");
            optionsLayer = Layer("Options");
            toastLayer = Layer("Toasts");

            BuildPlacing();
            BuildHud();
            BuildResult();
            BuildOptions();
            HideAll();
            optionsLayer.gameObject.SetActive(false);
            ApplySafeArea();
        }

        void Update()
        {
            if (Screen.safeArea != lastSafeArea || lastScreen.x != Screen.width || lastScreen.y != Screen.height) ApplySafeArea();
            if (resetLabel && resetArmedUntil > 0f && Time.unscaledTime > resetArmedUntil)
            {
                resetArmedUntil = 0f;
                resetLabel.text = "RESET STARS";
            }
        }

        void ApplySafeArea()
        {
            lastSafeArea = Screen.safeArea;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var r = lastSafeArea;
            safe.anchorMin = new Vector2(r.xMin / Screen.width, r.yMin / Screen.height);
            safe.anchorMax = new Vector2(r.xMax / Screen.width, r.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        RectTransform Layer(string name)
        {
            var r = NewRect(name, safe);
            Stretch(r);
            return r;
        }

        void HideAll()
        {
            menuLayer.gameObject.SetActive(false);
            placingLayer.gameObject.SetActive(false);
            hudLayer.gameObject.SetActive(false);
            resultLayer.gameObject.SetActive(false);
        }

        /// <summary>True when a screen position is over UI that should swallow the tap.</summary>
        public bool IsOverUI(Vector2 screenPos)
        {
            if (optionsLayer.gameObject.activeSelf) return true;
            var es = EventSystem.current;
            if (!es) return false;
            var data = new PointerEventData(es) { position = screenPos };
            var hits = new List<RaycastResult>();
            es.RaycastAll(data, hits);
            return hits.Count > 0;
        }

        // ================================================================== menu

        public void ShowMenu(List<LevelDef> levels, int[] stars, Action<int> onPick)
        {
            HideAll();
            menuLayer.gameObject.SetActive(true);
            foreach (Transform c in menuLayer) Destroy(c.gameObject);

            var dim = Img(menuLayer, null, new Color(0.08f, 0.09f, 0.16f, 0.62f), raycast: true);
            Stretch(dim.rectTransform, -600f, -600f, -600f, -600f);

            var gear = IconButton(menuLayer, "ui_gear", Palette.Purple, 120f);
            Place(gear.root, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-90f, -90f), new Vector2(120f, 120f));
            gear.button.onClick.AddListener(ShowOptions);

            var title = Txt(menuLayer, "DESK WRECK", 150f, Palette.Yellow, TextAlignmentOptions.Center);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(940f, 180f));
            title.enableAutoSizing = true;
            title.fontSizeMin = 80f;
            title.fontSizeMax = 150f;
            Outline(title, 0.28f);
            StartCoroutine(Wobble(title.rectTransform));

            int total = 0;
            foreach (var s in stars) total += s;
            var sub = Txt(menuLayer, $"Pick a level  •  {total}/{levels.Count * 3} stars", 52f, Color.white, TextAlignmentOptions.Center);
            Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -335f), new Vector2(1000f, 70f));
            Outline(sub, 0.25f);

            // scrolling grid of level cards
            var view = NewRect("Viewport", menuLayer);
            Stretch(view, 24f, 24f, 24f, 425f);
            view.gameObject.AddComponent<RectMask2D>();
            var hitArea = view.gameObject.AddComponent<Image>();
            hitArea.color = new Color(0, 0, 0, 0);
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;

            var grid = NewRect("Grid", view);
            grid.anchorMin = new Vector2(0f, 1f);
            grid.anchorMax = new Vector2(1f, 1f);
            grid.pivot = new Vector2(0.5f, 1f);
            // Levels are grouped by type: each group starts on a new row under its own heading.
            const float cardH = 320f, gap = 34f, headerH = 96f;
            var cardY = new float[levels.Count];
            var cardCol = new int[levels.Count];
            var headers = new List<KeyValuePair<float, LevelType>>();
            float y = 0f;
            int nextCol = 0;
            LevelType? group = null;
            for (int i = 0; i < levels.Count; i++)
            {
                if (group != levels[i].type)
                {
                    if (nextCol == 1) y += cardH + gap;
                    nextCol = 0;
                    headers.Add(new KeyValuePair<float, LevelType>(y, levels[i].type));
                    y += headerH;
                    group = levels[i].type;
                }
                cardCol[i] = nextCol;
                cardY[i] = y;
                if (nextCol == 1) { y += cardH + gap; nextCol = 0; } else nextCol = 1;
            }
            if (nextCol == 1) y += cardH + gap;
            grid.sizeDelta = new Vector2(0f, y + 30f);
            foreach (var h in headers)
            {
                var hr = NewRect("Header", grid);
                hr.anchorMin = new Vector2(0f, 1f);
                hr.anchorMax = new Vector2(1f, 1f);
                hr.pivot = new Vector2(0.5f, 1f);
                hr.offsetMin = new Vector2(14f, -10f - h.Key - headerH + 10f);
                hr.offsetMax = new Vector2(-14f, -10f - h.Key);
                var ic = Img(hr, S(LevelDef.TypeIcon(h.Value)), Color.white);
                Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, 0f), new Vector2(72f, 72f));
                var tx = Txt(hr, LevelDef.TypeName(h.Value).ToUpper(), 56f, LevelDef.TypeColor(h.Value), TextAlignmentOptions.Left);
                Stretch(tx.rectTransform, 92f, 0f, 0f, 0f);
                Outline(tx, 0.25f);
            }
            grid.anchoredPosition = Vector2.zero;
            scroll.content = grid;
            scroll.viewport = view;

            for (int i = 0; i < levels.Count; i++)
            {
                int index = i;
                var lv = levels[i];
                int col = cardCol[i];
                float top = cardY[i];
                var btn = Btn(grid, Palette.White, Vector2.zero, out var face, 12f);
                var r = (RectTransform)btn.transform.parent;
                r.anchorMin = new Vector2(col * 0.5f, 1f);
                r.anchorMax = new Vector2(col * 0.5f + 0.5f, 1f);
                r.pivot = new Vector2(0.5f, 1f);
                r.offsetMin = new Vector2(14f, -10f - top - cardH);
                r.offsetMax = new Vector2(-14f, -10f - top);
                btn.onClick.AddListener(() => onPick(index));

                Color tc = LevelDef.TypeColor(lv.type);
                var numBg = Img(face, circle, tc);
                Place(numBg.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(74f, -72f), new Vector2(100f, 100f));
                var num = Txt(numBg.transform, (i + 1).ToString(), 60f, Color.white, TextAlignmentOptions.Center);
                Stretch(num.rectTransform, 0, 6, 0, 0);
                Outline(num, 0.2f);

                var tIcon = Img(face, S(LevelDef.TypeIcon(lv.type)), Color.white);
                Place(tIcon.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-70f, -72f), new Vector2(96f, 96f));

                var name = Txt(face, lv.name, 52f, Palette.Ink, TextAlignmentOptions.Left);
                name.rectTransform.anchorMin = new Vector2(0f, 1f);
                name.rectTransform.anchorMax = new Vector2(1f, 1f);
                name.rectTransform.pivot = new Vector2(0f, 1f);
                name.rectTransform.offsetMin = new Vector2(30f, -196f);
                name.rectTransform.offsetMax = new Vector2(-24f, -128f);
                name.enableAutoSizing = true;
                name.fontSizeMin = 28f;
                name.fontSizeMax = 52f;

                var type = Txt(face, LevelDef.TypeName(lv.type).ToUpper(), 34f, tc, TextAlignmentOptions.Left);
                type.rectTransform.anchorMin = new Vector2(0f, 1f);
                type.rectTransform.anchorMax = new Vector2(1f, 1f);
                type.rectTransform.pivot = new Vector2(0f, 1f);
                type.rectTransform.offsetMin = new Vector2(30f, -240f);
                type.rectTransform.offsetMax = new Vector2(-24f, -198f);

                for (int s = 0; s < 3; s++)
                {
                    var st = Img(face, S(s < stars[i] ? "ui_star_full" : "ui_star_empty"), Color.white);
                    Place(st.rectTransform, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(62f + s * 66f, 44f), new Vector2(58f, 58f));
                }
                StartCoroutine(PopIn(r, 0.04f * i));
            }
        }

        // ================================================================== placing

        void BuildPlacing()
        {
            var back = IconButton(placingLayer, "ui_back", Palette.Coral, 130f);
            Place(back.root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(100f, -100f), new Vector2(130f, 130f));
            back.button.onClick.AddListener(() => OnPlacingHome?.Invoke());

            var pill = Img(placingLayer, round, new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.9f));
            pill.rectTransform.anchorMin = new Vector2(0f, 0f);
            pill.rectTransform.anchorMax = new Vector2(1f, 0f);
            pill.rectTransform.pivot = new Vector2(0.5f, 0f);
            pill.rectTransform.offsetMin = new Vector2(50f, 90f);
            pill.rectTransform.offsetMax = new Vector2(-50f, 260f);
            var icon = Img(pill.transform, S("ui_move"), Color.white);
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(95f, 0f), new Vector2(110f, 110f));
            StartCoroutine(Spin(icon.rectTransform));
            placingText = Txt(pill.transform, "", 50f, Color.white, TextAlignmentOptions.Left);
            Stretch(placingText.rectTransform, 175f, 10f, 30f, 10f);
            placingText.enableAutoSizing = true;
            placingText.fontSizeMin = 26f;
            placingText.fontSizeMax = 50f;
        }

        public void ShowPlacing(bool poseValid)
        {
            if (!placingLayer.gameObject.activeSelf) { HideAll(); placingLayer.gameObject.SetActive(true); }
            placingText.text = poseValid ? "Tap to drop the mat here!" : "Point at a table and move your phone slowly";
        }

        // ================================================================== HUD

        void BuildHud()
        {
            var back = IconButton(hudLayer, "ui_back", Palette.Coral, 130f);
            Place(back.root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(100f, -100f), new Vector2(130f, 130f));
            back.button.onClick.AddListener(() => OnHome?.Invoke());
            var gear = IconButton(hudLayer, "ui_gear", Palette.Purple, 130f);
            Place(gear.root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(250f, -100f), new Vector2(130f, 130f));
            gear.button.onClick.AddListener(ShowOptions);
            var retry = IconButton(hudLayer, "ui_retry2", Palette.Blue, 130f);
            Place(retry.root, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-100f, -100f), new Vector2(130f, 130f));
            retry.button.onClick.AddListener(() => OnRetry?.Invoke());
            var move = IconButton(hudLayer, "ui_move", Palette.Teal, 130f);
            Place(move.root, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-250f, -100f), new Vector2(130f, 130f));
            move.button.onClick.AddListener(() => OnMove?.Invoke());

            // goal card, stretched across the screen
            var shadow = Img(hudLayer, round, new Color(0f, 0f, 0f, 0.25f));
            var card = Img(hudLayer, round, Palette.White);
            foreach (var rt in new[] { shadow.rectTransform, card.rectTransform })
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
            }
            shadow.rectTransform.offsetMin = new Vector2(30f, -428f);
            shadow.rectTransform.offsetMax = new Vector2(-30f, -192f);
            card.rectTransform.offsetMin = new Vector2(30f, -418f);
            card.rectTransform.offsetMax = new Vector2(-30f, -182f);

            hudTypeBadge = Img(card.transform, circle, Palette.Orange);
            Place(hudTypeBadge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(98f, 0f), new Vector2(140f, 140f));
            hudTypeIcon = Img(hudTypeBadge.transform, null, Color.white);
            Stretch(hudTypeIcon.rectTransform, 22f, 22f, 22f, 22f);

            hudTitle = Txt(card.transform, "", 58f, Palette.Ink, TextAlignmentOptions.Left);
            hudTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            hudTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            hudTitle.rectTransform.pivot = new Vector2(0f, 1f);
            hudTitle.rectTransform.offsetMin = new Vector2(190f, -96f);
            hudTitle.rectTransform.offsetMax = new Vector2(-30f, -20f);
            hudTitle.enableAutoSizing = true;
            hudTitle.fontSizeMin = 32f;
            hudTitle.fontSizeMax = 58f;

            hudObjective = Txt(card.transform, "", 38f, Palette.Charcoal, TextAlignmentOptions.TopLeft);
            hudObjective.rectTransform.anchorMin = new Vector2(0f, 0f);
            hudObjective.rectTransform.anchorMax = new Vector2(1f, 1f);
            hudObjective.rectTransform.offsetMin = new Vector2(190f, 58f);
            hudObjective.rectTransform.offsetMax = new Vector2(-30f, -96f);
            hudObjective.enableAutoSizing = true;
            hudObjective.fontSizeMin = 22f;
            hudObjective.fontSizeMax = 38f;

            var barBg = Img(card.transform, round, new Color(0.88f, 0.9f, 0.94f));
            barBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            barBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            barBg.rectTransform.pivot = new Vector2(0f, 0f);
            barBg.rectTransform.offsetMin = new Vector2(190f, 20f);
            barBg.rectTransform.offsetMax = new Vector2(-30f, 50f);
            progressRoot = barBg.rectTransform;
            var fill = Img(barBg.transform, round, Palette.Orange);
            fill.rectTransform.anchorMin = new Vector2(0f, 0f);
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            progressFill = fill.rectTransform;

            trayRoot = NewRect("Tray", hudLayer);
            Place(trayRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1000f, 230f));

            hintText = Txt(hudLayer, "", 50f, Color.white, TextAlignmentOptions.Center);
            hintText.rectTransform.anchorMin = new Vector2(0f, 0f);
            hintText.rectTransform.anchorMax = new Vector2(1f, 0f);
            hintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            hintText.rectTransform.offsetMin = new Vector2(40f, 290f);
            hintText.rectTransform.offsetMax = new Vector2(-40f, 380f);
            hintText.enableAutoSizing = true;
            hintText.fontSizeMin = 28f;
            hintText.fontSizeMax = 50f;
            Outline(hintText, 0.3f);
        }

        public void ShowHud(LevelDef def, int index, Dictionary<ProjectileType, int> ammo, ProjectileType selected)
        {
            HideAll();
            hudLayer.gameObject.SetActive(true);
            hudTitle.text = $"{index + 1}. {def.name}";
            hudObjective.text = def.objective;
            hudTypeBadge.color = LevelDef.TypeColor(def.type);
            hudTypeIcon.sprite = S(LevelDef.TypeIcon(def.type));
            progressRoot.gameObject.SetActive(def.goal == GoalKind.Wreck);
            progressFill.sizeDelta = Vector2.zero;

            foreach (var t in tray) Destroy(t.root.gameObject);
            tray.Clear();
            int n = def.ammo.Count;
            for (int i = 0; i < n; i++)
            {
                var type = def.ammo[i].Key;
                var item = MakeTrayItem(trayRoot, Projectiles.IconName(type), i, n);
                item.key = (int)type;
                item.root.GetComponentInChildren<Button>().onClick.AddListener(() => OnSelectProjectile?.Invoke(type));
                tray.Add(item);
            }
            UpdateAmmo(ammo, selected);
            StartCoroutine(PopIn(trayRoot, 0.1f));
        }

        TrayItem MakeTrayItem(RectTransform parent, string iconName, int i, int n)
        {
            const float size = 180f, gap = 46f;
            float x = (i - (n - 1) * 0.5f) * (size + gap);
            var root = NewRect("Item", parent);
            Place(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(size, size));
            var ring = Img(root, circle, Palette.Yellow);
            Stretch(ring.rectTransform, -16f, -16f, -16f, -16f);
            IconButtonInto(root, iconName, Palette.White, size, out var face, out var icon);
            var badge = Img(root, circle, Palette.Coral);
            Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -14f), new Vector2(76f, 76f));
            var count = Txt(badge.transform, "", 46f, Color.white, TextAlignmentOptions.Center);
            Stretch(count.rectTransform, 0f, 4f, 0f, 0f);
            Outline(count, 0.2f);
            return new TrayItem { root = root, ring = ring, count = count, face = face, icon = icon };
        }

        public void UpdateAmmo(Dictionary<ProjectileType, int> ammo, ProjectileType selected)
        {
            foreach (var t in tray)
            {
                var type = (ProjectileType)t.key;
                int left = ammo.TryGetValue(type, out int v) ? v : 0;
                t.count.text = left.ToString();
                bool sel = type == selected && left > 0;
                t.ring.enabled = sel;
                t.root.localScale = Vector3.one * (sel ? 1.08f : 0.94f);
                t.icon.color = left > 0 ? Color.white : new Color(1f, 1f, 1f, 0.3f);
                t.face.color = left > 0 ? Palette.White : new Color(0.75f, 0.77f, 0.82f);
            }
        }

        public void SetWreckProgress(float wreck01, LevelDef def)
        {
            if (!progressRoot.gameObject.activeSelf) return;
            float w = progressRoot.rect.width;
            float target = w * Mathf.Clamp01(wreck01);
            progressFill.sizeDelta = new Vector2(Mathf.Lerp(progressFill.sizeDelta.x, target, 0.25f), 0f);
            int pct = Mathf.RoundToInt(wreck01 * 100f);
            string next = "  •  all stars!";
            foreach (var s in def.stars) if (wreck01 < s) { next = $"  •  next star at {Mathf.RoundToInt(s * 100f)}%"; break; }
            hudObjective.text = $"{def.objective}\n<color=#FF9F43>Wrecked {pct}%</color>{next}";
        }

        public void SetHint(string text)
        {
            hintText.text = text;
            hintText.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        // ================================================================== results

        void BuildResult()
        {
            var dim = Img(resultLayer, null, new Color(0.08f, 0.09f, 0.16f, 0.6f), raycast: true);
            Stretch(dim.rectTransform, -600f, -600f, -600f, -600f);

            resultCard = Card(resultLayer, new Vector2(900f, 940f));

            resultTitle = Txt(resultCard, "", 96f, Palette.Orange, TextAlignmentOptions.Center);
            Place(resultTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(820f, 130f));
            resultTitle.enableAutoSizing = true;
            resultTitle.fontSizeMin = 50f;
            resultTitle.fontSizeMax = 96f;
            Outline(resultTitle, 0.22f);

            for (int i = 0; i < 3; i++)
            {
                resultStars[i] = Img(resultCard, S("ui_star_empty"), Color.white);
                float s = i == 1 ? 240f : 200f;
                Place(resultStars[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1) * 240f, i == 1 ? -290f : -320f), new Vector2(s, s));
            }

            resultDetail = Txt(resultCard, "", 46f, Palette.Charcoal, TextAlignmentOptions.Center);
            Place(resultDetail.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -470f), new Vector2(800f, 200f));
            resultDetail.enableAutoSizing = true;
            resultDetail.fontSizeMin = 28f;
            resultDetail.fontSizeMax = 46f;

            var back = IconButton(resultCard, "ui_back", Palette.Coral, 150f);
            Place(back.root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-300f, 130f), new Vector2(150f, 150f));
            back.button.onClick.AddListener(() => onResultHome?.Invoke());
            var retry = IconButton(resultCard, "ui_retry2", Palette.Blue, 150f);
            Place(retry.root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-120f, 130f), new Vector2(150f, 150f));
            retry.button.onClick.AddListener(() => onResultRetry?.Invoke());

            var next = Btn(resultCard, Palette.Green, new Vector2(360f, 150f), out var face, 12f);
            var nr = (RectTransform)next.transform.parent;
            Place(nr, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(170f, 130f), new Vector2(360f, 150f));
            var nt = Txt(face, "NEXT", 64f, Color.white, TextAlignmentOptions.Center);
            Stretch(nt.rectTransform, 20f, 0f, 120f, 0f);
            Outline(nt, 0.2f);
            var ni = Img(face, S("ui_next"), Color.white);
            Place(ni.rectTransform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-75f, 0f), new Vector2(90f, 90f));
            next.onClick.AddListener(() => onResultNext?.Invoke());
            nextButton = nr.gameObject;
        }

        public void ShowResult(int stars, string title, string detail, bool hasNext, Action retry, Action next, Action home)
        {
            resultLayer.gameObject.SetActive(true);
            onResultRetry = retry;
            onResultNext = next;
            onResultHome = home;
            resultTitle.text = title;
            resultTitle.color = stars > 0 ? Palette.Orange : Palette.Coral;
            resultDetail.text = detail;
            nextButton.SetActive(hasNext);
            for (int i = 0; i < 3; i++)
            {
                resultStars[i].sprite = S("ui_star_empty");
                resultStars[i].rectTransform.localScale = Vector3.one;
            }
            StartCoroutine(PopIn(resultCard, 0f));
            StartCoroutine(RevealStars(stars));
        }

        public void HideResult() => resultLayer.gameObject.SetActive(false);

        IEnumerator RevealStars(int stars)
        {
            yield return new WaitForSecondsRealtime(0.35f);
            for (int i = 0; i < stars; i++)
            {
                resultStars[i].sprite = S("ui_star_full");
                yield return Punch(resultStars[i].rectTransform, 1.45f, 0.28f);
            }
        }

        // ================================================================== options + credits

        void BuildOptions()
        {
            var dim = Img(optionsLayer, null, new Color(0.08f, 0.09f, 0.16f, 0.7f), raycast: true);
            Stretch(dim.rectTransform, -600f, -600f, -600f, -600f);

            // ---- options card
            optionsCard = Card(optionsLayer, new Vector2(900f, 1060f));
            var title = Txt(optionsCard, "OPTIONS", 96f, Palette.Purple, TextAlignmentOptions.Center);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 120f));
            Outline(title, 0.22f);
            var close = IconButton(optionsCard, "ui_close", Palette.Coral, 110f);
            Place(close.root, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-80f, -80f), new Vector2(110f, 110f));
            close.button.onClick.AddListener(HideOptions);

            var powerLabel = Txt(optionsCard, "Throw power", 52f, Palette.Ink, TextAlignmentOptions.Center);
            Place(powerLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(800f, 70f));
            string[] names = { "SOFT", "NORMAL", "STRONG" };
            for (int i = 0; i < 3; i++)
            {
                int level = i;
                var b = Btn(optionsCard, Palette.White, new Vector2(250f, 120f), out var face, 10f);
                Place((RectTransform)b.transform.parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1) * 270f, -350f), new Vector2(250f, 120f));
                powerFaces[i] = face.GetComponent<Image>();
                powerLabels[i] = Txt(face, names[i], 46f, Palette.Ink, TextAlignmentOptions.Center);
                Stretch(powerLabels[i].rectTransform, 10f, 4f, 10f, 0f);
                powerLabels[i].enableAutoSizing = true;
                powerLabels[i].fontSizeMin = 26f;
                powerLabels[i].fontSizeMax = 46f;
                b.onClick.AddListener(() => { SetPower(level); OnThrowPower?.Invoke(level); });
            }

            var credits = WideButton(optionsCard, "CREDITS", "ui_heart", Palette.Purple, -560f);
            credits.onClick.AddListener(ShowCredits);

            var reset = WideButton(optionsCard, "RESET STARS", "ui_retry2", Palette.Coral, -740f);
            resetLabel = reset.GetComponentInChildren<TMP_Text>();
            reset.onClick.AddListener(() =>
            {
                if (resetArmedUntil > 0f)
                {
                    resetArmedUntil = 0f;
                    resetLabel.text = "STARS RESET!";
                    OnResetStars?.Invoke();
                }
                else
                {
                    resetArmedUntil = Time.unscaledTime + 3f;
                    resetLabel.text = "TAP AGAIN TO RESET";
                }
            });

            var version = Txt(optionsCard, "Desk Wreck  •  prototype v0.4", 32f, Palette.Steel, TextAlignmentOptions.Center);
            Place(version.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(800f, 50f));

            // ---- credits card
            creditsCard = Card(optionsLayer, new Vector2(900f, 1180f));
            var ct = Txt(creditsCard, "CREDITS", 96f, Palette.Coral, TextAlignmentOptions.Center);
            Place(ct.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 120f));
            Outline(ct, 0.22f);
            var cback = IconButton(creditsCard, "ui_back", Palette.Purple, 110f);
            Place(cback.root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(80f, -80f), new Vector2(110f, 110f));
            cback.button.onClick.AddListener(ShowOptionsCard);
            var cclose = IconButton(creditsCard, "ui_close", Palette.Coral, 110f);
            Place(cclose.root, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-80f, -80f), new Vector2(110f, 110f));
            cclose.button.onClick.AddListener(HideOptions);

            var heart = Img(creditsCard, S("ui_heart"), Color.white);
            Place(heart.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -230f), new Vector2(120f, 120f));

            var made = Txt(creditsCard, "MADE BY", 40f, Palette.Charcoal, TextAlignmentOptions.Center);
            Place(made.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(800f, 56f));
            var names1 = Txt(creditsCard, "Aarav Srivastava\nNathan Anish Chandy", 66f, Palette.Ink, TextAlignmentOptions.Center);
            Place(names1.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -370f), new Vector2(820f, 180f));
            names1.enableAutoSizing = true;
            names1.fontSizeMin = 36f;
            names1.fontSizeMax = 66f;

            var aiNote = Img(creditsCard, round, new Color(0.93f, 0.95f, 1f));
            Place(aiNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -600f), new Vector2(800f, 190f));
            var aiText = Txt(aiNote.transform,
                "AI assistance was used in the development of this game.",
                40f, Palette.Ink, TextAlignmentOptions.Center);
            Stretch(aiText.rectTransform, 36f, 24f, 36f, 24f);
            aiText.enableAutoSizing = true;
            aiText.fontSizeMin = 24f;
            aiText.fontSizeMax = 40f;

            var fontNote = Txt(creditsCard, "Font: Lilita One by Juan Montoreano (SIL Open Font License)", 32f, Palette.Charcoal, TextAlignmentOptions.Center);
            Place(fontNote.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(800f, 100f));
            fontNote.enableAutoSizing = true;
            fontNote.fontSizeMin = 22f;
            fontNote.fontSizeMax = 32f;
        }

        Button WideButton(Transform parent, string label, string icon, Color color, float y)
        {
            var b = Btn(parent, color, new Vector2(640f, 140f), out var face, 12f);
            Place((RectTransform)b.transform.parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(640f, 140f));
            var ic = Img(face, S(icon), Color.white);
            Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(80f, 0f), new Vector2(92f, 92f));
            var t = Txt(face, label, 54f, Color.white, TextAlignmentOptions.Center);
            Stretch(t.rectTransform, 140f, 4f, 30f, 0f);
            t.enableAutoSizing = true;
            t.fontSizeMin = 28f;
            t.fontSizeMax = 54f;
            Outline(t, 0.2f);
            return b;
        }

        int currentPower = 1;

        public void SetPower(int level)
        {
            currentPower = Mathf.Clamp(level, 0, 2);
            for (int i = 0; i < 3; i++)
            {
                bool sel = i == currentPower;
                powerFaces[i].color = sel ? Palette.Yellow : Palette.White;
                powerLabels[i].color = sel ? Palette.Ink : Palette.Charcoal;
            }
        }

        public void ShowOptions()
        {
            optionsLayer.gameObject.SetActive(true);
            SetPower(currentPower);
            resetArmedUntil = 0f;
            resetLabel.text = "RESET STARS";
            ShowOptionsCard();
        }

        void ShowOptionsCard()
        {
            optionsCard.gameObject.SetActive(true);
            creditsCard.gameObject.SetActive(false);
            StartCoroutine(PopIn(optionsCard, 0f));
        }

        void ShowCredits()
        {
            optionsCard.gameObject.SetActive(false);
            creditsCard.gameObject.SetActive(true);
            StartCoroutine(PopIn(creditsCard, 0f));
        }

        public void HideOptions() => optionsLayer.gameObject.SetActive(false);
        public bool OptionsOpen => optionsLayer.gameObject.activeSelf;

        // ================================================================== toasts

        public void Toast(string text, Color color)
        {
            var t = Txt(toastLayer, text, 140f, color, TextAlignmentOptions.Center);
            Place(t.rectTransform, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f),
                new Vector2(UnityEngine.Random.Range(-50f, 50f), UnityEngine.Random.Range(-40f, 40f)), new Vector2(1000f, 200f));
            t.enableAutoSizing = true;
            t.fontSizeMin = 70f;
            t.fontSizeMax = 140f;
            Outline(t, 0.32f);
            t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-8f, 8f));
            StartCoroutine(ToastAnim(t));
        }

        IEnumerator ToastAnim(TMP_Text t)
        {
            var r = t.rectTransform;
            float time = 0f;
            while (time < 1.3f && t)
            {
                time += Time.unscaledDeltaTime;
                float s = time < 0.18f ? Mathf.Lerp(0.2f, 1.25f, time / 0.18f) : time < 0.3f ? Mathf.Lerp(1.25f, 1f, (time - 0.18f) / 0.12f) : 1f;
                r.localScale = Vector3.one * s;
                r.anchoredPosition += new Vector2(0f, Time.unscaledDeltaTime * 60f);
                t.alpha = time < 0.9f ? 1f : Mathf.Lerp(1f, 0f, (time - 0.9f) / 0.4f);
                yield return null;
            }
            if (t) Destroy(t.gameObject);
        }

        // ================================================================== animation helpers

        IEnumerator PopIn(RectTransform r, float delay)
        {
            r.localScale = Vector3.zero;
            yield return new WaitForSecondsRealtime(delay);
            float t = 0f;
            while (t < 0.32f && r)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.32f);
                float s = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f); // back-out ease
                r.localScale = Vector3.one * s;
                yield return null;
            }
            if (r) r.localScale = Vector3.one;
        }

        IEnumerator Punch(RectTransform r, float peak, float dur)
        {
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                r.localScale = Vector3.one * (1f + (peak - 1f) * Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI));
                yield return null;
            }
            r.localScale = Vector3.one;
        }

        IEnumerator Wobble(RectTransform r)
        {
            while (r)
            {
                r.localRotation = Quaternion.Euler(0f, 0f, 3f + Mathf.Sin(Time.unscaledTime * 2f) * 2f);
                yield return null;
            }
        }

        IEnumerator Spin(RectTransform r)
        {
            while (r)
            {
                r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 3f) * 15f);
                r.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.05f);
                yield return null;
            }
        }

        // ================================================================== widget helpers

        Sprite S(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!sprites.TryGetValue(name, out var s) || !s)
            {
                s = Resources.Load<Sprite>("UI/" + name);
                sprites[name] = s;
            }
            return s;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r, float l = 0f, float b = 0f, float rr = 0f, float t = 0f)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(l, b);
            r.offsetMax = new Vector2(-rr, -t);
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        /// <summary>A centred white card with a soft shadow. Returns the card.</summary>
        RectTransform Card(Transform parent, Vector2 size)
        {
            var holder = NewRect("CardHolder", parent);
            Place(holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var shadow = Img(holder, round, new Color(0f, 0f, 0f, 0.3f));
            Stretch(shadow.rectTransform, 0f, -20f, 0f, 20f);
            var card = Img(holder, round, Palette.White, raycast: true);
            Stretch(card.rectTransform);
            return holder;
        }

        Image Img(Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            var r = NewRect(sprite ? sprite.name : "Panel", parent);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite == round)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.4f;
            }
            else img.preserveAspect = true;
            return img;
        }

        TMP_Text Txt(Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            var r = NewRect("Text", parent);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.text = text;
            return t;
        }

        static void Outline(TMP_Text t, float width)
        {
            t.outlineWidth = width;
            t.outlineColor = Palette.Ink;
        }

        /// <summary>Chunky button with a darker "lip" underneath. Returns the Button (on the face).</summary>
        Button Btn(Transform parent, Color faceColor, Vector2 size, out RectTransform face, float lip, Sprite shape = null)
        {
            shape = shape ? shape : round;
            var root = NewRect("Button", parent);
            root.sizeDelta = size;
            var under = Img(root, shape, Color.Lerp(faceColor, Palette.Ink, 0.45f));
            Stretch(under.rectTransform, 0f, -lip, 0f, lip);
            var f = Img(root, shape, faceColor, raycast: true);
            Stretch(f.rectTransform);
            var b = f.gameObject.AddComponent<Button>();
            b.targetGraphic = f;
            var cb = b.colors;
            cb.pressedColor = new Color(0.9f, 0.9f, 0.9f);
            cb.highlightedColor = Color.white;
            cb.selectedColor = Color.white;
            b.colors = cb;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            f.gameObject.AddComponent<PressSquish>().depth = lip * 0.8f;
            face = f.rectTransform;
            return b;
        }

        struct IconBtn
        {
            public RectTransform root;
            public Button button;
        }

        IconBtn IconButton(Transform parent, string icon, Color color, float size)
        {
            var b = IconButtonInto(parent, icon, color, size, out _, out _);
            return new IconBtn { root = (RectTransform)b.transform.parent, button = b };
        }

        Button IconButtonInto(Transform parent, string icon, Color color, float size, out Image face, out Image iconImg)
        {
            var b = Btn(parent, color, new Vector2(size, size), out var faceRect, size * 0.07f, circle);
            var root = (RectTransform)b.transform.parent;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(size, size);
            iconImg = Img(faceRect, S(icon), Color.white);
            Stretch(iconImg.rectTransform, size * 0.18f, size * 0.18f, size * 0.18f, size * 0.18f);
            face = faceRect.GetComponent<Image>();
            return b;
        }
    }
}
