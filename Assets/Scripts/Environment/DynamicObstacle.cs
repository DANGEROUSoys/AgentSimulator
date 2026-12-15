using UnityEngine;

namespace AgentSimulator.Environment
{
    [RequireComponent(typeof(Rigidbody))]
    public class DynamicObstacle : MonoBehaviour
    {
        [Header("Patrol Settings (Local to Parent)")]
        [SerializeField] private Vector3 _localPointA = new Vector3(-2f, 0.25f, 1.65f);
        [SerializeField] private Vector3 _localPointB = new Vector3(2f, 0.25f, 1.65f);
        [SerializeField] private float _speed = 1.4f;
        [SerializeField, Range(0f, 1f)] private float _initialPhase = 0f;

        private Rigidbody _rb;
        private float _elapsed;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            ConfigureRigidbody();
            ResetObstacle();
        }

        private void FixedUpdate()
        {
            Vector3 worldA = ToWorldPoint(_localPointA);
            Vector3 worldB = ToWorldPoint(_localPointB);
            float distance = Vector3.Distance(worldA, worldB);
            if (distance < 0.001f || _speed <= 0f)
            {
                return;
            }

            _elapsed += Time.fixedDeltaTime;
            float t = Mathf.PingPong((_elapsed * _speed / distance) + _initialPhase * 2f, 1f);
            Vector3 nextWorldPos = Vector3.Lerp(worldA, worldB, t);
            _rb.MovePosition(nextWorldPos);
        }

        public void Configure(Vector3 localPointA, Vector3 localPointB, float speed, float initialPhase)
        {
            _localPointA = localPointA;
            _localPointB = localPointB;
            _speed = speed;
            _initialPhase = Mathf.Clamp01(initialPhase);
            ResetObstacle();
        }

        public void ResetObstacle()
        {
            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody>();
                ConfigureRigidbody();
            }

            _elapsed = 0f;
            float t = Mathf.PingPong(_initialPhase * 2f, 1f);
            Vector3 localPos = Vector3.Lerp(_localPointA, _localPointB, t);
            transform.localPosition = localPos;
            if (_rb != null)
            {
                _rb.position = ToWorldPoint(localPos);
            }
        }

        private void ConfigureRigidbody()
        {
            if (_rb == null)
            {
                return;
            }

            _rb.isKinematic = true;
            _rb.useGravity = false;
            _rb.interpolation = RigidbodyInterpolation.None;
        }

        private Vector3 ToWorldPoint(Vector3 localPoint)
        {
            return transform.parent != null
                ? transform.parent.TransformPoint(localPoint)
                : localPoint;
        }
    }
}
