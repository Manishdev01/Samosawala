using UnityEngine;

namespace Samosawala
{
    /// <summary>Small trauma-based camera shake for impacts, throws and chaos events.</summary>
    public class CameraShake : MonoBehaviour
    {
        static CameraShake _instance;
        float _trauma;
        Vector3 _basePos;

        [SerializeField] float maxOffset = 0.08f;
        [SerializeField] float maxRoll = 3f;
        [SerializeField] float decay = 1.8f;

        void Awake()
        {
            _instance = this;
            _basePos = transform.localPosition;
        }

        public static void Shake(float amount)
        {
            if (_instance != null) _instance._trauma = Mathf.Clamp01(_instance._trauma + amount);
        }

        void LateUpdate()
        {
            float s = _trauma * _trauma;
            float t = Time.unscaledTime * 25f;
            transform.localPosition = _basePos + new Vector3(
                (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f,
                (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f, 0f) * maxOffset * s;
            var e = transform.localEulerAngles;
            e.z = (Mathf.PerlinNoise(t, t) - 0.5f) * 2f * maxRoll * s;
            transform.localEulerAngles = e;
            _trauma = Mathf.Max(0f, _trauma - decay * Time.unscaledDeltaTime);
        }
    }
}
