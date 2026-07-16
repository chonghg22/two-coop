using UnityEngine;

namespace PaddleCoop.Prototype
{
    /// <summary>
    /// T-003b-2 steering: turns the two riders' lateral offsets into an explicit
    /// lateral force on the ball. Owns only the Unity-side wiring — grounded detection,
    /// the FixedUpdate AddForce, the debug HUD, and the rider markers — while the
    /// geometry itself lives in the engine-free <see cref="SteeringState"/>.
    ///
    /// The force is applied along course.right (NOT world X: the course is tilted by the
    /// slope angle, so world X sits 8 degrees off the true lateral) with
    /// ForceMode.Acceleration, matching ADR-003's design unit and keeping steering
    /// ball-mass independent. AddForceAtPosition is deliberately not used: freezeRotation
    /// discards its torque term and its linear term is identical to AddForce, so the
    /// offset would do nothing (ADR-003 4th rev).
    ///
    /// This component lives on the ball GameObject so it receives the ball's own
    /// collision callbacks for grounded detection. It never touches the plank's roll
    /// state: offset changes must not call InjectRollImpulse — that channel belongs to
    /// obstacles in T-003b-3.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleSteering : MonoBehaviour
    {
        private const string GroundLayerName = "Ground";
        private const string StandardShaderName = "Standard";

        [Header("Rider masses (ADR-003: 2:1, P2 heavier)")]
        // P1 is the lighter fine-adjuster, P2 the heavier big-steer. The 2:1 ratio is
        // pinned here and asserted in tests so the asymmetry that drives role separation
        // ("가만히 좀 있어!!") is never silently lost.
        [SerializeField] private float player1Mass = 1f;
        [SerializeField] private float player2Mass = 2f;

        [Header("Debug offset control")]
        [SerializeField] private float debugOffsetStep = 0.25f;

        [Header("Rider markers (visual only, no physics)")]
        [SerializeField] private bool showMarkers = true;
        [SerializeField] private float markerRadius = 0.2f;
        [SerializeField] private Color player1MarkerColor = new(0.35f, 0.75f, 1f, 1f);
        [SerializeField] private Color player2MarkerColor = new(1f, 0.45f, 0.35f, 1f);

        private SteeringState steering;
        private Rigidbody ballBody;
        private Transform course;
        private Transform plank;
        private int groundLayer;

        // Ground contact counter, NOT a single frame flag: multiple ground colliders (or
        // a brief re-contact) must not toggle grounded off spuriously. Only the Ground
        // layer increments it — obstacle triggers fire OnTrigger (never OnCollision) and
        // Vehicle contacts are filtered out, so neither is ever mistaken for ground.
        private int groundContactCount;

        private Transform player1Marker;
        private Transform player2Marker;
        private Vector3 appliedAccelerationVector;

        public SteeringState Steering => steering;
        public bool IsGrounded => groundContactCount > 0;
        public float ComOffsetX => steering != null ? steering.CompositeComOffsetX : 0f;

        // Raw (ungated) lateral acceleration straight from the geometry.
        public float LateralAcceleration => steering != null ? steering.LateralAcceleration : 0f;

        // Acceleration actually applied this fixed step: zero while airborne (ADR-003's
        // grounded gate). This is the value tests and the HUD should trust.
        public float AppliedLateralAcceleration => IsGrounded ? LateralAcceleration : 0f;

        // The world-space acceleration vector applied last FixedUpdate (course.right
        // scaled by the gated acceleration). Exposed so tests can check both direction
        // and the airborne = zero gate without reaching into physics.
        public Vector3 AppliedAccelerationVector => appliedAccelerationVector;

        public void Initialize(
            Rigidbody ballBody,
            Transform course,
            float ballRadius,
            float plankHalfWidth,
            Transform plank)
        {
            this.ballBody = ballBody;
            this.course = course;
            this.plank = plank;
            groundLayer = RequireLayer(GroundLayerName);

            steering = new SteeringState(
                player1Mass,
                player2Mass,
                plankHalfWidth,
                Physics.gravity.magnitude,
                ballRadius);

            if (showMarkers && plank != null)
            {
                player1Marker = CreateMarker("Player1Marker", player1MarkerColor);
                player2Marker = CreateMarker("Player2Marker", player2MarkerColor);
            }
        }

        public void SetPlayer1OffsetX(float offsetX) => steering?.SetPlayer1OffsetX(offsetX);

        public void SetPlayer2OffsetX(float offsetX) => steering?.SetPlayer2OffsetX(offsetX);

        private void FixedUpdate()
        {
            if (steering == null || ballBody == null || course == null)
            {
                return;
            }

            // The lateral steering axis is course-local. The course is tilted by the
            // slope angle, so world X would be 8 degrees off the true lateral. The roll
            // axis is course.forward — a different axis; do not conflate the two.
            Vector3 courseRight = course.right;

            // Grounded gate (ADR-003 5th rev): this is an explicit code responsibility,
            // NOT a physical consequence — an explicit AddForce lands whether or not the
            // ball is touching anything, so without this check the ball would steer in
            // mid-air (the bug T-004's jump pads would expose).
            float accel = IsGrounded ? steering.LateralAcceleration : 0f;
            appliedAccelerationVector = courseRight * accel;

            // ForceMode.Acceleration: the design formula's unit is acceleration, and this
            // is what keeps steering independent of ball mass. AddForceAtPosition is
            // forbidden here (see class remark).
            ballBody.AddForce(appliedAccelerationVector, ForceMode.Acceleration);
        }

        private void LateUpdate()
        {
            if (steering == null || plank == null)
            {
                return;
            }

            // Markers ride the plank's local frame, whose local X is lateral (courseRight
            // after the plank's LookRotation) and which rolls with the plank. So a marker
            // at local X = offset sits at the rider's lateral position on the rolling
            // deck without any extra maths here.
            if (player1Marker != null)
            {
                player1Marker.localPosition = MarkerLocalPosition(steering.Player1OffsetX);
            }

            if (player2Marker != null)
            {
                player2Marker.localPosition = MarkerLocalPosition(steering.Player2OffsetX);
            }
        }

        private Vector3 MarkerLocalPosition(float offsetX)
        {
            // Sit just above the plank's top face so the marker reads as standing on it.
            return new Vector3(offsetX, markerRadius + 0.1f, 0f);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.gameObject.layer == groundLayer)
            {
                groundContactCount++;
            }
        }

