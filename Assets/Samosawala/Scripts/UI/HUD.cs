using System.Collections.Generic;
using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// IMGUI HUD with rounded panels: cash + combo, timer, chaos meter, crosshair and prompts,
    /// a fryer readout with the PERFECT window marked, order bubbles and patience bars over
    /// customers, floating popups, centre banners (rush hour, combos), a red flash on chaos,
    /// and the start / results screens (stars and best score).
    /// </summary>
    public class HUD : MonoBehaviour
    {
        public PhysicsGrabber grabber;
        public Fryer fryer;
        public CustomerQueue queue;
        public Camera cam;

        class PopupText { public Vector3 pos; public string text; public Color color; public float age; }
        readonly List<PopupText> _popups = new List<PopupText>();

        string _banner;
        Color _bannerColor;
        float _bannerAge = 99f;
        float _lastChaos, _chaosFlash, _cashBump;
        int _lastCash;

        GUIStyle _bigCenter;
        GUIStyle _big, _mid, _small, _center, _popupStyle, _title, _bannerStyle, _tiny;
        Texture2D _white, _round, _samosaIcon, _star, _coin;

        static readonly Color PanelColor = new Color(0.08f, 0.06f, 0.05f, 0.62f);
        static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
        static readonly Color GoodGreen = new Color(0.45f, 1f, 0.5f);
        static readonly Color ChaosRed = new Color(1f, 0.35f, 0.25f);

        void Start()
        {
            if (cam == null) cam = Camera.main;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPopup += AddPopup;
                GameManager.Instance.OnBanner += ShowBanner;
            }
            _white = Texture2D.whiteTexture;
            _round = ProcTex.RoundedRect(32, 10f);
            _samosaIcon = MakeTriangleIcon(32, Samosa.GoldenColor);
            _star = MakeStar(64);
            _coin = MakeCoin(32);
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnPopup -= AddPopup;
                GameManager.Instance.OnBanner -= ShowBanner;
            }
            foreach (var t in new[] { _round, _samosaIcon, _star, _coin }) if (t != null) Destroy(t);
        }

        void AddPopup(Vector3 pos, string text, Color color) =>
            _popups.Add(new PopupText { pos = pos + Vector3.up * 0.3f, text = text, color = color });

        void ShowBanner(string text, Color color)
        {
            _banner = text;
            _bannerColor = color;
            _bannerAge = 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                _popups[i].age += dt;
                _popups[i].pos += Vector3.up * dt * 0.5f;
                if (_popups[i].age > 1.8f) _popups.RemoveAt(i);
            }
            _bannerAge += dt;

            var gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.Chaos > _lastChaos + 0.5f) _chaosFlash = Mathf.Clamp01((gm.Chaos - _lastChaos) / 15f) * 0.5f + 0.15f;
                _lastChaos = gm.Chaos;
                if (gm.Cash > _lastCash) _cashBump = 1f;
                _lastCash = gm.Cash;
            }
            _chaosFlash = Mathf.Max(0f, _chaosFlash - dt * 1.5f);
            _cashBump = Mathf.Max(0f, _cashBump - dt * 3f);
        }

        void InitStyles()
        {
            if (_big != null) return;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
            _bigCenter = new GUIStyle(_big) { alignment = TextAnchor.MiddleCenter };
            _mid = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            _tiny = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _center = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _popupStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _title = new GUIStyle(GUI.skin.label) { fontSize = 54, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _bannerStyle = new GUIStyle(GUI.skin.label) { fontSize = 46, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }

        void OnGUI()
        {
            InitStyles();
            var gm = GameManager.Instance;
            if (gm == null || cam == null) return;
            float w = Screen.width, h = Screen.height;

            // ---- Red flash when chaos goes up ----
            if (_chaosFlash > 0f) Vignette(new Color(0.9f, 0.1f, 0.05f, _chaosFlash));

            DrawCustomers(h);
            DrawPopups(h);

            // ---- Top-left: cash + combo ----
            float bump = 1f + _cashBump * 0.15f;
            Panel(new Rect(16, 12, 230, 56), PanelColor);
            GUI.DrawTexture(new Rect(28, 24, 32 * bump, 32 * bump), _coin);
            _big.fontSize = Mathf.RoundToInt(30 * bump);
            Shadow(new Rect(68, 18, 180, 44), "Rs " + gm.Cash, _big, GoodGreen);
            _big.fontSize = 30;
            if (gm.Combo >= 1)
            {
                Color cc = gm.Combo >= 2 ? Gold : new Color(1f, 1f, 1f, 0.8f);
                Panel(new Rect(16, 72, 230, 30), new Color(0.25f, 0.15f, 0.02f, 0.6f));
                Shadow(new Rect(28, 74, 220, 26), "Combo x" + gm.ComboMultiplier.ToString("0.#") + "   (" + gm.Combo + " orders)", _small, cc);
            }

            // ---- Top-centre: timer ----
            bool hurry = gm.TimeLeft < 10f && gm.IsPlaying;
            float pulse = hurry ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
            Panel(new Rect(w / 2f - 70f, 10, 140, 56), gm.IsRushHour ? new Color(0.45f, 0.15f, 0.02f, 0.75f) : PanelColor);
            _bigCenter.fontSize = Mathf.RoundToInt(32 * pulse);
            Shadow(new Rect(w / 2f - 70f, 10, 140, 40), Mathf.CeilToInt(gm.TimeLeft) + "s", _bigCenter, hurry ? ChaosRed : Color.white);
            _bigCenter.fontSize = 30;
            _big.fontSize = 30;
            Shadow(new Rect(w / 2f - 70f, 44, 140, 20), gm.IsRushHour ? "RUSH HOUR" : "until closing", _tiny,
                gm.IsRushHour ? new Color(1f, 0.6f, 0.2f) : new Color(1f, 1f, 1f, 0.6f));

            // ---- Top-right: chaos meter ----
            float chaos01 = gm.Chaos / gm.maxChaos;
            Panel(new Rect(w - 296f, 12, 280, 62), PanelColor);
            Shadow(new Rect(w - 284f, 14, 200, 26), "Chaos", _mid, new Color(1f, 0.55f, 0.35f));
            Shadow(new Rect(w - 120f, 16, 96, 24), Mathf.RoundToInt(gm.Chaos) + " / " + Mathf.RoundToInt(gm.maxChaos), _small, new Color(1f, 1f, 1f, 0.75f));
            float shake = chaos01 > 0.75f && gm.IsPlaying ? Mathf.Sin(Time.unscaledTime * 40f) * 2f : 0f;
            RoundBar(new Rect(w - 284f + shake, 44, 256, 18), chaos01, Color.Lerp(new Color(1f, 0.75f, 0.2f), new Color(1f, 0.1f, 0.1f), chaos01));

            DrawFryer();

            // ---- Crosshair, prompt, charge ----
            if (gm.IsPlaying)
            {
                bool hot = grabber != null && (grabber.Looked != null || grabber.Held != null);
                float cs = hot ? 10f : 5f;
                GUI.color = hot ? new Color(1f, 0.85f, 0.4f, 0.95f) : new Color(1f, 1f, 1f, 0.8f);
                GUI.DrawTexture(new Rect(w / 2f - cs / 2f, h / 2f - cs / 2f, cs, cs), _round);
                GUI.color = Color.white;

                string prompt = null;
                if (grabber != null && grabber.Held != null)
                    prompt = "Holding " + grabber.Held.Describe() + "     [LMB] place   [hold RMB] throw   [scroll] distance";
                else if (grabber != null && grabber.Looked != null)
                    prompt = "[LMB / E]  grab " + grabber.Looked.Describe();
                if (prompt != null)
                {
                    Vector2 size = _center.CalcSize(new GUIContent(prompt));
                    Panel(new Rect(w / 2f - size.x / 2f - 14f, h / 2f + 22f, size.x + 28f, 32f), new Color(0f, 0f, 0f, 0.45f));
                    Shadow(new Rect(0, h / 2f + 25f, w, 26f), prompt, _center, Color.white);
                }

                if (grabber != null && grabber.Charge01 > 0f)
                    RoundBar(new Rect(w / 2f - 70f, h / 2f + 62f, 140f, 10f), grabber.Charge01,
                        Color.Lerp(new Color(1f, 0.9f, 0.4f), new Color(1f, 0.35f, 0.1f), grabber.Charge01));

                Shadow(new Rect(20, h - 28f, w, 24f),
                    "WASD move  |  Shift run  |  Space jump  |  LMB/E grab & place  |  hold RMB throw  |  R restart  |  Esc free mouse", _small, new Color(1f, 1f, 1f, 0.6f));
            }

            DrawBanner(w, h);

            if (gm.CurrentState == GameManager.State.Ready) DrawStart(gm, w, h);
            if (gm.CurrentState == GameManager.State.Ended) DrawResults(gm, w, h);
        }

        // ------------------------------------------------------------------ sections

        void DrawCustomers(float h)
        {
            if (queue == null) return;
            foreach (var c in queue.All)
            {
                if (c == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(c.HeadPosition + Vector3.up * 0.4f);
                if (sp.z <= 0f) continue;
                float dist = sp.z;
                float scale = Mathf.Clamp(5f / dist, 0.6f, 1.3f);
                float x = sp.x, y = h - sp.y;

                if (c.State == CustomerNPC.Mood.Waiting || c.State == CustomerNPC.Mood.Walking)
                {
                    // Order bubble: one samosa icon per samosa still wanted.
                    int n = c.Remaining;
                    float icon = 22f * scale;
                    float bw = Mathf.Max(n * (icon + 3f) + 16f, c.IsVip ? 74f * scale : 0f);
                    float bh = icon + (c.IsVip ? 30f : 14f) * scale;
                    var bubble = new Rect(x - bw / 2f, y - bh - 14f * scale, bw, bh);
                    Panel(bubble, c.IsVip ? new Color(0.35f, 0.25f, 0.02f, 0.85f) : new Color(1f, 1f, 1f, 0.88f));
                    float ix = bubble.x + (bw - n * (icon + 3f) + 3f) / 2f;
                    for (int i = 0; i < n; i++)
                        GUI.DrawTexture(new Rect(ix + i * (icon + 3f), bubble.y + 6f * scale, icon, icon), _samosaIcon);
                    if (c.IsVip)
                    {
                        _tiny.fontSize = Mathf.RoundToInt(12 * scale);
                        Shadow(new Rect(bubble.x, bubble.yMax - 18f * scale, bw, 16f * scale), "VIP  x2 Rs", _tiny, Gold);
                        _tiny.fontSize = 13;
                    }

                    // Patience bar
                    float pw = 64f * scale;
                    RoundBar(new Rect(x - pw / 2f, y - 8f * scale, pw, 8f * scale), c.Patience01,
                        Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.3f, 0.9f, 0.4f), c.Patience01));
                }
                else
                {
                    bool angry = c.State == CustomerNPC.Mood.Angry;
                    Shadow(new Rect(x - 60f, y - 24f, 120f, 24f), angry ? "GRRR!" : ":D", _popupStyle, angry ? ChaosRed : GoodGreen);
                }
            }
        }

        void DrawPopups(float h)
        {
            foreach (var p in _popups)
            {
                Vector3 sp = cam.WorldToScreenPoint(p.pos);
                if (sp.z <= 0f) continue;
                var col = p.color;
                col.a = 1f - Mathf.Clamp01((p.age - 1.2f) / 0.6f);
                float pop = p.age < 0.15f ? Mathf.Lerp(0.5f, 1.15f, p.age / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((p.age - 0.15f) / 0.2f));
                _popupStyle.fontSize = Mathf.RoundToInt(19 * pop);
                Shadow(new Rect(sp.x - 200f, h - sp.y - 16f, 400f, 32f), p.text, _popupStyle, col);
            }
            _popupStyle.fontSize = 18;
        }

        void DrawFryer()
        {
            if (fryer == null) return;
            float y = 112f;
            int count = 0;
            foreach (var s in fryer.Frying) if (s != null) count++;
            float ph = 40f + Mathf.Max(1, count) * 26f;
            Panel(new Rect(16, y, 300, ph), PanelColor);
            Shadow(new Rect(28, y + 6f, 280, 26), "Kadhai", _mid, new Color(1f, 0.75f, 0.3f));
            y += 36f;
            if (count == 0)
            {
                Shadow(new Rect(28, y, 280, 22), "empty: drop a raw samosa in", _small, new Color(1f, 1f, 1f, 0.7f));
                return;
            }
            foreach (var s in fryer.Frying)
            {
                if (s == null) continue;
                // One bar over the whole cook: raw -> golden mark -> perfect window (gold) -> burnt.
                var r = new Rect(28, y + 4f, 180, 14);
                float tGold = s.secondsToGolden / s.secondsToBurnt;
                float tPerfect = Mathf.Min(1f, (s.secondsToGolden + s.perfectWindow) / s.secondsToBurnt);
                Panel(r, new Color(0f, 0f, 0f, 0.6f));
                GUI.color = new Color(1f, 0.8f, 0.2f, 0.35f);
                GUI.DrawTexture(new Rect(r.x + r.width * tGold, r.y, r.width * (tPerfect - tGold), r.height), _white);
                GUI.color = new Color(0.6f, 0.1f, 0.05f, 0.35f);
                GUI.DrawTexture(new Rect(r.x + r.width * tPerfect, r.y, r.width * (1f - tPerfect), r.height), _white);
                Color fill = s.State == Samosa.CookState.Raw ? Samosa.RawColor : s.State == Samosa.CookState.Golden ? Samosa.GoldenColor : new Color(0.45f, 0.3f, 0.2f);
                GUI.color = fill;
                GUI.DrawTexture(new Rect(r.x + 1, r.y + 3, (r.width - 2) * s.Progress01, r.height - 6), _white);
                GUI.color = Color.white;
                // Needle
                GUI.DrawTexture(new Rect(r.x + r.width * s.Progress01 - 1f, r.y - 2f, 2f, r.height + 4f), _white);

                string label; Color lc;
                if (s.IsPerfect) { label = "PULL NOW!"; lc = Gold; }
                else if (s.State == Samosa.CookState.Raw) { label = "frying..."; lc = Color.white; }
                else if (s.State == Samosa.CookState.Golden) { label = "golden"; lc = new Color(1f, 0.7f, 0.3f); }
                else { label = "BURNT"; lc = ChaosRed; }
                if (s.IsHeld) label = "in hand";
                if (s.IsPerfect) GUI.color = new Color(1f, 1f, 1f, 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 8f)));
                Shadow(new Rect(216, y, 100, 22), label, _small, lc);
                GUI.color = Color.white;
                y += 26f;
            }
        }

        void DrawBanner(float w, float h)
        {
            if (string.IsNullOrEmpty(_banner) || _bannerAge > 1.8f) return;
            float s = _bannerAge < 0.2f ? Mathf.Lerp(2f, 1f, _bannerAge / 0.2f) : 1f;
            var col = _bannerColor;
            col.a = 1f - Mathf.Clamp01((_bannerAge - 1.3f) / 0.5f);
            _bannerStyle.fontSize = Mathf.RoundToInt(46 * s);
            Shadow(new Rect(0, h * 0.28f - 30f, w, 60f), _banner, _bannerStyle, col);
            _bannerStyle.fontSize = 46;
        }

        void DrawStart(GameManager gm, float w, float h)
        {
            Dim(0.55f);
            float pw = Mathf.Min(760f, w - 40f), ph = 380f;
            var p = new Rect(w / 2f - pw / 2f, h / 2f - ph / 2f, pw, ph);
            Panel(p, new Color(0.12f, 0.07f, 0.04f, 0.88f));
            float y = p.y + 18f;
            Shadow(new Rect(p.x, y, pw, 64f), "SAMOSAWALA", _title, Gold); y += 66f;
            Shadow(new Rect(p.x, y, pw, 26f), "60 seconds. One kadhai. Hungry street.", _center, new Color(1f, 0.9f, 0.75f)); y += 42f;

            string[] lines =
            {
                "1.  Drop raw samosas from the tray into the kadhai.",
                "2.  Pull them out when they glow golden: PERFECT = bonus cash.",
                "3.  Put them on the green spot. Customers show how many they want.",
                "4.  Combos multiply your cash. VIPs (gold turban) pay double.",
                "5.  Dropped or burnt? Toss it in the kachra dabba to calm the Chaos.",
            };
            foreach (var l in lines)
            {
                Shadow(new Rect(p.x + 50f, y, pw - 60f, 24f), l, _small, Color.white);
                y += 26f;
            }
            y += 14f;
            float blink = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
            Shadow(new Rect(p.x, y, pw, 30f), "Click to open the stall", _center, new Color(0.5f, 1f, 0.5f, blink)); y += 34f;
            if (gm.BestScore > 0) Shadow(new Rect(p.x, y, pw, 24f), "Best score: " + gm.BestScore, _tiny, new Color(1f, 1f, 1f, 0.7f));
        }

        void DrawResults(GameManager gm, float w, float h)
        {
            Dim(0.7f);
            float pw = Mathf.Min(640f, w - 40f), ph = 430f;
            var p = new Rect(w / 2f - pw / 2f, h / 2f - ph / 2f, pw, ph);
            Panel(p, new Color(0.12f, 0.07f, 0.04f, 0.92f));
            float y = p.y + 16f;
            Shadow(new Rect(p.x, y, pw, 36f), gm.EndReason, _center, Gold); y += 44f;

            // Stars
            float sz = 64f;
            float sx = w / 2f - (3 * sz + 2 * 12f) / 2f;
            for (int i = 0; i < 3; i++)
            {
                GUI.color = i < gm.Stars ? Gold : new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(sx + i * (sz + 12f), y, sz, sz), _star);
            }
            GUI.color = Color.white;
            y += sz + 14f;

            Shadow(new Rect(p.x, y, pw, 36f), "Rs " + gm.Cash + " earned", _bigCenter, GoodGreen); y += 42f;
            Shadow(new Rect(p.x, y, pw, 26f), "Samosas sold " + gm.Served + "   Orders done " + gm.OrdersCompleted + "   Perfect " + gm.Perfects + "   Tips Rs " + gm.Tips, _center, Color.white); y += 30f;
            Shadow(new Rect(p.x, y, pw, 26f), "Best combo " + gm.BestCombo + "   Angry " + gm.AngryCustomers + "   Hit " + gm.NpcHits + "   Burnt " + gm.BurntSamosas + "   Messes " + gm.MessEvents + "   Cleaned " + gm.CleanedUp, _center, new Color(1f, 1f, 1f, 0.85f)); y += 30f;
            Shadow(new Rect(p.x, y, pw, 26f), "Chaos " + Mathf.RoundToInt(gm.Chaos) + " / " + Mathf.RoundToInt(gm.maxChaos), _center, ChaosRed); y += 40f;
            Shadow(new Rect(p.x, y, pw, 40f), "Score " + gm.FinalScore + (gm.NewBest ? "   NEW BEST!" : "   (best " + gm.BestScore + ")"), _center, gm.NewBest ? Gold : GoodGreen); y += 44f;
            Shadow(new Rect(p.x, y, pw, 26f), "Press R to play again", _center, new Color(1f, 1f, 1f, 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f))));
        }

        // ------------------------------------------------------------------ drawing helpers

        /// <summary>Filled rounded rectangle (IMGUI draws the rounded corners itself).</summary>
        void Panel(Rect r, Color c)
        {
            float rad = Mathf.Min(8f, r.height * 0.5f, r.width * 0.5f);
            GUI.color = Color.white;
            GUI.DrawTexture(r, _white, ScaleMode.StretchToFill, true, 0f, c, Vector4.zero, new Vector4(rad, rad, rad, rad));
        }

        void RoundBar(Rect r, float t, Color fill)
        {
            Panel(r, new Color(0f, 0f, 0f, 0.6f));
            float fw = (r.width - 4f) * Mathf.Clamp01(t);
            if (fw > 1f)
            {
                float rad = Mathf.Min(6f, (r.height - 4f) * 0.5f, fw * 0.5f);
                GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, fw, r.height - 4), _white, ScaleMode.StretchToFill, true, 0f, fill, Vector4.zero, new Vector4(rad, rad, rad, rad));
            }
        }

        void Vignette(Color c)
        {
            float w = Screen.width, h = Screen.height, e = Mathf.Min(w, h) * 0.12f;
            GUI.color = c;
            GUI.DrawTexture(new Rect(0, 0, w, e), _white);
            GUI.DrawTexture(new Rect(0, h - e, w, e), _white);
            GUI.DrawTexture(new Rect(0, e, e, h - 2 * e), _white);
            GUI.DrawTexture(new Rect(w - e, e, e, h - 2 * e), _white);
            GUI.color = Color.white;
        }

        void Dim(float a)
        {
            GUI.color = new Color(0f, 0f, 0f, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _white);
            GUI.color = Color.white;
        }

        static void Shadow(Rect r, string text, GUIStyle style, Color color)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        // ------------------------------------------------------------------ icon textures

        static Texture2D MakeTriangleIcon(int size, Color c)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            Vector2 a = new Vector2(0.5f, 0.92f), b = new Vector2(0.06f, 0.12f), d = new Vector2(0.94f, 0.12f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float e = Mathf.Min(EdgeDist(p, a, b), Mathf.Min(EdgeDist(p, b, d), EdgeDist(p, d, a)));
                    float alpha = Mathf.Clamp01(e * size * 1.5f + 0.5f);
                    float shade = Mathf.Lerp(0.7f, 1.1f, p.y) * (e < 0.06f ? 0.75f : 1f); // darker crimped rim
                    px[y * size + x] = new Color(c.r * shade, c.g * shade, c.b * shade, alpha);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Signed distance (positive inside, for counter-clockwise a->b) from p to the edge a-b.</summary>
        static float EdgeDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 e = b - a;
            Vector2 n = new Vector2(e.y, -e.x).normalized;
            return -Vector2.Dot(p - a, n);
        }

        static Texture2D MakeStar(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float ang = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? 0.48f : 0.2f;
                pts[i] = new Vector2(0.5f + Mathf.Cos(ang) * r, 0.5f + Mathf.Sin(ang) * r);
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hits = 0; // 4x supersampled point-in-polygon
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                            if (InPoly(new Vector2((x + 0.25f + sx * 0.5f) / size, (y + 0.25f + sy * 0.5f) / size), pts)) hits++;
                    px[y * size + x] = new Color(1f, 1f, 1f, hits / 4f);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static bool InPoly(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        static Texture2D MakeCoin(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    float a = Mathf.Clamp01((1f - d) * size * 0.5f);
                    Color c = d > 0.78f ? new Color(0.85f, 0.6f, 0.1f) : new Color(1f, 0.82f, 0.3f);
                    if (d < 0.5f && d > 0.38f) c = new Color(0.9f, 0.65f, 0.15f); // inner ring
                    float hl = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(size * 0.35f, size * 0.68f)) / (size * 0.3f));
                    c = Color.Lerp(c, Color.white, hl * 0.4f);
                    px[y * size + x] = new Color(c.r, c.g, c.b, a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }
}
