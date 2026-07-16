using UnityEngine;

namespace PaddleCoop.Prototype
{
    /// <summary>
    /// Runtime-created plank riding on top of the ball. The plank is not a physics
    /// body (ADR-003): its roll is an explicit float driven by PlankRollState's PD
    /// law. This component owns only the Unity-side wiring — integration cadence,
    /// presentation, and the debug impulse hook — while the integrator itself stays
    /// engine-free and deterministic. No force is applied to the ball here; steering
    /// is T-003b-2 and obstacles are T-003b-3.
    /// </summary>
    public sealed class PlankRoll : MonoBehaviour
    {
        private const string VehicleLayerName = "Vehicle";
        private const string StandardShaderName = "Standard";

        [Header("Roll PD tuning")]
        // Tuned on the design axes, not the raw gains. naturalFrequency (omega_n) is
        // how fast the plank reacts; dampingRatio (zeta) is whether it wobbles.
        // zeta < 1 is intentional: the plank must overshoot past level so a rider has
        // to actively catch it — that overshoot is the "hang on for dear life" window
        // ADR-003 sells. Starting points, not answers (see T-003b-1a DoD).
        [SerializeField] private float naturalFrequency = 2.45f;
        [SerializeField] private float dampingRatio = 0.50f;
        [SerializeField] private float maxRollVelocityDegreesPerSecond = 720f;
        [SerializeField] private float maxRollAngleDegrees = 90f;
        [SerializeField] private float capsizeAngleDegrees = 45f;
        [SerializeField] private float debugImpulseDegreesPerSecond = 150f;

        [Header("Plank dimensions")]
        [SerializeField] private float plankLateralLength = 4f;
        [SerializeField] private float plankForwardWidth = 1.2f;
        [SerializeField] private float plankThickness = 0.15f;
        [SerializeField] private Color plankColor = new(0.75f, 0.6f, 0.4f, 1f);

        private PlankRollState state;
        private Rigidbody ballBody;
        private Transform course;
        private float ballRadius;

        public PlankRollState State => state;

        // The plank's lateral half-span. This is the roll lever arm and, in T-003b-2,
        // the range the riders' offset may sweep — VehicleSteering clamps offsets to it.
        public float PlankHalfLateralWidth => plankLateralLength * 0.5f;

        public void Initialize(Rigidbody ballBody, Transform course, float ballRadius)
        {
            this.ballBody = ballBody;
            this.course = course;
            this.ballRadius = ballRadius;

            state = new PlankRollState(
                naturalFrequency,
                dampingRatio,
                maxRollVelocityDegreesPerSecond,
                maxRollAngleDegrees,
                capsizeAngleDegrees);

            CreatePlankMesh();
        }

        private void CreatePlankMesh()
        {
            var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = "PlankMesh";
            plank.layer = RequireLayer(VehicleLayerName);
            plank.transform.SetParent(transform, false);

            // After LookRotation the local axes are X = right, Y = up, Z = forward.
            // The long axis must lie lateral (courseRight), not along travel: the roll
            // axis is course.forward, so the long axis IS the roll lever arm and, in
            // T-003b-2, the range the players' centre-of-mass offset sweeps. Putting the
            // long axis along travel would shrink the lever arm to plankForwardWidth
            // (0.6 m half-span), making roll ~3.3x less visible and collapsing the
            // player offset range. Hence lateral length -> X, forward width -> Z.
            plank.transform.localScale = new Vector3(plankLateralLength, plankThickness, plankForwardWidth);

            // The plank is not a physics body: no Rigidbody, no Joint, and the
            // primitive's auto-added collider must go (ADR-003: joints/colliders 0).
            var collider = plank.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            plank.GetComponent<Renderer>().sharedMaterial = CreateVisualMaterial(plankColor);
        }

        private void FixedUpdate()
        {
            if (state == null)
            {
                return;
            }

            // Integrate on the fixed clock only. Putting this on Update would tie
            // feel to frame rate and make ADR-002 input sync non-reproducible.
            state.Step(Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            if (state == null || ballBody == null || course == null)
            {
                return;
            }

            // Roll about course.forward, not world +Z: the course is tilted by the
            // slope angle, so world axes would leave the roll plane 8 degrees off.
            Vector3 forward = course.forward;
            Vector3 up = course.up;
            transform.SetPositionAndRotation(
                ballBody.position + up * ballRadius,
                Quaternion.AngleAxis(state.RollAngleDegrees, forward)
                    * Quaternion.LookRotation(forward, up));
        }

        private void OnGUI()
        {
            if (state == null)
            {
                return;
            }

            // IMGUI buttons on purpose: activeInputHandler = 1 makes legacy
            // UnityEngine.Input throw at runtime, and pulling in the New Input
            // System would touch asmdef references and pre-empt T-003c. Buttons
            // dodge both and match DownhillPrototype's existing OnGUI HUD.
            if (GUI.Button(new Rect(16f, 72f, 160f, 28f), "Roll Impulse -"))
            {
                state.InjectRollImpulse(-debugImpulseDegreesPerSecond);
            }

            if (GUI.Button(new Rect(184f, 72f, 160f, 28f), "Roll Impulse +"))
            {
                state.InjectRollImpulse(debugImpulseDegreesPerSecond);
            }

            GUI.Label(new Rect(16f, 108f, 360f, 24f), $"Roll angle: {state.RollAngleDegrees:F2} deg");
            GUI.Label(new Rect(16f, 132f, 360f, 24f), $"Roll velocity: {state.RollVelocityDegreesPerSecond:F1} deg/s");
            GUI.Label(new Rect(16f, 156f, 360f, 24f), $"Capsized: {state.IsCapsized}");

            // The three lines the tuner reads while turning the screws. Without zeta
            // on screen there is no way to see whether a gain change moved the design
            // axis (wobble / recovery window) — this readout is why the ticket exists.
            string wobble = state.WillOscillate ? "yes" : "no";
            GUI.Label(new Rect(16f, 188f, 360f, 24f), $"Damping ratio zeta : {dampingRatio:F2}  (wobble: {wobble})");
            GUI.Label(new Rect(16f, 212f, 360f, 24f), $"Natural freq omega_n : {naturalFrequency:F2} rad/s");
            GUI.Label(new Rect(16f, 236f, 360f, 24f), $"Recovery window : {state.PeakTimeSeconds:F2} s  (human ~0.25 s)");
        }

        private Material CreateVisualMaterial(Color color)
        {
            var material = new Material(Shader.Find(StandardShaderName));
            material.color = color;
            return material;
        }

        private int RequireLayer(string layerName)
        {
            var layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
            {
                throw new UnityException($"Required layer is missing: {layerName}");
            }

            return layer;
        }
    }
}
