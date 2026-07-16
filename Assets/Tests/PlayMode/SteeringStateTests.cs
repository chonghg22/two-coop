using System;
using NUnit.Framework;
using PaddleCoop.Prototype;

namespace PaddleCoop.Tests
{
    /// <summary>
    /// SteeringState is a pure, deterministic class, so it runs as plain [Test] with no
    /// scene. These guard the composite-COM geometry T-003b-2 introduces: centring,
    /// direction, the 2:1 mass weighting (ADR-003), weighted cancellation, offset
    /// clamping, and the sign of the resulting lateral acceleration. Ball-mass
    /// independence and the course.right direction / grounded gate are exercised at the
    /// Rigidbody level in VehicleSteeringIntegrationTests, per the ticket's split.
    /// Every measurement is recorded before its Assert so a failure still leaves the
    /// number in the [METRIC] log.
    /// </summary>
    public sealed class SteeringStateTests : MetricTestBase
    {
        // P1 is the lighter fine-adjuster, P2 the heavier big-steer (ADR-003 2:1).
        private const float Player1Mass = 1f;
        private const float Player2Mass = 2f;
        private const float PlankHalfWidth = 2f;
        private const float GravityMagnitude = 9.81f;
        private const float BallRadius = 1f;
        private const float Tolerance = 1e-5f;

        private static SteeringState CreateState()
        {
            return new SteeringState(
                Player1Mass, Player2Mass, PlankHalfWidth, GravityMagnitude, BallRadius);
        }

        [Test]
        public void BothCentredGivesZeroCom()
        {
            var state = CreateState();
            state.SetPlayer1OffsetX(0f);
            state.SetPlayer2OffsetX(0f);

            Metrics.Record("com_offset_x", state.CompositeComOffsetX, "m");

            Assert.That(state.CompositeComOffsetX, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void SameDirectionProducesComInThatDirection()
        {
            var right = CreateState();
            right.SetPlayer1OffsetX(1f);
            right.SetPlayer2OffsetX(1f);

            var left = CreateState();
            left.SetPlayer1OffsetX(-1f);
            left.SetPlayer2OffsetX(-1f);

            Metrics.Record("com_offset_x_right", right.CompositeComOffsetX, "m");
            Metrics.Record("com_offset_x_left", left.CompositeComOffsetX, "m");

            // Both riders on +X must yield a strictly positive COM, and vice versa. With
            // equal offsets the mass split is irrelevant: the COM lands exactly on them.
            Assert.That(right.CompositeComOffsetX, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(left.CompositeComOffsetX, Is.EqualTo(-1f).Within(Tolerance));
        }

        [Test]
        public void HeavierPlayerDominatesCom()
        {
            const float distance = 1f;

            // Move only P2 (heavier) by +distance, P1 stays centred.
            var heavyMoved = CreateState();
            heavyMoved.SetPlayer2OffsetX(distance);

            // Move only P1 (lighter) by the same +distance, P2 stays centred.
            var lightMoved = CreateState();
            lightMoved.SetPlayer1OffsetX(distance);

            Metrics.Record("com_heavy_moved", heavyMoved.CompositeComOffsetX, "m");
            Metrics.Record("com_light_moved", lightMoved.CompositeComOffsetX, "m");

            // Same displacement, but P2's mass is double: its move must shift the COM more.
            // 2:1 -> 2/3 vs 1/3.
            Assert.That(
                heavyMoved.CompositeComOffsetX,
                Is.GreaterThan(lightMoved.CompositeComOffsetX));
            Assert.That(heavyMoved.CompositeComOffsetX, Is.EqualTo(2f / 3f).Within(Tolerance));
            Assert.That(lightMoved.CompositeComOffsetX, Is.EqualTo(1f / 3f).Within(Tolerance));
        }

        [Test]
        public void EqualWeightedOppositeOffsetsCancel()
        {
            // m1*p1 + m2*p2 = 1*2 + 2*(-1) = 0. Opposite sides, equal mass*distance
            // torque about the centre -> zero composite COM.
            var state = CreateState();
            state.SetPlayer1OffsetX(2f);
            state.SetPlayer2OffsetX(-1f);

            Metrics.Record("com_offset_x", state.CompositeComOffsetX, "m");

            Assert.That(state.CompositeComOffsetX, Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void OffsetsClampToPlankHalfWidth()
        {
            var state = CreateState();
            state.SetPlayer1OffsetX(10f);
            state.SetPlayer2OffsetX(-10f);

            Metrics.Record("player1_offset_x", state.Player1OffsetX, "m");
            Metrics.Record("player2_offset_x", state.Player2OffsetX, "m");

            Assert.That(state.Player1OffsetX, Is.EqualTo(PlankHalfWidth).Within(Tolerance));
            Assert.That(state.Player2OffsetX, Is.EqualTo(-PlankHalfWidth).Within(Tolerance));
        }

        [Test]
        public void PositiveComGivesPositiveLateralAcceleration()
        {
            var state = CreateState();
            state.SetPlayer1OffsetX(1f);
            state.SetPlayer2OffsetX(1f);

            Metrics.Record("com_offset_x", state.CompositeComOffsetX, "m");
            Metrics.Record("lateral_accel", state.LateralAcceleration, "m/s2");

            // g * (com / r) with g, r > 0 must share the sign of the COM. The world-space
            // course.right direction is checked in the integration suite.
            Assert.That(state.LateralAcceleration, Is.GreaterThan(0f));
            Assert.That(
                state.LateralAcceleration,
                Is.EqualTo(GravityMagnitude * (1f / BallRadius)).Within(Tolerance));
        }

        [Test]
        public void NegativeComGivesNegativeLateralAcceleration()
        {
            var state = CreateState();
            state.SetPlayer1OffsetX(-1f);
            state.SetPlayer2OffsetX(-1f);

            Metrics.Record("com_offset_x", state.CompositeComOffsetX, "m");
            Metrics.Record("lateral_accel", state.LateralAcceleration, "m/s2");

            Assert.That(state.LateralAcceleration, Is.LessThan(0f));
        }

        [Test]
        public void LateralAccelerationHasNoBallMassTerm()
        {
            // Structural guard for test #10: SteeringState takes no ball mass at all, so
            // the acceleration formula cannot depend on it. Ball-mass independence of the
            // applied force (ForceMode.Acceleration) is proven in the integration suite.
            var state = CreateState();
            state.SetPlayer2OffsetX(1f);

            float expected = GravityMagnitude * (state.CompositeComOffsetX / BallRadius);

            Metrics.Record("lateral_accel", state.LateralAcceleration, "m/s2");

            Assert.That(state.LateralAcceleration, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void NonPositiveMassIsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SteeringState(0f, Player2Mass, PlankHalfWidth, GravityMagnitude, BallRadius));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new SteeringState(Player1Mass, -1f, PlankHalfWidth, GravityMagnitude, BallRadius));
        }
    }
}
