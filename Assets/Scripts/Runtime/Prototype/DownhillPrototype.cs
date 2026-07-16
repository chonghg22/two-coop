using UnityEngine;

namespace PaddleCoop.Prototype
{
    /// <summary>
    /// T-003a's runtime-only downhill physics prototype.
    /// </summary>
    public sealed class DownhillPrototype : MonoBehaviour
    {
        private const string GroundLayerName = "Ground";
        private const string VehicleLayerName = "Vehicle";
        private const string StandardShaderName = "Standard";

        [Header("Physics tuning")]
        [SerializeField] private float ballRadius = 1f;
        [SerializeField] private float ballMass = 1f;
        [SerializeField] private float slopeAngleDegrees = 8f;
        [SerializeField] private float linearDamping = 0.15f;
        [SerializeField] private float courseLength = 200f;
        [SerializeField] private float courseWidth = 20f;

        [Header("Runtime presentation")]
        [SerializeField] private float courseThickness = 1f;
        [SerializeField] private Vector3 cameraOffset = new(0f, 5f, -10f);
        [SerializeField] private Vector3 cameraEulerAngles = new(18f, 0f, 0f);
        [SerializeField] private float cameraFieldOfView = 60f;
        [SerializeField] private Color cameraBackgroundColor = new(0.19215687f, 0.3019608f, 0.4745098f, 1f);
        [SerializeField] private Vector3 lightEulerAngles = new(50f, -30f, 0f);
        [SerializeField] private Color courseColor = new(0.35f, 0.55f, 0.3f, 1f);
        [SerializeField] private Color ballColor = new(0.95f, 0.55f, 0.15f, 1f);

        private Rigidbody ballBody;
        private Transform followCamera;
        private PlankRoll plankRoll;
        private VehicleSteering vehicleSteering;

        public void Build()
        {
            var frictionlessMaterial = CreateFrictionlessMaterial();
            var course = CreateCourse(frictionlessMaterial);
            ballBody = CreateBall(course.transform, frictionlessMaterial);

            var plankObject = new GameObject("Plank");
            plankRoll = plankObject.AddComponent<PlankRoll>();
            plankRoll.Initialize(ballBody, course.transform, ballRadius);

            // Steering lives on the ball GameObject so it receives the ball's own
            // collision callbacks (grounded detection). It applies the lateral force;
            // it never touches the plank's roll state (obstacles do that in T-003b-3).
            vehicleSteering = ballBody.gameObject.AddComponent<VehicleSteering>();
            vehicleSteering.Initialize(
                ballBody,
                course.transform,
                ballRadius,
                plankRoll.PlankHalfLateralWidth,
                plankRoll.transform);

            followCamera = CreateCamera(ballBody.position).transform;
            CreateDirectionalLight();
        }

        private PhysicsMaterial CreateFrictionlessMaterial()
        {
            var material = new PhysicsMaterial("FrictionlessPrototype")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            return material;
        }

        private GameObject CreateCourse(PhysicsMaterial physicsMaterial)
        {
            var course = GameObject.CreatePrimitive(PrimitiveType.Cube);
            course.name = "SlopeCourse";
            course.layer = RequireLayer(GroundLayerName);
            course.transform.SetPositionAndRotation(
                Vector3.zero,
                Quaternion.Euler(slopeAngleDegrees, 0f, 0f));
            course.transform.localScale = new Vector3(courseWidth, courseThickness, courseLength);

            course.GetComponent<BoxCollider>().sharedMaterial = physicsMaterial;
            course.GetComponent<Renderer>().sharedMaterial = CreateVisualMaterial(courseColor);
            return course;
        }

        private Rigidbody CreateBall(Transform course, PhysicsMaterial physicsMaterial)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Ball";
            ball.layer = RequireLayer(VehicleLayerName);
            ball.transform.localScale = Vector3.one * (ballRadius * 2f);

            // Keep the sphere's centre one radius inside the top edge and one radius
            // above the surface so it starts in contact without overlapping the cube.
            var normalizedStartInset = ballRadius / courseLength;
            var surfacePoint = course.TransformPoint(
                new Vector3(0f, 0.5f, -0.5f + normalizedStartInset));
            ball.transform.position = surfacePoint + course.up * ballRadius;

            ball.GetComponent<SphereCollider>().sharedMaterial = physicsMaterial;
            ball.GetComponent<Renderer>().sharedMaterial = CreateVisualMaterial(ballColor);

            var body = ball.AddComponent<Rigidbody>();
            body.mass = ballMass;
            body.linearDamping = linearDamping;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return body;
        }

        private Camera CreateCamera(Vector3 ballPosition)
        {
            var cameraObject = new GameObject("MainCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetPositionAndRotation(
                ballPosition + cameraOffset,
                Quaternion.Euler(cameraEulerAngles));

            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = false;
            camera.fieldOfView = cameraFieldOfView;
            camera.backgroundColor = cameraBackgroundColor;
            return camera;
        }

        private void CreateDirectionalLight()
        {
            var lightObject = new GameObject("Directional Light");
            lightObject.transform.rotation = Quaternion.Euler(lightEulerAngles);

            var directionalLight = lightObject.AddComponent<Light>();
            directionalLight.type = LightType.Directional;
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

        private void LateUpdate()
        {
            if (ballBody == null || followCamera == null)
            {
                return;
            }

            followCamera.position = ballBody.position + cameraOffset;
        }

        private void OnGUI()
        {
            if (ballBody == null)
            {
                return;
            }

            GUI.Label(new Rect(16f, 16f, 320f, 24f), $"Speed: {ballBody.linearVelocity.magnitude:F2} m/s");
            GUI.Label(new Rect(16f, 40f, 320f, 24f), $"Height Y: {ballBody.position.y:F2} m");
        }
    }
}
