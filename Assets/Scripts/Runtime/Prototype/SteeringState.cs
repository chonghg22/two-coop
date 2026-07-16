using System;
using UnityEngine;

namespace PaddleCoop.Prototype
{
    /// <summary>
    /// Engine-free composite centre-of-mass + lateral-acceleration solver for the two
    /// riders (T-003b-2). Deliberately not a MonoBehaviour, mirroring PlankRollState:
    /// ADR-003 keeps players as two float offsets rather than physics bodies, so the
    /// steering geometry stays explicit, serializable, and replayable by ADR-002 input
    /// sync. No Time.*, Random, or UnityEngine.Object access here — gravity magnitude
    /// and ballRadius arrive as constructor constants so identical inputs always yield
    /// the identical acceleration on host and client.
    ///
    /// Ball mass is intentionally NOT part of the composite COM (ADR-003 5th rev). The
    /// ball sits on the contact axis (offset 0) and ballMass is a fixed tuning constant,
    /// so folding it into the denominator would silently re-tune steering whenever
    /// ballMass changes. Steering response must depend only on the riders and the
    /// g / ballRadius geometry; the force is applied with ForceMode.Acceleration
    /// downstream, so the whole channel is ball-mass independent.
    /// </summary>
    public sealed class SteeringState
    {
        private readonly float player1Mass;
        private readonly float player2Mass;
        private readonly float plankHalfWidth;
        private readonly float gravityMagnitude;
        private readonly float ballRadius;

        // The entire steering state surface: two offsets. Left is negative, right is
        // positive, both measured from the plank centre. Clamped to the plank's
        // half-width — that half-span IS the roll lever arm (ADR-003), so nothing may
        // step outside it.
        public float Player1OffsetX { get; private set; }
        public float Player2OffsetX { get; private set; }

        public SteeringState(
            float player1Mass,
            float player2Mass,
            float plankHalfWidth,
            float gravityMagnitude,
            float ballRadius)
        {
            // Masses feed a division; a non-positive mass makes the composite COM
            // ill-defined (or infinite), so it is rejected at construction rather than
            // producing a silent NaN mid-simulation.
            if (player1Mass <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(player1Mass), player1Mass, "Player mass must be > 0.");
            }

            if (player2Mass <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(player2Mass), player2Mass, "Player mass must be > 0.");
            }

            if (plankHalfWidth <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(plankHalfWidth), plankHalfWidth, "Plank half-width must be > 0.");
            }

            if (ballRadius <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(ballRadius), ballRadius, "Ball radius must be > 0.");
            }

            this.player1Mass = player1Mass;
            this.player2Mass = player2Mass;
            this.plankHalfWidth = plankHalfWidth;
            this.gravityMagnitude = gravityMagnitude;
            this.ballRadius = ballRadius;
        }

        public float Player1Mass => player1Mass;
        public float Player2Mass => player2Mass;
        public float PlankHalfWidth => plankHalfWidth;

        public void SetPlayer1OffsetX(float offsetX)
        {
            Player1OffsetX = Mathf.Clamp(offsetX, -plankHalfWidth, plankHalfWidth);
        }

        public void SetPlayer2OffsetX(float offsetX)
        {
            Player2OffsetX = Mathf.Clamp(offsetX, -plankHalfWidth, plankHalfWidth);
        }

        // Composite COM of the two riders about the plank centre. Ball mass excluded by
        // design (see class remark). Denominator is (m1 + m2), both guaranteed > 0, so
        // this is always finite.
        public float CompositeComOffsetX =>
            (Player1OffsetX * player1Mass + Player2OffsetX * player2Mass)
            / (player1Mass + player2Mass);

        // ADR-003's confirmed formula: g * (comOffsetX / ballRadius). g stays in the
        // expression on purpose — the rider's input reaches the world only through
        // gravity's lateral component. Units are m/s^2; downstream applies it with
        // ForceMode.Acceleration, so the ball feels exactly this regardless of its mass.
        public float LateralAcceleration =>
            gravityMagnitude * (CompositeComOffsetX / ballRadius);

        public void Reset()
        {
            Player1OffsetX = 0f;
            Player2OffsetX = 0f;
        }
    }
}
