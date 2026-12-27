using ARParty.RCCar.Client;
using ARParty.RCCar.Sim;
using UnityEngine;

namespace ARParty.Games.RCSprint
{
    /// <summary>
    /// Scene host for the RC Sprint sandbox. Created at runtime by the platform shell when
    /// the Sandbox state is entered (host selects RC Sprint and starts). Owns the SimWorld
    /// tick, the RCSprintSandbox world, and relays speed/finish/impact events to UI.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class RCSprintSandboxHost : MonoBehaviour
    {
        [Header("Assets")]
        [SerializeField] private CourseDefinition courseDefinition;
        [SerializeField] private VehicleConfig vehicleConfig;
        [SerializeField] private GameObject carVisualPrefab;

        [Header("Materials (URP)")]
        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Material blockMaterial;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material carBodyMaterial;
        [SerializeField] private Material carGlassMaterial;

        [Header("Audio")]
        [SerializeField] private AudioClip motorLoopClip;

        [Header("Placement")]
        [Tooltip("Where the sandbox world sits. Defaults to 1.2 m in front of the main camera at floor height for the virtual sandbox.")]
        [SerializeField] private Vector3 courseOffsetFromCamera = new Vector3(0f, -1.1f, 1.4f);

        private SimWorld simWorld;
        private RCSprintSandbox sandbox;
        private bool destroyed;

        public RCSprintSandbox Sandbox => sandbox;
        public bool IsRunning => sandbox != null;

        /// <summary>UI hook: latest speed in m/s.</summary>
        public float SpeedMetresPerSecond => sandbox != null ? sandbox.SpeedMetresPerSecond : 0f;

        /// <summary>UI hook: true once this run crossed the finish.</summary>
        public bool Finished => sandbox != null && sandbox.Finished;

        public event System.Action<float> OnSpeedChanged
        {
            add { if (sandbox != null) sandbox.OnSpeedChanged += value; }
            remove { if (sandbox != null) sandbox.OnSpeedChanged -= value; }
        }

        public event System.Action OnFinished
        {
            add { if (sandbox != null) sandbox.OnFinished += value; }
            remove { if (sandbox != null) sandbox.OnFinished -= value; }
        }

        public event System.Action<float> OnImpact
        {
            add { if (sandbox != null) sandbox.OnImpact += value; }
            remove { if (sandbox != null) sandbox.OnImpact -= value; }
        }

        private void Awake()
        {
            simWorld = gameObject.AddComponent<SimWorld>();
        }

        /// <summary>
        /// Runtime asset wiring without scene edits: loads the course, config, car prefab,
        /// materials and motor loop clip from the RCSprint Resources folder, then the
        /// caller-imposed serialized fields are populated. Call before Start runs.
        /// </summary>
        public bool ConfigureFromResources()
        {
            courseDefinition = Resources.Load<CourseDefinition>("RCSprint/RCSprint_Course");
            vehicleConfig = Resources.Load<VehicleConfig>("RCSprint/RCSprint_VehicleConfig");
            carVisualPrefab = Resources.Load<GameObject>("RCSprint/RCSprint_Car");

            groundMaterial = Resources.Load<Material>("RCSprint/RCSprint_Ground");
            lineMaterial = Resources.Load<Material>("RCSprint/RCSprint_Line");
            blockMaterial = Resources.Load<Material>("RCSprint/RCSprint_Block");
            wallMaterial = Resources.Load<Material>("RCSprint/RCSprint_Wall");
            carBodyMaterial = Resources.Load<Material>("RCSprint/RCSprint_CarBody");
            carGlassMaterial = Resources.Load<Material>("RCSprint/RCSprint_CarGlass");

            motorLoopClip = Resources.Load<AudioClip>("RCSprint/RCSprint_MotorLoop");

            bool ok = courseDefinition != null && vehicleConfig != null && carVisualPrefab != null &&
                      groundMaterial != null && lineMaterial != null && blockMaterial != null &&
                      wallMaterial != null && carBodyMaterial != null && carGlassMaterial != null;
            if (!ok)
            {
                Debug.LogError("RCSprintSandboxHost: missing sandbox assets in Resources/RCSprint. " +
                               "course=" + (courseDefinition != null) + " config=" + (vehicleConfig != null) +
                               " car=" + (carVisualPrefab != null), this);
            }

            return ok;
        }

        private void Start()
        {
            if (courseDefinition == null || vehicleConfig == null || carVisualPrefab == null)
            {
                Debug.LogError("RCSprintSandboxHost is missing serialized references; sandbox cannot start.", this);
                enabled = false;
                return;
            }

            var inputRouter = new RCCarInputRouter(new InputSystemKeyboardDriveSource());

            Camera main = Camera.main;
            Vector3 origin = main != null
                ? main.transform.position + main.transform.rotation * courseOffsetFromCamera
                : new Vector3(0f, 0f, 1.4f);
            origin.y = main != null ? main.transform.position.y + courseOffsetFromCamera.y : 0f;

            sandbox = new RCSprintSandbox(
                courseDefinition, vehicleConfig, carVisualPrefab,
                groundMaterial, lineMaterial, blockMaterial, wallMaterial,
                carBodyMaterial, carGlassMaterial, inputRouter,
                origin, Quaternion.identity, motorLoopClip);

            sandbox.BindTo(simWorld);
        }

        private void Update()
        {
            if (sandbox == null) return;
            sandbox.UpdatePresentation(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (destroyed) return;
            destroyed = true;
            if (sandbox != null) sandbox.Dispose();
        }

        /// <summary>UI hook: reset the car to the start line.</summary>
        public void ResetCar()
        {
            sandbox?.ResetCar();
        }
    }
}
