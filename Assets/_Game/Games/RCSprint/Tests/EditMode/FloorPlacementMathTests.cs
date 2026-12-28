using ARParty.Core.AR;
using ARParty.Games.RCSprint;
using NUnit.Framework;
using UnityEngine;

namespace ARParty.Games.RCSprint.Tests
{
    public sealed class FloorPlacementMathTests
    {
        [Test]
        public void AcceptsUpwardNormalWithinTolerance()
        {
            Assert.That(FloorPlacementMath.IsUpwardFloorNormal(Vector3.up), Is.True);
            Vector3 tenDegrees = Quaternion.Euler(10f, 0f, 0f) * Vector3.up;
            Assert.That(FloorPlacementMath.IsUpwardFloorNormal(tenDegrees), Is.True,
                "A normal tilted exactly 10 degrees is still accepted.");
        }

        [Test]
        public void RejectsTiltedAndDegenerateNormals()
        {
            Assert.That(FloorPlacementMath.IsUpwardFloorNormal(Vector3.zero), Is.False);
            Vector3 wall = Vector3.forward;
            Assert.That(FloorPlacementMath.IsUpwardFloorNormal(wall), Is.False, "Walls are not floors.");
            Vector3 steep = Quaternion.Euler(25f, 0f, 0f) * Vector3.up;
            Assert.That(FloorPlacementMath.IsUpwardFloorNormal(steep), Is.False, "Steep surfaces are rejected.");
            Assert.That(FloorPlacementMath.IsUpwardFloorNormal(Vector3.down), Is.False);
        }

        [Test]
        public void CandidateRequiresTrackingAreaAndFloorKind()
        {
            Assert.That(FloorPlacementMath.IsCandidateUsable(true, Vector3.up, 1.0f), Is.True);
            Assert.That(FloorPlacementMath.IsCandidateUsable(false, Vector3.up, 1.0f), Is.False,
                "Untracked planes cannot host a course.");
            Assert.That(FloorPlacementMath.IsCandidateUsable(true, Vector3.up, 0.2f, 0.45f), Is.False,
                "Too little floor area is rejected.");
            Assert.That(FloorPlacementMath.IsCandidateUsable(true, Vector3.up, 1.0f, 0.45f, elevated: true), Is.False,
                "Elevated surfaces are rejected for the floor course.");
            Assert.That(FloorPlacementMath.IsCandidateUsable(true, Vector3.forward, 1.0f), Is.False,
                "Non-floor normal is rejected.");
        }

        [Test]
        public void PoseAlignsForwardAlongPlaneAndKeepsPlaneUp()
        {
            Pose pose = FloorPlacementMath.BuildPose(new Vector3(1f, 0.2f, 2f), Vector3.up,
                new Vector3(1f, -2f, 1f));

            Assert.That(pose.position, Is.EqualTo(new Vector3(1f, 0.2f, 2f)));
            Assert.That(Vector3.Dot(pose.rotation * Vector3.up, Vector3.up), Is.EqualTo(1f).Within(0.0001f));
            Vector3 forward = pose.rotation * Vector3.forward;
            Assert.That(forward.y, Is.EqualTo(0f).Within(0.0001f), "Forward must be flattened onto the plane.");
            Vector3 expected = new Vector3(1f, 0f, 1f).normalized;
            Assert.That(Vector3.Dot(forward, expected), Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void PoseFallsBackToPlaneForwardWhenViewIsVertical()
        {
            Pose pose = FloorPlacementMath.BuildPose(Vector3.zero, Vector3.up, Vector3.down);
            Assert.That(pose.rotation, Is.Not.EqualTo(default(Quaternion)));
            Assert.That((pose.rotation * Vector3.forward).sqrMagnitude, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(Vector3.Dot(pose.rotation * Vector3.up, Vector3.up), Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void OverlayOnlyCourseKeepsMarkingsAndObstaclesButSkipsFloor()
        {
            CourseDefinition definition = ScriptableObject.CreateInstance<CourseDefinition>();
            CourseVisualBuilder.Visuals visuals = null;
            try
            {
                visuals = CourseVisualBuilder.Build(definition, null, null, null, null,
                    null, "AROverlay", overlayOnly: true);

                Assert.That(visuals.Root.transform.Find("Floor"), Is.Null, "AR overlay must not draw a virtual floor.");
                Assert.That(visuals.Root.transform.Find("TrackSurface"), Is.Null, "AR overlay must not replace the real room.");
                Assert.That(visuals.Root.transform.Find("WallLeft"), Is.Null, "AR overlay must not draw perimeter walls.");
                Assert.That(visuals.Root.transform.Find("StartLine"), Is.Not.Null, "Start marking must remain.");
                Assert.That(visuals.Root.transform.Find("FinishLine"), Is.Not.Null, "Finish marking must remain.");
                Assert.That(visuals.Root.transform.Find("BlockVisual_block_1"), Is.Not.Null, "Obstacle visuals must remain.");
                Assert.That(visuals.Root.transform.Find("LaneLeft"), Is.Not.Null, "Course boundary markings must be visible.");
            }
            finally
            {
                if (visuals != null) visuals.DisposeImmediate();
                Object.DestroyImmediate(definition);
            }
        }
    }
}
