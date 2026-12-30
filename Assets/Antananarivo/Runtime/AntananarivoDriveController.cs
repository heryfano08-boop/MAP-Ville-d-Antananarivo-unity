using UnityEngine;

namespace Antananarivo
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class AntananarivoDriveController : MonoBehaviour
    {
        [Header("Driving")]
        public float acceleration = 8200f;
        public float braking = 11500f;
        public float maxSpeed = 46f;
        public float steeringTorque = 5400f;
        public float rearGrip = 0.72f;
        [Header("Suspension")]
        public float springStrength = 26000f;
        public float damperStrength = 3600f;
        public float restLength = 0.48f;
        public float wheelRadius = 0.34f;

        private readonly Vector3[] wheelPoints =
        {
            new Vector3(-0.88f, 0.48f, 1.28f), new Vector3(0.88f, 0.48f, 1.28f),
            new Vector3(-0.88f, 0.48f, -1.28f), new Vector3(0.88f, 0.48f, -1.28f)
        };
        private readonly float[] previousLengths = new float[4];
        private readonly bool[] grounded = new bool[4];
        private readonly bool[] offRoad = new bool[4];
        private ParticleSystem[] dust;
        private ParticleSystem[] leaves;
        private Material particleMaterial;
        private Rigidbody body;
        private EngineAudioSynth engine;
        private float throttleInput;
        private float steerInput;
        private float brakeInput;
        private float throttle;
        private float steer;
        private float brake;
        private float airborneTime;
        private bool slowMotion;
        private float originalTimeScale;
        private float originalFixedDeltaTime;
        private bool hasPhysicsTick;
        private bool wasAirborne;
        private float bumpShake;

        public float Speed => body == null ? 0f : body.velocity.magnitude;
        public float NormalizedSpeed => Mathf.Clamp01(Speed / maxSpeed);
        public float Steer => steer;
        public float Brake => brake;
        public float BumpShake => bumpShake;
        public bool IsAirborne => !grounded[0] && !grounded[1] && !grounded[2] && !grounded[3];

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.maxAngularVelocity = 3.5f;
            originalTimeScale = Time.timeScale;
            originalFixedDeltaTime = Time.fixedDeltaTime;
            engine = gameObject.AddComponent<EngineAudioSynth>();
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null) particleShader = Shader.Find("Particles/Standard Unlit");
            if (particleShader != null) particleMaterial = new Material(particleShader) { name = "Wheel debris particles" };
            dust = new ParticleSystem[4];
            leaves = new ParticleSystem[4];
            for (int i = 0; i < wheelPoints.Length; i++)
            {
                dust[i] = CreateDust(i);
                leaves[i] = CreateLeaves(i);
            }
        }

        private void Update()
        {
            ReadInput();
            throttle = Mathf.MoveTowards(throttle, throttleInput, Time.deltaTime * (throttleInput > throttle ? 2.2f : 3.8f));
            steer = Mathf.MoveTowards(steer, steerInput, Time.deltaTime * 4.5f);
            brake = Mathf.MoveTowards(brake, brakeInput, Time.deltaTime * 5f);
            if (engine != null) engine.SetEngineLoad(NormalizedSpeed, throttle, brake);
            UpdateDust();
            HandleAirborneSlowMotion();
            if (hasPhysicsTick && engine != null && IsAirborne != wasAirborne)
                engine.TriggerImpact(IsAirborne ? 0.16f : 0.72f);
            if (hasPhysicsTick) wasAirborne = IsAirborne;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 velocity = body.velocity;
            float speed = velocity.magnitude;
            Vector3 forward = transform.forward;
            float forwardSpeed = Vector3.Dot(velocity, forward);
            float speedFactor = Mathf.Clamp01(1f - speed / maxSpeed);
            body.AddForce(forward * (throttle * acceleration * speedFactor), ForceMode.Force);
            body.AddForce(-forward * (brake * braking * Mathf.Clamp(forwardSpeed / 2f, -1f, 1f)), ForceMode.Force);
            body.AddForce(-velocity * (0.18f + speed * 0.006f), ForceMode.Force);

            float steering = steer * steeringTorque * Mathf.Clamp01(speed / 5f);
            body.AddTorque(Vector3.up * steering, ForceMode.Force);
            Vector3 localVelocity = transform.InverseTransformDirection(velocity);
            float rearGripScale = Mathf.Abs(steer) > 0.48f && speed > 8f ? rearGrip : 1f;
            body.AddForce(-transform.right * localVelocity.x * (grounded[2] || grounded[3] ? 4.2f * rearGripScale : 0.7f), ForceMode.Force);
            body.AddForce(-transform.right * localVelocity.x * (grounded[0] || grounded[1] ? 7f : 0.7f), ForceMode.Force);
            body.AddTorque(Vector3.up * -localVelocity.x * 130f, ForceMode.Force);

            bumpShake = Mathf.MoveTowards(bumpShake, 0f, dt * 1.6f);
            for (int i = 0; i < wheelPoints.Length; i++)
            {
                Vector3 origin = transform.TransformPoint(wheelPoints[i]);
                if (Physics.Raycast(origin, -transform.up, out RaycastHit hit, restLength + wheelRadius + 0.24f))
                {
                    float length = Mathf.Max(0.05f, hit.distance - wheelRadius);
                    float compression = Mathf.Clamp01((restLength - length) / restLength);
                    float compressionVelocity = (previousLengths[i] - length) / Mathf.Max(dt, 0.001f);
                    float force = Mathf.Max(0f, compression * springStrength + compressionVelocity * damperStrength);
                    body.AddForceAtPosition(transform.up * force, origin, ForceMode.Force);
                    if (hasPhysicsTick && compressionVelocity > 1.5f)
                    {
                        bumpShake = Mathf.Max(bumpShake, Mathf.Clamp01(compressionVelocity * 0.06f));
                        if (!grounded[i] && engine != null)
                            engine.TriggerImpact(Mathf.Clamp01(compressionVelocity * 0.1f));
                    }
                    string surfaceName = hit.collider.name;
                    offRoad[i] = !surfaceName.EndsWith("road") && !surfaceName.EndsWith("avenue");
                    grounded[i] = true;
                    previousLengths[i] = length;
                }
                else
                {
                    grounded[i] = false;
                    offRoad[i] = false;
                }
            }
            hasPhysicsTick = true;

            if (body.velocity.sqrMagnitude > maxSpeed * maxSpeed)
                body.velocity = body.velocity.normalized * maxSpeed;
        }

        private void ReadInput()
        {
            float keyboardSteer = Input.GetAxisRaw("Horizontal");
            float keyboardThrottle = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);
            float keyboardBrake = (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            steerInput = keyboardSteer;
            throttleInput = keyboardThrottle;
            brakeInput = keyboardBrake;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) continue;
                if (touch.position.x < Screen.width * 0.38f)
                    steerInput = (touch.position.x / (Screen.width * 0.38f) - 0.5f) * 2f;
                else if (touch.position.y < Screen.height * 0.42f)
                    brakeInput = 1f;
                else
                    throttleInput = 1f;
            }
        }

        private ParticleSystem CreateDust(int wheel)
        {
            GameObject particleObject = new GameObject("Wheel dust " + wheel);
            particleObject.transform.SetParent(transform, false);
            particleObject.transform.localPosition = wheelPoints[wheel];
            ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.35f);
            main.startColor = new Color(0.54f, 0.39f, 0.25f, 0.44f);
            main.maxParticles = 160;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.18f;
            particleObject.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = particleMaterial;
            particles.Play();
            return particles;
        }

        private ParticleSystem CreateLeaves(int wheel)
        {
            GameObject particleObject = new GameObject("Wheel leaves " + wheel);
            particleObject.transform.SetParent(transform, false);
            particleObject.transform.localPosition = wheelPoints[wheel];
            particleObject.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.23f, 0.34f, 0.11f, 0.95f), new Color(0.72f, 0.44f, 0.12f, 0.95f));
            main.gravityModifier = 0.45f;
            main.maxParticles = 80;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.2f;
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
            particles.Play();
            return particles;
        }

        private void UpdateDust()
        {
            if (dust == null || leaves == null) return;
            for (int i = 0; i < dust.Length; i++)
            {
                var emission = dust[i].emission;
                bool active = grounded[i] && (throttle > 0.55f || brake > 0.65f || Mathf.Abs(steer) > 0.75f);
                emission.rateOverTime = active ? Mathf.Lerp(8f, 50f, Mathf.Max(throttle, brake, Mathf.Abs(steer))) : 0f;
                if (active && Random.value < Time.deltaTime * 2f)
                    dust[i].Emit(1);

                var leafEmission = leaves[i].emission;
                bool kickLeaves = active && offRoad[i] && (throttle > 0.75f || brake > 0.8f || BumpShake > 0.35f);
                leafEmission.rateOverTime = kickLeaves ? Mathf.Lerp(3f, 18f, Mathf.Max(throttle, brake, BumpShake)) : 0f;
                if (kickLeaves && Random.value < Time.deltaTime * 1.5f)
                    leaves[i].Emit(1);
            }
        }

        private void HandleAirborneSlowMotion()
        {
            if (IsAirborne)
            {
                airborneTime += Time.unscaledDeltaTime;
                if (airborneTime > 0.12f && !slowMotion)
                {
                    Time.timeScale = originalTimeScale * 0.38f;
                    Time.fixedDeltaTime = originalFixedDeltaTime * 0.38f;
                    slowMotion = true;
                }
            }
            else if (slowMotion)
            {
                Time.timeScale = originalTimeScale;
                Time.fixedDeltaTime = originalFixedDeltaTime;
                slowMotion = false;
                airborneTime = 0f;
            }
            else airborneTime = 0f;
        }

        private void OnDestroy()
        {
            if (slowMotion)
            {
                Time.timeScale = originalTimeScale;
                Time.fixedDeltaTime = originalFixedDeltaTime;
            }
            if (particleMaterial != null)
            {
                if (Application.isPlaying) Destroy(particleMaterial);
                else DestroyImmediate(particleMaterial);
            }
        }
    }
}
