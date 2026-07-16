using UnityEngine;

namespace PaddleCoop.Prototype
{
    /// <summary>
    /// Deterministic PD integrator for the plank's roll. Deliberately not a
    /// MonoBehaviour: the plank is an explicit float state, not a physics body
    /// (ADR-003), so keeping the integrator engine-free lets ADR-002 input sync
    /// replay it identically on host and client. deltaTime arrives only as an
    /// argument; no Time.*, Random, or UnityEngine.Object access is allowed here.
    ///
    /// Tuning is parametrized as (naturalFrequency, dampingRatio) rather than
    /// (kp, kd) because those are the design axes: omega_n is how fast the plank
    /// reacts, zeta is whether it wobbles. kp/kd are just the derived coefficients
    /// the second-order law happens to need. Steering the raw gains hides the one
    /// thing ADR-003 cares about — the "big wobble you might not survive".
    /// </summary>
    public sealed class PlankRollState
    {
        private readonly float naturalFrequency;
        private readonly float dampingRatio;
        private readonly float maxRollVelocityDegreesPerSecond;
        private readonly float maxRollAngleDegrees;
        private readonly float capsizeAngleDegrees;

        // The entire state surface: two floats. ADR-003's "minimal state" premise
        // lives here — do not grow this. Everything below is derived, not state.
        public float RollAngleDegrees { get; private set; }
        public float RollVelocityDegreesPerSecond { get; private set; }

        public PlankRollState(
            float naturalFrequency,
            float dampingRatio,
            float maxRollVelocityDegreesPerSecond,
            float maxRollAngleDegrees,
            float capsizeAngleDegrees)
        {
            this.naturalFrequency = naturalFrequency;
            this.dampingRatio = dampingRatio;
            this.maxRollVelocityDegreesPerSecond = maxRollVelocityDegreesPerSecond;
            this.maxRollAngleDegrees = maxRollAngleDegrees;
            this.capsizeAngleDegrees = capsizeAngleDegrees;
        }

        // kp/kd exist only as derived values now. Exposed read-only for the HUD and
        // regression tests; the integrator reads them, nothing writes them.
        public float ProportionalGain => naturalFrequency * naturalFrequency;
        public float DerivativeGain => 2f * dampingRatio * naturalFrequency;

        // Read-only hints surfaced to the tuner. zeta < 1 is the whole point: the
        // plank must overshoot past level so a rider has to actively catch it.
        public bool WillOscillate => dampingRatio < 1f;

        public float DampedFrequency =>
            naturalFrequency * Mathf.Sqrt(Mathf.Max(0f, 1f - dampingRatio * dampingRatio));

        // The recovery window: continuous-time analytic time-to-peak-tilt after an
        // impulse. dt=0.02 discretization makes the real peak arrive 10-20% earlier,
        // so this reads a touch high; it is a HUD hint, and test [E] fences the error.
        public float PeakTimeSeconds =>
            dampingRatio < 1f
                ? Mathf.Atan2(DampedFrequency, dampingRatio * naturalFrequency) / DampedFrequency
                : 1f / naturalFrequency;

        // Exposed for T-003c to consume; this class only reports it and acts on nothing.
        public bool IsCapsized => Mathf.Abs(RollAngleDegrees) >= capsizeAngleDegrees;

        public void Step(float deltaTime)
        {
            // PD law pulls the plank back to level. There is no Rigidbody here, so
            // Unity will not catch divergence for us — a high kp with weak kd
            // oscillates and then explodes past any sane angle. The clamps below
            // are load-bearing, not decoration.
            float accel = -ProportionalGain * RollAngleDegrees
                - DerivativeGain * RollVelocityDegreesPerSecond;

            RollVelocityDegreesPerSecond += accel * deltaTime;
            RollVelocityDegreesPerSecond = Mathf.Clamp(
                RollVelocityDegreesPerSecond,
                -maxRollVelocityDegreesPerSecond,
                maxRollVelocityDegreesPerSecond);

            float nextAngle = RollAngleDegrees + RollVelocityDegreesPerSecond * deltaTime;
            float clampedAngle = Mathf.Clamp(nextAngle, -maxRollAngleDegrees, maxRollAngleDegrees);
            RollAngleDegrees = clampedAngle;

            if (clampedAngle != nextAngle)
            {
                // Pinned to the angle wall: kill velocity too, otherwise the
                // integrator keeps pushing "into" the wall and leaks momentum
                // that snaps back the instant the sign flips.
                RollVelocityDegreesPerSecond = 0f;
            }
        }

        /// <summary>
        /// The single channel T-003b-3 (obstacle trigger) will call. The unit is
        /// roll angular velocity in deg/s; the name and unit are frozen here so
        /// the obstacle work consumes them without reshaping the plank.
        /// </summary>
        public void InjectRollImpulse(float deltaAngularVelocityDegreesPerSecond)
        {
            RollVelocityDegreesPerSecond += deltaAngularVelocityDegreesPerSecond;
            RollVelocityDegreesPerSecond = Mathf.Clamp(
                RollVelocityDegreesPerSecond,
                -maxRollVelocityDegreesPerSecond,
                maxRollVelocityDegreesPerSecond);
        }

        public void Reset()
        {
            RollAngleDegrees = 0f;
            RollVelocityDegreesPerSecond = 0f;
        }
    }
}
