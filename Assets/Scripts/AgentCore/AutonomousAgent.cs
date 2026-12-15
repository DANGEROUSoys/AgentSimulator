using System;
using System.Collections;
using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;
using UnityEngine;

namespace AgentSimulator.AgentCore
{
    using AgentSimulator.Environment;

    public enum ControlMode
    {
        Discrete = 0,
        Continuous = 1
    }

    public readonly struct EpisodeResult
    {
        public EpisodeResult(
            int episodeIndex,
            float totalReward,
            bool isSuccess,
            int collisions,
            int steps,
            float pathLength,
            float optimalDistance)
        {
            EpisodeIndex = episodeIndex;
            TotalReward = totalReward;
            IsSuccess = isSuccess;
            Collisions = collisions;
            Steps = steps;
            PathLength = pathLength;
            OptimalDistance = optimalDistance;
        }

        public int EpisodeIndex { get; }
        public float TotalReward { get; }
        public bool IsSuccess { get; }
        public int Collisions { get; }
        public int Steps { get; }
        public float PathLength { get; }
        public float OptimalDistance { get; }

        public float PathEfficiency => PathLength > 0.001f
            ? Mathf.Clamp01(OptimalDistance / Mathf.Max(PathLength, OptimalDistance))
            : 0f;
    }

    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(BehaviorParameters))]
    public class AutonomousAgent : Agent
    {
        private const int VectorObservationCount = 7;
        private const int DiscreteBranchSize = 4;
        private const int ContinuousActionCount = 2;
        private const float CollisionDebounceSeconds = 0.1f;

        [Header("Scene References")]
        [SerializeField] private ArenaController _arenaController;
        [SerializeField] private Transform _goal;
        [SerializeField] private Renderer _groundRenderer;

        [Header("Control & Movement")]
        [SerializeField] private ControlMode _controlMode = ControlMode.Continuous;
        [SerializeField] private float _moveSpeed = 2.2f;
        [SerializeField] private float _rotationSpeed = 180f;
        [SerializeField] private float _areaHalfSize = 4.5f;

        [Header("Ray Sensor Settings")]
        [SerializeField] private bool _useRaySensors = true;
        [SerializeField] private float _rayLength = 6f;
        [SerializeField] private int _raysPerDirection = 6;
        [SerializeField] private float _maxRayDegrees = 120f;
        [SerializeField] private float _sphereCastRadius = 0.1f;
        [SerializeField] private float _startVerticalOffset = 0.2f;
        [SerializeField] private float _endVerticalOffset = 0.2f;
        [SerializeField, Range(1, 10)] private int _observationStacks = 4;
        [SerializeField] private LayerMask _rayLayerMask = (1 << 3) | (1 << 6) | (1 << 7);

        [Header("Reward Shaping")]
        [SerializeField] private bool _useDistanceShaping = true;
        [SerializeField] private float _distanceRewardScale = 0.03f;

        [Header("Visual Diagnostics")]
        [SerializeField] private bool _enableGroundFlash = true;
        [SerializeField] private bool _showTrajectory = false;
        [SerializeField] private bool _showRayVisualizer = false;

        private Rigidbody _rb;
        private Collider _collider;
        private Renderer _renderer;
        private BehaviorParameters _behaviorParameters;
        private RayPerceptionSensorComponent3D _raySensor;
        private TrailRenderer _trailRenderer;
        private LineRenderer[] _rayLines;
        private Transform _rayVisualRoot;

        private Color _defaultGroundColor = Color.white;
        private Coroutine _flashGroundCoroutine;
        private readonly Color _idleAgentColor = new Color(0.08f, 0.45f, 0.18f);

        private int _currentEpisode;
        private int _episodeSteps;
        private int _episodeCollisions;
        private float _episodeReward;
        private float _pathLength;
        private float _optimalDistance;
        private float _previousGoalDistance;
        private float _currentAngularSpeedDeg;
        private float _lastCollisionTime = -10f;
        private Vector3 _lastTrackedLocalPos;
        private bool _episodeActive;
        private bool _episodeReported;

        public ControlMode CurrentControlMode => _controlMode;
        public int ObservationStacks => Mathf.Max(1, _observationStacks);
        public int CurrentEpisode => _currentEpisode;
        public float CumulativeRewardValue => _episodeReward;
        public int CurrentEpisodeCollisions => _episodeCollisions;
        public bool ShowTrajectory => _showTrajectory;
        public bool ShowRayVisualizer => _showRayVisualizer;

        public event Action<EpisodeResult> OnEpisodeCompleted;
        public event Action OnCollisionOccurred;

        public override void Initialize()
        {
            _rb = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            _renderer = GetComponent<Renderer>();
            _behaviorParameters = GetComponent<BehaviorParameters>();
            _trailRenderer = GetComponent<TrailRenderer>();

            if (_arenaController == null)
            {
                _arenaController = GetComponentInParent<ArenaController>();
            }

            if (_groundRenderer != null)
            {
                _defaultGroundColor = _groundRenderer.material.color;
            }

            ConfigureRigidbody();
            ConfigureFrictionlessMaterial();
            SyncBehaviorActionSpec(_controlMode);

            if (_useRaySensors)
            {
                SetupRaySensor();
            }

            ApplyVisualToggles();
        }

        protected override void OnDisable()
        {
            _episodeActive = false;
            base.OnDisable();
        }

        private void FixedUpdate()
        {
            if (!_episodeActive)
            {
                return;
            }

            Vector3 currentLocal = transform.localPosition;
            Vector2 deltaXZ = new Vector2(
                currentLocal.x - _lastTrackedLocalPos.x,
                currentLocal.z - _lastTrackedLocalPos.z);
            _pathLength += deltaXZ.magnitude;
            _lastTrackedLocalPos = currentLocal;

            if (_showRayVisualizer)
            {
                UpdateRayVisualizer();
            }
        }

        public void ConfigureControlMode(ControlMode mode)
        {
            _controlMode = mode;
            SyncBehaviorActionSpec(mode);
        }

        public void RestartClean()
        {
            _episodeReported = true;
            EndEpisode();
        }

        public void ResetSession()
        {
            _episodeReported = true;
            EndEpisode();
            _currentEpisode = 0;
        }

        public void SetVisualDiagnostics(bool showTrajectory, bool showRays)
        {
            _showTrajectory = showTrajectory;
            _showRayVisualizer = showRays;
            ApplyVisualToggles();
        }

        public override void OnEpisodeBegin()
        {
            if (_episodeActive && !_episodeReported)
            {
                EmitEpisodeResult(isSuccess: false);
            }

            if (_enableGroundFlash && _groundRenderer != null && _currentEpisode > 0 && Mathf.Abs(_episodeReward) > 1e-5f)
            {
                Color flashColor = _episodeReward > 0f ? new Color(0.55f, 0.92f, 0.62f) : new Color(0.95f, 0.55f, 0.55f);
                if (_flashGroundCoroutine != null)
                {
                    StopCoroutine(_flashGroundCoroutine);
                }

                _flashGroundCoroutine = StartCoroutine(FlashGround(flashColor, 1.5f));
            }

            _currentEpisode++;
            _episodeSteps = 0;
            _episodeCollisions = 0;
            _episodeReward = 0f;
            _pathLength = 0f;
            _currentAngularSpeedDeg = 0f;
            _lastCollisionTime = -10f;
            _episodeReported = false;
            _episodeActive = true;

            if (_renderer != null)
            {
                _renderer.material.color = _idleAgentColor;
            }

            ResetPhysicsMotion();

            if (_arenaController != null)
            {
                _arenaController.ResetArenaForEpisode(transform, _goal);
            }
            else
            {
                transform.localRotation = Quaternion.identity;
                transform.localPosition = new Vector3(0f, 0.15f, 0f);
            }

            _lastTrackedLocalPos = transform.localPosition;
            _optimalDistance = ComputeGoalDistanceXZ();
            _previousGoalDistance = _optimalDistance;

            if (_trailRenderer != null)
            {
                _trailRenderer.Clear();
            }

            if (_showRayVisualizer)
            {
                UpdateRayVisualizer();
            }
        }

        public override void CollectObservations(VectorSensor sensor)
        {
            float invHalf = _areaHalfSize > 0.01f ? 1f / _areaHalfSize : 1f;

            Vector3 localGoalOffset = _goal != null
                ? transform.InverseTransformPoint(_goal.position)
                : Vector3.zero;
            sensor.AddObservation(localGoalOffset.x * invHalf);
            sensor.AddObservation(localGoalOffset.z * invHalf);

            sensor.AddObservation(transform.localPosition.x * invHalf);
            sensor.AddObservation(transform.localPosition.z * invHalf);
            sensor.AddObservation((transform.localRotation.eulerAngles.y / 360f) * 2f - 1f);

            float forwardSpeed = _rb != null
                ? Vector3.Dot(_rb.linearVelocity, transform.forward) / Mathf.Max(_moveSpeed, 0.01f)
                : 0f;
            float angularSpeedNorm = _currentAngularSpeedDeg / Mathf.Max(_rotationSpeed, 0.01f);

            sensor.AddObservation(Mathf.Clamp(forwardSpeed, -1.5f, 1.5f));
            sensor.AddObservation(Mathf.Clamp(angularSpeedNorm, -1.5f, 1.5f));
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            if (!_episodeActive)
            {
                return;
            }

            if (_controlMode == ControlMode.Discrete)
            {
                ApplyDiscreteControl(actions.DiscreteActions);
            }
            else
            {
                ApplyContinuousControl(actions.ContinuousActions);
            }

            if (_useDistanceShaping && _goal != null)
            {
                float currentGoalDistance = ComputeGoalDistanceXZ();
                float deltaDistance = _previousGoalDistance - currentGoalDistance;
                AddReward(deltaDistance * _distanceRewardScale);
                _previousGoalDistance = currentGoalDistance;
            }

            float stepPenalty = MaxStep > 0 ? -0.1f / MaxStep : -0.0002f;
            AddReward(stepPenalty);
            _episodeSteps++;
            _episodeReward = GetCumulativeReward();
        }

        private float ComputeGoalDistanceXZ()
        {
            if (_goal == null)
            {
                return 0f;
            }

            return Vector2.Distance(
                new Vector2(transform.localPosition.x, transform.localPosition.z),
                new Vector2(_goal.localPosition.x, _goal.localPosition.z));
        }

        public override void Heuristic(in ActionBuffers actionsOut)
        {
            if (_controlMode == ControlMode.Discrete)
            {
                var discrete = actionsOut.DiscreteActions;
                discrete[0] = 0;

                if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W))
                {
                    discrete[0] = 1;
                }
                else if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A))
                {
                    discrete[0] = 2;
                }
                else if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D))
                {
                    discrete[0] = 3;
                }
            }
            else
            {
                var continuous = actionsOut.ContinuousActions;
                float linear = 0f;
                float angular = 0f;

                if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) linear += 1f;
                if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) linear -= 1f;
                if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) angular += 1f;
                if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) angular -= 1f;

                continuous[0] = Mathf.Clamp(linear, -1f, 1f);
                continuous[1] = Mathf.Clamp(angular, -1f, 1f);
            }
        }

        private void ApplyDiscreteControl(ActionSegment<int> act)
        {
            float linearInput = 0f;
            float angularInput = 0f;

            switch (act[0])
            {
                case 1:
                    linearInput = 1f;
                    break;
                case 2:
                    angularInput = -1f;
                    break;
                case 3:
                    angularInput = 1f;
                    break;
            }

            ApplyPhysicsVelocities(linearInput, angularInput);
        }

        private void ApplyContinuousControl(ActionSegment<float> act)
        {
            float linearInput = Mathf.Clamp(act[0], -1f, 1f);
            float angularInput = Mathf.Clamp(act[1], -1f, 1f);
            ApplyPhysicsVelocities(linearInput, angularInput);
        }

        private void ApplyPhysicsVelocities(float linearInput, float angularInput)
        {
            if (_rb == null)
            {
                return;
            }

            _currentAngularSpeedDeg = angularInput * _rotationSpeed;
            if (Mathf.Abs(_currentAngularSpeedDeg) > 0.01f)
            {
                Quaternion deltaRot = Quaternion.Euler(0f, _currentAngularSpeedDeg * Time.fixedDeltaTime, 0f);
                _rb.MoveRotation(_rb.rotation * deltaRot);
            }

            Vector3 forwardVel = transform.forward * (linearInput * _moveSpeed);
            _rb.linearVelocity = new Vector3(forwardVel.x, _rb.linearVelocity.y, forwardVel.z);
        }

        private void ResetPhysicsMotion()
        {
            if (_rb == null)
            {
                return;
            }

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }

        private void ConfigureRigidbody()
        {
            if (_rb == null)
            {
                return;
            }

            _rb.useGravity = true;
            _rb.isKinematic = false;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0.05f;
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
        }

        private void ConfigureFrictionlessMaterial()
        {
            if (_collider == null || _collider.sharedMaterial != null)
            {
                return;
            }

            var mat = new PhysicsMaterial("AgentFrictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            _collider.sharedMaterial = mat;
        }

        private void SyncBehaviorActionSpec(ControlMode mode)
        {
            if (_behaviorParameters == null)
            {
                _behaviorParameters = GetComponent<BehaviorParameters>();
            }

            if (_behaviorParameters == null)
            {
                return;
            }

            _behaviorParameters.BrainParameters.VectorObservationSize = VectorObservationCount;
            _behaviorParameters.BrainParameters.NumStackedVectorObservations = Mathf.Max(1, _observationStacks);
            _behaviorParameters.BrainParameters.ActionSpec = mode == ControlMode.Discrete
                ? ActionSpec.MakeDiscrete(DiscreteBranchSize)
                : ActionSpec.MakeContinuous(ContinuousActionCount);
        }

        private void SetupRaySensor()
        {
            _raySensor = GetComponent<RayPerceptionSensorComponent3D>();
            if (_raySensor == null)
            {
                _raySensor = gameObject.AddComponent<RayPerceptionSensorComponent3D>();
            }

            _raySensor.SensorName = "AgentRaySensor";
            _raySensor.RayLength = _rayLength;
            _raySensor.RaysPerDirection = _raysPerDirection;
            _raySensor.MaxRayDegrees = _maxRayDegrees;
            _raySensor.SphereCastRadius = _sphereCastRadius;
            _raySensor.StartVerticalOffset = _startVerticalOffset;
            _raySensor.EndVerticalOffset = _endVerticalOffset;
            _raySensor.ObservationStacks = Mathf.Max(1, _observationStacks);
            _raySensor.RayLayerMask = _rayLayerMask;
            _raySensor.DetectableTags = new List<string> { "Wall", "Obstacle", "Goal" };
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_episodeActive && !_episodeReported && other.CompareTag("Goal"))
            {
                GoalReached();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_episodeActive || !IsHazardCollider(collision.gameObject))
            {
                return;
            }

            AddReward(-0.05f);
            _episodeReward = GetCumulativeReward();

            if (Time.time - _lastCollisionTime >= CollisionDebounceSeconds)
            {
                _lastCollisionTime = Time.time;
                _episodeCollisions++;
                OnCollisionOccurred?.Invoke();
            }

            if (_renderer != null)
            {
                _renderer.material.color = Color.red;
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            if (!_episodeActive || !IsHazardCollider(collision.gameObject))
            {
                return;
            }

            AddReward(-0.01f * Time.fixedDeltaTime);
            _episodeReward = GetCumulativeReward();
        }

        private void OnCollisionExit(Collision collision)
        {
            if (IsHazardCollider(collision.gameObject) && _renderer != null)
            {
                _renderer.material.color = _idleAgentColor;
            }
        }

        private static bool IsHazardCollider(GameObject obj)
        {
            return obj.CompareTag("Wall") || obj.CompareTag("Obstacle");
        }

        private void GoalReached()
        {
            AddReward(1.0f);
            _episodeReward = GetCumulativeReward();
            EmitEpisodeResult(isSuccess: true);
            EndEpisode();
        }

        private void EmitEpisodeResult(bool isSuccess)
        {
            _episodeReported = true;
            var result = new EpisodeResult(
                _currentEpisode,
                _episodeReward,
                isSuccess,
                _episodeCollisions,
                _episodeSteps,
                _pathLength,
                _optimalDistance);
            OnEpisodeCompleted?.Invoke(result);
        }

        private IEnumerator FlashGround(Color flashColor, float duration)
        {
            float elapsed = 0f;
            _groundRenderer.material.color = flashColor;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _groundRenderer.material.color = Color.Lerp(flashColor, _defaultGroundColor, elapsed / duration);
                yield return null;
            }

            _groundRenderer.material.color = _defaultGroundColor;
        }

        private void ApplyVisualToggles()
        {
            if (_trailRenderer != null)
            {
                _trailRenderer.emitting = _showTrajectory;
                _trailRenderer.enabled = _showTrajectory;
                if (!_showTrajectory)
                {
                    _trailRenderer.Clear();
                }
            }

            if (_showRayVisualizer)
            {
                EnsureRayLinesCreated();
                SetRayLinesActive(true);
                UpdateRayVisualizer();
            }
            else if (_rayLines != null)
            {
                SetRayLinesActive(false);
            }
        }

        private void EnsureRayLinesCreated()
        {
            int totalRays = 1 + 2 * _raysPerDirection;
            if (_rayLines != null && _rayLines.Length == totalRays)
            {
                return;
            }

            if (_rayVisualRoot == null)
            {
                var rootGo = new GameObject("RayVisualizer");
                rootGo.transform.SetParent(transform, false);
                _rayVisualRoot = rootGo.transform;
            }

            _rayLines = new LineRenderer[totalRays];
            Shader lineShader = Shader.Find("Sprites/Default");

            for (int i = 0; i < totalRays; i++)
            {
                var lineGo = new GameObject($"Ray_{i}");
                lineGo.transform.SetParent(_rayVisualRoot, false);

                var lr = lineGo.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.03f;
                lr.endWidth = 0.015f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                if (lineShader != null)
                {
                    lr.material = new Material(lineShader);
                }

                _rayLines[i] = lr;
            }
        }

        private void SetRayLinesActive(bool active)
        {
            if (_rayLines == null)
            {
                return;
            }

            for (int i = 0; i < _rayLines.Length; i++)
            {
                if (_rayLines[i] != null)
                {
                    _rayLines[i].enabled = active;
                }
            }
        }

        private void UpdateRayVisualizer()
        {
            if (_rayLines == null)
            {
                return;
            }

            int totalRays = _rayLines.Length;
            float[] angles = GetRayAngles(_raysPerDirection, _maxRayDegrees);

            for (int i = 0; i < totalRays && i < angles.Length; i++)
            {
                LineRenderer lr = _rayLines[i];
                if (lr == null)
                {
                    continue;
                }

                Vector3 startWorld = transform.TransformPoint(new Vector3(0f, _startVerticalOffset, 0f));
                Vector3 endLocal = Quaternion.Euler(0f, angles[i], 0f) * Vector3.forward * _rayLength;
                endLocal.y += _endVerticalOffset;
                Vector3 endWorld = transform.TransformPoint(endLocal);
                Vector3 dir = (endWorld - startWorld).normalized;

                Color rayColor = new Color(0.2f, 0.75f, 0.35f, 0.55f);
                Vector3 hitPoint = startWorld + dir * _rayLength;

                if (Physics.SphereCast(startWorld, _sphereCastRadius, dir, out RaycastHit hit, _rayLength, _rayLayerMask))
                {
                    hitPoint = hit.point;
                    rayColor = hit.collider.CompareTag("Goal")
                        ? new Color(0.15f, 0.5f, 0.95f, 0.9f)
                        : new Color(0.9f, 0.2f, 0.2f, 0.85f);
                }

                lr.SetPosition(0, startWorld);
                lr.SetPosition(1, hitPoint);
                lr.startColor = rayColor;
                lr.endColor = rayColor;
            }
        }

        private static float[] GetRayAngles(int raysPerDirection, float maxRayDegrees)
        {
            int count = 2 * raysPerDirection + 1;
            float[] angles = new float[count];
            angles[0] = 0f;

            if (raysPerDirection <= 0)
            {
                return angles;
            }

            float delta = maxRayDegrees / raysPerDirection;
            int idx = 1;
            for (int i = 1; i <= raysPerDirection; i++)
            {
                angles[idx++] = -i * delta;
                angles[idx++] = i * delta;
            }

            return angles;
        }
    }
}
