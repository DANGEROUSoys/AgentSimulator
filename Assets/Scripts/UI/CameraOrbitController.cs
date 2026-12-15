using UnityEngine;

namespace AgentSimulator.UI
{
    public class CameraOrbitController : MonoBehaviour
    {
        [SerializeField] private Vector3 _target = new Vector3(0f, 0.2f, 0f);
        [SerializeField] private float _distance = 13.5f;
        [SerializeField] private float _yaw = 0f;
        [SerializeField] private float _pitch = 58f;
        [SerializeField] private float _orbitSpeed = 180f;
        [SerializeField] private float _zoomSpeed = 6f;

        private void LateUpdate()
        {
            if (Input.GetMouseButton(1))
            {
                _yaw += Input.GetAxis("Mouse X") * _orbitSpeed * Time.unscaledDeltaTime;
                _pitch -= Input.GetAxis("Mouse Y") * _orbitSpeed * Time.unscaledDeltaTime;
                _pitch = Mathf.Clamp(_pitch, 20f, 88f);
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                _distance = Mathf.Clamp(_distance - scroll * _zoomSpeed, 6f, 24f);
            }

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = _target - (rot * Vector3.forward * _distance);
            transform.LookAt(_target);
        }
    }
}
