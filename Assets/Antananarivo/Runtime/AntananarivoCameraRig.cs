using UnityEngine;

namespace Antananarivo
{
    [RequireComponent(typeof(Camera))]
    public sealed class AntananarivoCameraRig : MonoBehaviour
    {
        public Transform target;
        public AntananarivoDriveController controller;
        [Min(0.01f)] public float springDamping = 5f;
        [Min(0.01f)] public float springFrequency = 2.2f;
        [Range(35f, 100f)] public float baseFov = 62f;
        [Range(1f, 40f)] public float speedFov = 18f;

        private Camera cam;
        private Vector3 cameraVelocity;
        private Vector3 shakeOffset;
        private float shakePhase;
        private float previousSteer;
        private float cutCooldown;
        private int view;
        private bool wasAirborne;
        private float previousSpeed;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.fieldOfView = baseFov;
        }

        private void LateUpdate()
        {
            if (target == null) return;
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            float speed = controller != null ? controller.NormalizedSpeed : 0f;
            bool airborne = controller != null && controller.IsAirborne;
            float steer = controller != null ? controller.Steer : 0f;
            float normalizedSpeed = controller != null ? controller.NormalizedSpeed : 0f;
            cutCooldown -= dt;
            if (cutCooldown <= 0f)
            {
                if (airborne && !wasAirborne) SetView(3);
                else if (!airborne && wasAirborne) SetView(0);
                else if (Mathf.Abs(steer) > 0.8f && Mathf.Abs(previousSteer) <= 0.8f) SetView(1);
                else if (Mathf.Abs(steer) > 0.42f && Mathf.Abs(previousSteer) <= 0.42f) SetView(2);
                else if (normalizedSpeed > 0.65f && previousSpeed <= 0.65f) SetView(2);
                else if (Mathf.Abs(steer) < 0.22f && normalizedSpeed < 0.6f && view != 3) SetView(0);
            }
            wasAirborne = airborne;
            previousSteer = steer;
            previousSpeed = normalizedSpeed;

            Vector3 localOffset;
            Vector3 lookOffset;
            switch (view)
            {
                case 1:
                    localOffset = new Vector3(1.2f, 0.55f, 1.45f);
                    lookOffset = new Vector3(0f, 0.15f, 7f);
                    break;
                case 2:
                    localOffset = new Vector3(0f, 1.05f, 1.05f);
                    lookOffset = new Vector3(0f, 0.1f, 9f);
                    break;
                case 3:
                    localOffset = new Vector3(0f, 27f, -2f);
                    lookOffset = Vector3.zero;
                    break;
                default:
                    localOffset = new Vector3(0f, 3.1f, -7.5f);
                    lookOffset = new Vector3(0f, 0.8f, 5f);
                    break;
            }

            Vector3 desiredPosition = target.TransformPoint(localOffset);
            Vector3 acceleration = (desiredPosition - transform.position) * springFrequency * springFrequency
                                   - cameraVelocity * 2f * springDamping * springFrequency;
            cameraVelocity += acceleration * dt;
            transform.position += cameraVelocity * dt;
            Vector3 desiredLook = target.TransformPoint(lookOffset);
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(desiredLook - transform.position, Vector3.up), 1f - Mathf.Exp(-5f * dt));

            shakePhase += dt * (5f + speed * 19f);
            float bumps = controller != null ? controller.BumpShake : 0f;
            float shakeStrength = (0.008f + speed * 0.035f + bumps * 0.08f) * (1f + Mathf.Abs(steer) * 0.7f);
            Vector3 targetShake = new Vector3(
                Mathf.PerlinNoise(shakePhase, 0.11f) - 0.5f,
                Mathf.PerlinNoise(0.29f, shakePhase) - 0.5f,
                0f) * shakeStrength;
            shakeOffset = Vector3.Lerp(shakeOffset, targetShake, 1f - Mathf.Exp(-9f * dt));
            transform.position += transform.right * shakeOffset.x + transform.up * shakeOffset.y;

            float targetFov = baseFov + speedFov * speed
                              - (controller != null ? controller.Brake * 5f : 0f)
                              - (controller != null && controller.Steer * controller.Steer > 0.8f ? 3f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-3.2f * dt));
        }

        private void SetView(int next)
        {
            view = next;
            cutCooldown = 1.25f;
        }
    }
}
