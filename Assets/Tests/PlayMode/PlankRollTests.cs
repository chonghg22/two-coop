using NUnit.Framework;
using PaddleCoop.Prototype;
using UnityEngine;

namespace PaddleCoop.Tests
{
    /// <summary>
    /// PlankRollState is a pure, deterministic class, so it runs as plain [Test]
    /// with no scene. These tests guard the properties T-003b-3 and T-003c will
    /// depend on: monotonic response to impulse size, settling to level, velocity
    /// clamping, and bit-exact determinism (required by ADR-002 input sync). The
    /// (omega_n, zeta) reparametrization (T-003b-1a) adds three guards: a golden
    /// regression proving behaviour is unchanged, a variance assertion pinning
    /// wobble to zeta, and an approximation check on the recovery-window HUD number.
    /// Every measurement is recorded before its Assert so a failure still leaves
    /// the number in the [METRIC] log.
    /// </summary>
    public sealed class PlankRollTests : MetricTestBase
    {
        // Shipped default config, expressed on the design axes.
        private const float NaturalFrequency = 2.45f;
        private const float DampingRatio = 0.50f;
        private const float MaxRollVelocity = 720f;
        private const float MaxRollAngle = 90f;
        private const float CapsizeAngle = 45f;
        private const float FixedDeltaTime = 0.02f;

        private static PlankRollState CreateState()
        {
            return new PlankRollState(
                NaturalFrequency,
                DampingRatio,
                MaxRollVelocity,
                MaxRollAngle,
                CapsizeAngle);
        }

        [Test]
        public void LargerImpulseProducesLargerPeakRoll()
        {
            const float baseImpulse = 150f;

            var single = CreateState();
            var doubled = CreateState();
            single.InjectRollImpulse(baseImpulse);
            doubled.InjectRollImpulse(2f * baseImpulse);

            float peakSingle = 0f;
            float peakDoubled = 0f;
            for (var i = 0; i < 150; i++)
            {
                single.Step(FixedDeltaTime);
                doubled.Step(FixedDeltaTime);
                peakSingle = Mathf.Max(peakSingle, Mathf.Abs(single.RollAngleDegrees));
                peakDoubled = Mathf.Max(peakDoubled, Mathf.Abs(doubled.RollAngleDegrees));
            }

            Metrics.Record("impulse_input_deg_s", baseImpulse, "deg/s");
            Metrics.Record("peak_roll_deg", peakSingle, "deg");
            Metrics.Record("capsize_threshold_deg", CapsizeAngle, "deg");

            // Monotonicity: a hard-locked value cannot pass this.
            Assert.That(peakDoubled, Is.GreaterThan(peakSingle * 1.5f));
        }

        [Test]
        public void PlankSettlesToLevelAfterImpulse()
        {
            const float impulse = 200f;

            var state = CreateState();
            state.InjectRollImpulse(impulse);

            float peak = 0f;
            float lastTimeAboveThreshold = 0f;
            // 8 s horizon, not 3 s: a tight horizon false-reds valid low-zeta tunings
            // whose settle time is legitimately several seconds. The horizon must not
            // dictate the tuning range.
            const int stepCount = 400;
            for (var i = 1; i <= stepCount; i++)
            {
                state.Step(FixedDeltaTime);
                float angle = Mathf.Abs(state.RollAngleDegrees);
                peak = Mathf.Max(peak, angle);
                if (angle >= 1f)
                {
                    lastTimeAboveThreshold = i * FixedDeltaTime;
                }
            }

            float finalAngle = Mathf.Abs(state.RollAngleDegrees);

            Metrics.Record("impulse_input_deg_s", impulse, "deg/s");
            Metrics.Record("peak_roll_deg", peak, "deg");
            // Settle time is a metric only — never an assertion, so the test cannot
            // constrain the tuning range through it.
            Metrics.Record("settle_time_s", lastTimeAboveThreshold, "s");
            Metrics.Record("capsize_threshold_deg", CapsizeAngle, "deg");

            // Proves the plank actually moved; without this the settle assert below
            // would be a tautology (a value stuck at 0 also "settles").
            Assert.That(peak, Is.GreaterThan(10f));
            Assert.That(finalAngle, Is.LessThan(1f));
        }

        [Test]
        public void RollVelocityIsClamped()
        {
            var state = CreateState();
            float impulse = MaxRollVelocity * 10f;
            state.InjectRollImpulse(impulse);

            float velocity = Mathf.Abs(state.RollVelocityDegreesPerSecond);

            Metrics.Record("impulse_input_deg_s", impulse, "deg/s");
            Metrics.Record("roll_velocity_peak_deg_s", velocity, "deg/s");

            Assert.That(velocity, Is.LessThanOrEqualTo(MaxRollVelocity + 1e-3f));
            // Lower bound proves the clamp actually engaged, not that we merely
            // stayed under the ceiling.
            Assert.That(velocity, Is.GreaterThanOrEqualTo(MaxRollVelocity - 1e-3f));
        }

