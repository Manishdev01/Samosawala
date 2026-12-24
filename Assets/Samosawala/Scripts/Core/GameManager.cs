using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Samosawala
{
    /// <summary>
    /// Owns the round, the two counters (Cash and Chaos), the combo, difficulty ramp,
    /// rush hour and round stats. Everything else reports into it.
    ///
    /// Economy:
    ///   golden samosa  = Rs 15   (+ Rs 5 if pulled out in the "perfect" window)
    ///   x combo multiplier (x1, x1.5, x2 ... up to x3; any chaos resets it)
    ///   x2 for a VIP customer
    ///   + quick-service tip when an order is finished while patience is high
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Round")]
        [Tooltip("Length of the round in seconds.")]
        public float roundLength = 60f;
        [Tooltip("The stall gets shut down when Chaos reaches this value.")]
        public float maxChaos = 100f;
        [Tooltip("Rush hour starts when this many seconds are left: faster customers, more VIPs.")]
        public float rushHourAt = 20f;

        [Header("Economy")]
        public int samosaPrice = 15;
        public int perfectBonus = 5;
        public int quickTip = 10;
        [Tooltip("Patience left (0-1) needed for the quick-service tip.")]
        public float tipPatience = 0.55f;
        public int maxCombo = 4;

        [Header("Star targets (cash)")]
        public int oneStar = 60;
        public int twoStars = 160;
        public int threeStars = 280;

        public enum State { Ready, Playing, Ended }
        public State CurrentState { get; private set; } = State.Ready;

        public int Cash { get; private set; }
        public float Chaos { get; private set; }
        public float TimeLeft { get; private set; }
        public string EndReason { get; private set; } = "";

        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public float ComboMultiplier => 1f + 0.5f * Mathf.Min(Combo, maxCombo);
        public bool IsRushHour { get; private set; }
        /// <summary>0 at the start of the round, 1 at the end. Drives the difficulty ramp.</summary>
        public float Intensity01 => roundLength <= 0f ? 0f : Mathf.Clamp01(1f - TimeLeft / roundLength);

        // Round stats shown on the results screen.
        public int Served { get; private set; }
        public int OrdersCompleted { get; private set; }
        public int Perfects { get; private set; }
        public int Tips { get; private set; }
        public int AngryCustomers { get; private set; }
        public int BurntSamosas { get; private set; }
        public int MessEvents { get; private set; }
        public int NpcHits { get; private set; }
        public int CleanedUp { get; private set; }

        public int BestScore { get; private set; }
        public bool NewBest { get; private set; }

        public event Action<Vector3, string, Color> OnPopup;
        /// <summary>Big centre-screen banner (rush hour, combo milestones).</summary>
        public event Action<string, Color> OnBanner;

        const string BestKey = "Samosawala.BestScore";

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            Sfx.Init();
            TimeLeft = roundLength;
            BestScore = PlayerPrefs.GetInt(BestKey, 0);
        }

        void Update()
        {
            if (CurrentState == State.Ready)
            {
                // First click locks the cursor and starts the clock.
                if (GameInput.AnyClick) StartRound();
                return;
            }

            if (CurrentState == State.Playing)
            {
                TimeLeft -= Time.deltaTime;
                if (!IsRushHour && TimeLeft <= rushHourAt)
                {
                    IsRushHour = true;
                    Banner("RUSH HOUR!", new Color(1f, 0.55f, 0.15f));
                    Sfx.Play2D(Sfx.Bell, 0.8f);
                }
                if (TimeLeft <= 0f)
                {
                    TimeLeft = 0f;
                    EndRound("Time's up! Stall closed for the day.");
                }
            }

            if (GameInput.RestartPressed) Restart();
        }

        public void StartRound()
        {
            CurrentState = State.Playing;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Sfx.Play2D(Sfx.Bell, 0.6f);
        }

        public bool IsPlaying => CurrentState == State.Playing;

        /// <summary>Pay for one samosa. Returns the amount actually earned.</summary>
        public int SellSamosa(Vector3 at, bool perfect, bool vip)
        {
            if (!IsPlaying) return 0;
            float amount = samosaPrice + (perfect ? perfectBonus : 0);
            amount *= ComboMultiplier;
            if (vip) amount *= 2f;
            int earned = Mathf.RoundToInt(amount);
            Cash += earned;
            Served++;
            if (perfect) Perfects++;

            string label = "+Rs " + earned;
            if (perfect) label += "  PERFECT!";
            if (Combo > 0) label += "  x" + ComboMultiplier.ToString("0.#");
            Popup(at, label, perfect ? new Color(1f, 0.85f, 0.2f) : new Color(0.3f, 1f, 0.4f));
            Sfx.PlayAt(Sfx.Coin, at, 0.8f);
            Fx.Sparkle(at, perfect ? new Color(1f, 0.8f, 0.2f) : new Color(0.5f, 1f, 0.5f));
            return earned;
        }

        /// <summary>Called when a customer has received their whole order.</summary>
        public void CompleteOrder(Vector3 at, float patience01)
        {
            if (!IsPlaying) return;
            OrdersCompleted++;
            if (patience01 >= tipPatience)
            {
                Cash += quickTip;
                Tips += quickTip;
                Popup(at + Vector3.up * 0.3f, "Quick service tip +Rs " + quickTip, new Color(0.5f, 0.9f, 1f));
            }
            Combo++;
            if (Combo > BestCombo) BestCombo = Combo;
            if (Combo >= 2 && Combo <= maxCombo)
            {
                Banner("COMBO x" + ComboMultiplier.ToString("0.#"), new Color(1f, 0.85f, 0.2f));
                Sfx.Play2D(Sfx.Combo, 0.6f);
            }
        }

        public enum ChaosKind { Mess, NpcHit, AngryCustomer, Burnt, BadOrder }

        public void AddChaos(float amount, string label, Vector3 at, ChaosKind kind)
        {
            if (!IsPlaying) return;
            Chaos = Mathf.Min(maxChaos, Chaos + amount);
            switch (kind)
            {
                case ChaosKind.Mess: MessEvents++; break;
                case ChaosKind.NpcHit: NpcHits++; break;
                case ChaosKind.AngryCustomer: AngryCustomers++; break;
                case ChaosKind.Burnt: BurntSamosas++; break;
            }
            if (Combo >= 2) Popup(at + Vector3.up * 0.35f, "Combo lost", new Color(1f, 0.6f, 0.4f));
            Combo = 0;
            Popup(at, label + "  +" + Mathf.RoundToInt(amount) + " Chaos", new Color(1f, 0.35f, 0.25f));
            CameraShake.Shake(Mathf.Clamp(amount / 40f, 0.05f, 0.35f));

            if (Chaos >= maxChaos) EndRound("Total chaos! The stall got shut down.");
        }

        /// <summary>Cleaning up (binning a dropped or burnt samosa) lowers Chaos.</summary>
        public void ReduceChaos(float amount, string label, Vector3 at)
        {
            if (!IsPlaying) return;
            Chaos = Mathf.Max(0f, Chaos - amount);
            CleanedUp++;
            Popup(at, label + "  -" + Mathf.RoundToInt(amount) + " Chaos", new Color(0.45f, 0.85f, 1f));
        }

        public void Popup(Vector3 at, string text, Color color) => OnPopup?.Invoke(at, text, color);
        public void Banner(string text, Color color) => OnBanner?.Invoke(text, color);

        void EndRound(string reason)
        {
            if (CurrentState == State.Ended) return;
            CurrentState = State.Ended;
            EndReason = reason;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            int score = FinalScore;
            if (score > BestScore)
            {
                NewBest = BestScore > 0 || score > 0;
                BestScore = score;
                PlayerPrefs.SetInt(BestKey, score);
                PlayerPrefs.Save();
            }
        }

        public bool ShutDown => Chaos >= maxChaos;

        public int FinalScore => Mathf.Max(0, Cash * 10 - Mathf.RoundToInt(Chaos) * 5 + BestCombo * 25);

        /// <summary>0-3 stars from cash; getting shut down caps it at one star.</summary>
        public int Stars
        {
            get
            {
                int s = Cash >= threeStars ? 3 : Cash >= twoStars ? 2 : Cash >= oneStar ? 1 : 0;
                return ShutDown ? Mathf.Min(s, 1) : s;
            }
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            if (scene.buildIndex < 0)
            {
                // Scene isn't in Build Settings: reload it straight from its asset path.
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene.buildIndex);
        }
    }
}
