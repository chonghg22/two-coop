using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PaddleCoop.Tests
{
    public sealed class PhysicsBaselineTests : MetricTestBase
    {
        private const float ExpectedGravityX = 0f;
        private const float ExpectedGravityY = -9.81f;
        private const float ExpectedGravityZ = 0f;
        private const float ExpectedFixedDeltaTime = 0.02f;
        private const int StepCount = 50;
        private const float FallDistanceTolerance = 1e-3f;
        private const float SettingsTolerance = 1e-4f;
        private const float LateralDriftTolerance = 1e-4f;

        private GameObject bodyObject;
        private Scene fixtureScene;
        private Scene previousActiveScene;

        [UnityTest]
        public IEnumerator RigidbodyFallsAccordingToProjectPhysicsContract()
        {
            previousActiveScene = SceneManager.GetActiveScene();
            fixtureScene = SceneManager.CreateScene(nameof(PhysicsBaselineTests));
            SceneManager.SetActiveScene(fixtureScene);

            bodyObject = new GameObject("PhysicsBaselineBody");
            var body = bodyObject.AddComponent<Rigidbody>();
            body.useGravity = true;
            body.isKinematic = false;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.position = Vector3.zero;
            body.linearVelocity = Vector3.zero;
            var startPosition = body.position;

            for (var step = 0; step < StepCount; step++)
            {
                yield return new WaitForFixedUpdate();
            }

            var measured = Mathf.Abs(bodyObject.transform.position.y);
            var lateralDriftX = body.position.x - startPosition.x;
            var lateralDriftZ = body.position.z - startPosition.z;
            var expected = Mathf.Abs(ExpectedGravityY)
                * ExpectedFixedDeltaTime
                * ExpectedFixedDeltaTime
                * StepCount
                * (StepCount + 1)
                / 2f;
            var errorPercent = Mathf.Abs(measured - expected) / expected * 100f;

            Metrics.Record("fall_distance_measured", measured, "m");
            Metrics.Record("fall_distance_expected", expected, "m");
            Metrics.Record("fall_distance_error_pct", errorPercent, "%");
            Metrics.Record("step_count", StepCount, "count");
            Metrics.Record("lateral_drift_x", lateralDriftX, "m");
            Metrics.Record("lateral_drift_z", lateralDriftZ, "m");

            Assert.That(measured, Is.EqualTo(expected).Within(FallDistanceTolerance));
            Assert.That(Mathf.Abs(lateralDriftX), Is.LessThan(LateralDriftTolerance));
            Assert.That(Mathf.Abs(lateralDriftZ), Is.LessThan(LateralDriftTolerance));
        }

        [Test]
        public void ProjectSettingsMatchPhysicsContract()
        {
            var actualGravityX = Physics.gravity.x;
            var actualGravityY = Physics.gravity.y;
            var actualGravityZ = Physics.gravity.z;
            var actualFixedTimestep = Time.fixedDeltaTime;

            Metrics.Record("gravity_x_actual", actualGravityX, "m/s2");
            Metrics.Record("gravity_y_actual", actualGravityY, "m/s2");
            Metrics.Record("gravity_z_actual", actualGravityZ, "m/s2");
            Metrics.Record("fixed_timestep_actual", actualFixedTimestep, "s");

            Assert.That(actualGravityX, Is.EqualTo(ExpectedGravityX).Within(SettingsTolerance));
            Assert.That(actualGravityY, Is.EqualTo(ExpectedGravityY).Within(SettingsTolerance));
            Assert.That(actualGravityZ, Is.EqualTo(ExpectedGravityZ).Within(SettingsTolerance));
            Assert.That(actualFixedTimestep, Is.EqualTo(ExpectedFixedDeltaTime).Within(SettingsTolerance));
            Assert.That(Physics.simulationMode, Is.EqualTo(SimulationMode.FixedUpdate));
        }

        [UnityTearDown]
        public IEnumerator DestroyFixture()
        {
            if (bodyObject != null)
            {
                Object.Destroy(bodyObject);
                bodyObject = null;
            }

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