        [Test]
        public void StepIsDeterministic()
        {
            const float impulse = 150f;

            var first = CreateState();
            var second = CreateState();
            first.InjectRollImpulse(impulse);
            second.InjectRollImpulse(impulse);

            for (var i = 0; i < 200; i++)
            {
                first.Step(FixedDeltaTime);
                second.Step(FixedDeltaTime);
            }

            Metrics.Record("impulse_input_deg_s", impulse, "deg/s");
            Metrics.Record("peak_roll_deg", Mathf.Abs(first.RollAngleDegrees), "deg");

            Assert.That(
                first.RollAngleDegrees,
                Is.EqualTo(second.RollAngleDegrees).Within(1e-6f));
        }

        [Test]
        public void ReparametrizationPreservesBehaviour()
        {
            // (omega_n, zeta) equivalent to the pre-refactor kp=20 / kd=9. Golden
            // regression against the measured peak from before reparametrization:
            // exercises the derived kp=omega_n^2 / kd=2*zeta*omega_n path, so it is
            // not a tautology.
            var state = new PlankRollState(4.4721f, 1.00623f, MaxRollVelocity, MaxRollAngle, CapsizeAngle);
            state.InjectRollImpulse(150f);

            float peak = 0f;
            for (var i = 0; i < 150; i++)
            {
                state.Step(FixedDeltaTime);
                peak = Mathf.Max(peak, Mathf.Abs(state.RollAngleDegrees));
            }

            Metrics.Record("peak_roll_deg", peak, "deg");
            Metrics.Record("derived_kp", state.ProportionalGain, "1/s2");
            Metrics.Record("derived_kd", state.DerivativeGain, "1/s");

            Assert.That(peak, Is.EqualTo(10.24f).Within(0.02f));
        }

        [Test]
        public void DampingRatioBelowOneProducesWobble()
        {
            const float impulse = 150f;
            const int stepCount = 400;

            var underdamped = new PlankRollState(NaturalFrequency, 0.50f, MaxRollVelocity, MaxRollAngle, CapsizeAngle);
            var overdamped = new PlankRollState(NaturalFrequency, 1.20f, MaxRollVelocity, MaxRollAngle, CapsizeAngle);
            underdamped.InjectRollImpulse(impulse);
            overdamped.InjectRollImpulse(impulse);

            float underMin = 0f;
            float overMin = 0f;
            for (var i = 0; i < stepCount; i++)
            {
                underdamped.Step(FixedDeltaTime);
                overdamped.Step(FixedDeltaTime);
                underMin = Mathf.Min(underMin, underdamped.RollAngleDegrees);
                overMin = Mathf.Min(overMin, overdamped.RollAngleDegrees);
            }

            Metrics.Record("damping_ratio", 0.50, "none");
            Metrics.Record("wobble_min_angle_deg", underMin, "deg");
            Metrics.Record("damping_ratio", 1.20, "none");
            Metrics.Record("wobble_min_angle_deg", overMin, "deg");

            // zeta < 1 must overshoot past level (the wobble ADR-003 requires);
            // zeta > 1 must never cross zero. A qualitative variance assertion.
            Assert.That(underMin, Is.LessThan(-1.0f));
            Assert.That(overMin, Is.GreaterThan(-0.01f));
        }

        [Test]
        public void PeakTimeApproximationMatchesSimulation()
        {
            var state = CreateState();
            float analyticPeakTime = state.PeakTimeSeconds;
            state.InjectRollImpulse(150f);

            float peak = 0f;
            float measuredPeakTime = 0f;
            for (var i = 1; i <= 400; i++)
            {
                state.Step(FixedDeltaTime);
                float angle = Mathf.Abs(state.RollAngleDegrees);
                if (angle > peak)
                {
                    peak = angle;
                    measuredPeakTime = i * FixedDeltaTime;
                }
            }

            float errorPercent = Mathf.Abs(measuredPeakTime - analyticPeakTime)
                / analyticPeakTime * 100f;

            Metrics.Record("peak_time_analytic_s", analyticPeakTime, "s");
            Metrics.Record("peak_time_measured_s", measuredPeakTime, "s");
            Metrics.Record("peak_time_error_pct", errorPercent, "%");

            // The HUD recovery-window number must not lie to the tuner who reads it
            // during the DoD #4 playtest. Discretization pulls the real peak ~10-20%
            // earlier, so a 25% band is the honest fence.
            Assert.That(
                measuredPeakTime,
                Is.EqualTo(analyticPeakTime).Within(0.25f * analyticPeakTime));
        }
    }
}
