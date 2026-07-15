using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PaddleCoop.Tests
{
    public sealed class Physics2DBaselineTests : MetricTestBase
    {
        private const float ContractGravityMagnitude = 9.81f;
        private const float ContractFixedDeltaTime = 0.02f;
        private const int ContractFixedStepCount = 50;
        private const int FixedStepsToRun = 50;

        private GameObject bodyObject;
        private Scene fixtureScene;
        private Scene previousActiveScene;

        [UnityTest]
        public IEnumerator RigidbodyFallsAccordingToProjectPhysicsContract()
        {
            previousActiveScene = SceneManager.GetActiveScene();
            fixtureScene = SceneManager.CreateScene(nameof(Physics2DBaselineTests));
            SceneManager.SetActiveScene(fixtureScene);

            bodyObject = new GameObject("Physics2DBaselineBody");
            var body = bodyObject.AddComponent<Rigidbody2D>();
            body.gravityScale = 1f;
            body.linearDamping = 0f;
            body.bodyType = RigidbodyType2D.Dynamic;
            body.position = Vector2.zero;

            for (var step = 0; step < FixedStepsToRun; step++)
            {
                yield return new WaitForFixedUpdate();
            }

            var measured = Mathf.Abs(bodyObject.transform.position.y);
            var expected = ContractGravityMagnitude
                * ContractFixedDeltaTime
                * ContractFixedDeltaTime
                * ContractFixedStepCount
                * (ContractFixedStepCount + 1)
                / 2f;
            var errorPercent = Mathf.Abs(measured - expected) / expected * 100f;

            Metrics.Record("fall_distance_measured", measured, "m");
            Metrics.Record("fall_distance_expected", expected, "m");
            Metrics.Record("error_pct", errorPercent, "%");
            Metrics.Record("fixed_delta_time", Time.fixedDeltaTime, "s");
            Metrics.Record("gravity_y", Physics2D.gravity.y, "m/s2");
            Metrics.Record("fixed_steps", FixedStepsToRun, "count");

            Assert.That(measured, Is.EqualTo(expected).Within(1.0).Percent);
            Assert.That(measured, Is.GreaterThan(1.0));
            Assert.That(Physics2D.simulationMode, Is.EqualTo(SimulationMode2D.FixedUpdate));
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
