using System;
using UnityEngine;

namespace ARParty.RCCar.Sim
{
    /// <summary>
    /// Marks an invisible gameplay-only collider (for example the conservative virtual driving
    /// boundary). It is not derived from real-world scan data and must be distinguished from
    /// detected physical obstacles in feedback and diagnostics.
    /// </summary>
    public sealed class VirtualBoundaryMarker : MonoBehaviour
    {
    }

    /// <summary>One contact-derived collision report from the vehicle chassis.</summary>
    public readonly struct VehicleImpact
    {
        public float Speed { get; }
        public Vector3 Point { get; }
        public Vector3 Normal { get; }
        public string OtherName { get; }
        public bool IsVirtualBoundary { get; }

        public VehicleImpact(float speed, Vector3 point, Vector3 normal, string otherName, bool isVirtualBoundary)
        {
            Speed = speed;
            Point = point;
            Normal = normal;
            OtherName = otherName;
            IsVirtualBoundary = isVirtualBoundary;
        }
    }

    /// <summary>
    /// Reads real physics contacts on the car Rigidbody. Ground/floor contacts are ignored by
    /// their upward-facing normal; remaining contacts are reported with the closing speed along
    /// the contact normal, so feedback reflects actual collisions rather than velocity guesses.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleImpactSensor : MonoBehaviour
    {
        public const float DefaultMinimumImpactSpeed = 0.25f;
        private const float GroundNormalThreshold = 0.55f;

        [SerializeField] private float minimumImpactSpeed = DefaultMinimumImpactSpeed;

        private Rigidbody body;

        /// <summary>Raised for every collision contact above the minimum impact speed.</summary>
        public event Action<VehicleImpact> Impact;

        public float MinimumImpactSpeed
        {
            get => minimumImpactSpeed;
            set => minimumImpactSpeed = Mathf.Max(0f, value);
        }

        /// <summary>Number of non-ground contact reports (before sandbox rate limiting).</summary>
        public int ContactEvents { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
        }

        private void OnCollisionEnter(Collision collision) => Evaluate(collision);
        private void OnCollisionStay(Collision collision) => Evaluate(collision);

        private void Evaluate(Collision collision)
        {
            if (collision == null || collision.contactCount == 0) return;
            if (body == null) body = GetComponent<Rigidbody>();

            float bestSpeed = 0f;
            Vector3 bestPoint = Vector3.zero;
            Vector3 bestNormal = Vector3.up;
            bool foundObstacleContact = false;

            Vector3 center = body != null ? body.worldCenterOfMass : transform.position;
            int count = collision.contactCount;
            for (int i = 0; i < count; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                // Floor / ground contacts are underneath the chassis: their contact normal is
                // vertical. Only side/obstacle contacts drive impact feedback.
                if (Mathf.Abs(contact.normal.y) > GroundNormalThreshold) continue;

                // Orient the contact normal from the obstacle toward the car so separation can
                // be told apart from approach. (Contact normal orientation varies with which
                // collider owns the callback.)
                Vector3 normal = contact.normal;
                if (Vector3.Dot(normal, center - contact.point) < 0f) normal = -normal;

                // While backing away from a wall the car moves along the outward normal; those
                // separating contacts must not be reported as fresh impacts.
                if (body != null && Vector3.Dot(body.linearVelocity, normal) > 0.05f) continue;

                float closingSpeed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
                if (!foundObstacleContact || closingSpeed > bestSpeed)
                {
                    foundObstacleContact = true;
                    bestSpeed = closingSpeed;
                    bestPoint = contact.point;
                    bestNormal = normal;
                }
            }

            if (!foundObstacleContact) return;

            // Some physics states report a tiny/zero relativeVelocity while the solver impulse is
            // significant; fall back to impulse / mass so real hits are not missed.
            if (bestSpeed < minimumImpactSpeed && body != null)
            {
                float impulseSpeed = collision.impulse.magnitude / Mathf.Max(0.05f, body.mass);
                if (impulseSpeed > bestSpeed) bestSpeed = impulseSpeed;
            }

            if (bestSpeed < minimumImpactSpeed) return;

            Collider other = collision.collider;
            bool isBoundary = other != null &&
                              other.GetComponentInParent<VirtualBoundaryMarker>() != null;
            string otherName = other != null ? other.gameObject.name : "unknown";

            ContactEvents++;
            Impact?.Invoke(new VehicleImpact(bestSpeed, bestPoint, bestNormal, otherName, isBoundary));
        }
    }
}
