using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PaddleCoop.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PaddleCoop.Tests
{
    /// <summary>
    /// Rigidbody-level tests for VehicleSteering — the half the ticket asks to keep
    /// separate from the pure SteeringState maths. These exercise the things only real
    /// physics can show: the force lands along course.right, ball mass does not change
    /// the motion (ForceMode.Acceleration), grounded is true only on Ground-layer
    /// contact, and airborne steering is fully gated off. Each test builds its own scene
    /// and unloads it in teardown, mirroring PhysicsBaselineTests.
    /// </summary>
    public sealed class VehicleSteeringIntegrationTests : MetricTestBase
    {
        private const float BallRadius = 1f;
        private const float PlankHalfWidth = 2f;
        private const int SettleSteps = 20;
        private const int DriveSteps = 30;

        private Scene fixtureScene;
        private Scene previousActiveScene;
        private readonly List<GameObject> spawned = new();
        private PhysicsMaterial frictionlessMaterial;
        // Identity-oriented stand-in for the tilted course: on flat ground its right
        // axis is +X, which is what these tests steer along.
        private Transform courseTransform;

        private void BeginScene(string sceneName)
        {
            previousActiveScene = SceneManager.GetActiveScene();
            fixtureScene = SceneManager.CreateScene(sceneName);
            SceneManager.SetActiveScene(fixtureScene);

            frictionlessMaterial = new PhysicsMaterial("VehicleSteeringTest")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            var courseObject = new GameObject("Course");
            courseObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            courseTransform = courseObject.transform;
            spawned.Add(courseObject);
        }

        private void CreateFlatGround(string layerName)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.layer = LayerMask.NameToLayer(layerName);
            // Top face at y = 0, wide enough that laterally sliding balls stay on it.
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(60f, 1f, 60f);
            ground.GetComponent<BoxCollider>().sharedMaterial = frictionlessMaterial;
            spawned.Add(ground);
        }

        private VehicleSteering CreateSteeredBall(float mass, Vector3 centre)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Ball";
            // Default layer (0) collides with everything; the grounded counter keys off
            // the OTHER object's layer, so the ball's own layer is irrelevant here.
            ball.transform.position = centre;
            ball.transform.localScale = Vector3.one * (BallRadius * 2f);
            ball.GetComponent<SphereCollider>().sharedMaterial = frictionlessMaterial;

            var body = ball.AddComponent<Rigidbody>();
            body.mass = mass;
            body.useGravity = true;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var steering = ball.AddComponent<VehicleSteering>();
            // plank = null: markers are skipped, keeping the physics fixture minimal.
            steering.Initialize(body, courseTransform, BallRadius, PlankHalfWidth, null);
            spawned.Add(ball);
            return steering;
        }

        private static IEnumerator Step(int count)
        {
            for (var i = 0; i < count; i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        [UnityTest]
        public IEnumerator PositiveComSteersAlongCourseRight()
        {
            BeginScene(nameof(PositiveComSteersAlongCourseRight));
            CreateFlatGround("Ground");
            var steering = CreateSteeredBall(1f, new Vector3(0f, BallRadius, 0f));
            steering.SetPlayer1OffsetX(1f);
            steering.SetPlayer2OffsetX(1f);
            Transform course = courseTransform;

            yield return Step(SettleSteps + DriveSteps);

            var body = steering.GetComponent<Rigidbody>();
            float lateralSpeed = Vector3.Dot(body.linearVelocity, course.right);

            Metrics.Record("com_offset_x", steering.ComOffsetX, "m");
            Metrics.Record("is_grounded", steering.IsGrounded ? 1 : 0, "bool");
            Metrics.Record("lateral_speed_courseright", lateralSpeed, "m/s");

            Assert.That(steering.IsGrounded, Is.True);
            Assert.That(lateralSpeed, Is.GreaterThan(0.5f));
        }

        [UnityTest]
        public IEnumerator NegativeComSteersAgainstCourseRight()
        {
            BeginScene(nameof(NegativeComSteersAgainstCourseRight));
            CreateFlatGround("Ground");
            var steering = CreateSteeredBall(1f, new Vector3(0f, BallRadius, 0f));
            steering.SetPlayer1OffsetX(-1f);
            steering.SetPlayer2OffsetX(-1f);
            Transform course = courseTransform;

            yield return Step(SettleSteps + DriveSteps);

            var body = steering.GetComponent<Rigidbody>();
            float lateralSpeed = Vector3.Dot(body.linearVelocity, course.right);

            Metrics.Record("com_offset_x", steering.ComOffsetX, "m");
            Metrics.Record("lateral_speed_courseright", lateralSpeed, "m/s");

            Assert.That(steering.IsGrounded, Is.True);
            Assert.That(lateralSpeed, Is.LessThan(-0.5f));
        }

        [UnityTest]
        public IEnumerator AirborneAppliesNoLateralForce()
        {
            BeginScene(nameof(AirborneAppliesNoLateralForce));
            CreateFlatGround("Ground");
            // Well above the ground so it never contacts within the horizon.
            var steering = CreateSteeredBall(1f, new Vector3(0f, BallRadius + 8f, 0f));
            steering.SetPlayer1OffsetX(2f);
            steering.SetPlayer2OffsetX(2f);
            Transform course = courseTransform;

            yield return Step(DriveSteps);

            var body = steering.GetComponent<Rigidbody>();
            float lateralSpeed = Vector3.Dot(body.linearVelocity, course.right);

            Metrics.Record("is_grounded", steering.IsGrounded ? 1 : 0, "bool");
            Metrics.Record("applied_lateral_accel", steering.AppliedLateralAcceleration, "m/s2");
            Metrics.Record("lateral_speed_courseright", lateralSpeed, "m/s");

            // Big COM, but airborne -> the gate zeroes it. No lateral force, no drift.
            Assert.That(steering.IsGrounded, Is.False);
            Assert.That(steering.AppliedLateralAcceleration, Is.EqualTo(0f));
            Assert.That(steering.AppliedAccelerationVector, Is.EqualTo(Vector3.zero));
            Assert.That(Mathf.Abs(lateralSpeed), Is.LessThan(1e-3f));
        }

        [UnityTest]
        public IEnumerator GroundedTrueOnGroundContact()
        {
            BeginScene(nameof(GroundedTrueOnGroundContact));
            CreateFlatGround("Ground");
            var steering = CreateSteeredBall(1f, new Vector3(0f, BallRadius, 0f));

            yield return Step(SettleSteps);

            Metrics.Record("is_grounded", steering.IsGrounded ? 1 : 0, "bool");

            Assert.That(steering.IsGrounded, Is.True);
        }

        [UnityTest]
        public IEnumerator VehicleContactIsNotGrounded()
        {
            BeginScene(nameof(VehicleContactIsNotGrounded));
            // Same geometry, but the floor is on the Vehicle layer. The ball rests on it,
            // yet the grounded counter must ignore non-Ground contacts.
            CreateFlatGround("Vehicle");
            var steering = CreateSteeredBall(1f, new Vector3(0f, BallRadius, 0f));

            yield return Step(SettleSteps);

            Metrics.Record("is_grounded", steering.IsGrounded ? 1 : 0, "bool");

            Assert.That(steering.IsGrounded, Is.False);
        }

        [UnityTest]
        public IEnumerator LateralMotionIsIndependentOfBallMass()
        {
            BeginScene(nameof(LateralMotionIsIndependentOfBallMass));
            CreateFlatGround("Ground");

            // Two balls far apart in Z so they never touch, identical steering, masses
            // 1 and 5. ForceMode.Acceleration must drive both to the same lateral speed.
            var light = CreateSteeredBall(1f, new Vector3(0f, BallRadius, -15f));
            var heavy = CreateSteeredBall(5f, new Vector3(0f, BallRadius, 15f));
            foreach (var s in new[] { light, heavy })
            {
                s.SetPlayer1OffsetX(1f);
                s.SetPlayer2OffsetX(1f);
            }

            yield return Step(SettleSteps + DriveSteps);

            var lightBody = light.GetComponent<Rigidbody>();
            var heavyBody = heavy.GetComponent<Rigidbody>();
            float lightSpeed = Vector3.Dot(lightBody.linearVelocity, courseTransform.right);
            float heavySpeed = Vector3.Dot(heavyBody.linearVelocity, courseTransform.right);

            Metrics.Record("lateral_speed_mass_1", lightSpeed, "m/s");
            Metrics.Record("lateral_speed_mass_5", heavySpeed, "m/s");

            Assert.That(light.IsGrounded, Is.True);
            Assert.That(heavy.IsGrounded, Is.True);
            Assert.That(lightSpeed, Is.GreaterThan(0.5f));
            Assert.That(heavySpeed, Is.EqualTo(lightSpeed).Within(1e-3f));
        }

        [UnityTearDown]
        public IEnumerator DestroyFixture()
        {
            foreach (var go in spawned)
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }

            spawned.Clear();

            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(previousActiveScene);
            }

            if (fixtureScene.IsValid() && fixtureScene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(fixtureScene);
            }
        }
    }
}