        private void OnCollisionExit(Collision collision)
        {
            if (collision.gameObject.layer == groundLayer)
            {
                groundContactCount = Mathf.Max(0, groundContactCount - 1);
            }
        }

        private Transform CreateMarker(string markerName, Color color)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = markerName;
            marker.transform.SetParent(plank, false);
            marker.transform.localScale = Vector3.one * (markerRadius * 2f);

            // Riders are not physics bodies (ADR-003): strip the primitive's auto collider
            // so the marker cannot participate in physics.
            var collider = marker.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            marker.GetComponent<Renderer>().sharedMaterial = CreateVisualMaterial(color);
            return marker.transform;
        }

        private void OnGUI()
        {
            if (steering == null)
            {
                return;
            }

            // IMGUI buttons, matching PlankRoll: activeInputHandler = 1 makes legacy
            // UnityEngine.Input throw, and pulling in the New Input System would touch
            // asmdefs and pre-empt T-003c. Buttons stand in for real input until then.
            const float x = 16f;
            float y = 280f;
            if (GUI.Button(new Rect(x, y, 76f, 26f), "P1 <"))
            {
                SetPlayer1OffsetX(steering.Player1OffsetX - debugOffsetStep);
            }

            if (GUI.Button(new Rect(x + 84f, y, 76f, 26f), "P1 >"))
            {
                SetPlayer1OffsetX(steering.Player1OffsetX + debugOffsetStep);
            }

            if (GUI.Button(new Rect(x + 168f, y, 76f, 26f), "P2 <"))
            {
                SetPlayer2OffsetX(steering.Player2OffsetX - debugOffsetStep);
            }

            if (GUI.Button(new Rect(x + 252f, y, 76f, 26f), "P2 >"))
            {
                SetPlayer2OffsetX(steering.Player2OffsetX + debugOffsetStep);
            }

            if (GUI.Button(new Rect(x + 336f, y, 76f, 26f), "Center"))
            {
                steering.Reset();
            }

            y += 32f;
            GUI.Label(new Rect(x, y, 460f, 22f), $"P1 offset: {steering.Player1OffsetX:F2} m (mass {steering.Player1Mass:F1})");
            y += 22f;
            GUI.Label(new Rect(x, y, 460f, 22f), $"P2 offset: {steering.Player2OffsetX:F2} m (mass {steering.Player2Mass:F1})");
            y += 22f;
            GUI.Label(new Rect(x, y, 460f, 22f), $"comOffsetX: {steering.CompositeComOffsetX:F3} m");
            y += 22f;
            GUI.Label(new Rect(x, y, 460f, 22f), $"lateralAccel: {steering.LateralAcceleration:F3} m/s2  (applied {AppliedLateralAcceleration:F3})");
            y += 22f;
            GUI.Label(new Rect(x, y, 460f, 22f), $"isGrounded: {IsGrounded}");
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
