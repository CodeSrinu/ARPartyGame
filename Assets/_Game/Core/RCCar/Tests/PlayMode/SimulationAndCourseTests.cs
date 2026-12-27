using System.Collections.Generic;
using System.Linq;
using ARParty.Games.RCSprint;
using ARParty.RCCar.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ARParty.RCCar.Tests
{
    public sealed class SimulationAndCourseTests
    {
        private SimulationMode previousSimulationMode;
        private readonly List<GameObject> objects = new List<GameObject>();
        private readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
        private readonly List<CourseRuntime> courses = new List<CourseRuntime>();

        [SetUp]
        public void SetUp()
        {
            previousSimulationMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < courses.Count; i++) courses[i].DisposeImmediate();
            courses.Clear();
            for (int i = 0; i < objects.Count; i++)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            for (int i = 0; i < assets.Count; i++)
                if (assets[i] != null) Object.DestroyImmediate(assets[i]);
            assets.Clear();
            Physics.simulationMode = previousSimulationMode;
        }

        private CourseDefinition CreateDefinition()
        {
            var definition = ScriptableObject.CreateInstance<CourseDefinition>();
            assets.Add(definition);
            return definition;
        }

        private CourseRuntime BuildCourse(CourseDefinition definition, string name = "RCSprint_TestCourse")
        {
            CourseRuntime runtime = CourseSimBuilder.Build(definition, null, null, null, name);
            courses.Add(runtime);
            return runtime;
        }

        private GameObject Track(GameObject go)
        {
            objects.Add(go);
            return go;
        }

        private sealed class CountingTickable : ISimTickable
        {
            public int Count;
            public float LastDt;

            public void SimTick(uint tick, float dt)
            {
                Count++;
                LastDt = dt;
            }
        }

        [Test]
        public void SimWorldStepsFixedTicksAndFallsBodyInDefaultScene()
        {
            var worldObject = Track(new GameObject("RCSprint_TestWorld"));
            var world = worldObject.AddComponent<SimWorld>();
            var handler = new CountingTickable();
            world.Bind(handler);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Track(body);
            body.transform.position = new Vector3(0f, 2f, 0f);
            body.AddComponent<Rigidbody>().useGravity = true;
            float startY = body.transform.position.y;
            Physics.SyncTransforms();

            for (int i = 0; i < 25; i++)
            {
                world.Step(SimWorld.TickSeconds);
                Physics.Simulate(SimWorld.TickSeconds);
            }

            Assert.That(world.Tick, Is.EqualTo(25u));
            Assert.That(handler.Count, Is.EqualTo(25));
            Assert.That(handler.LastDt, Is.EqualTo(0.02f).Within(1e-6f));
            Assert.That(body.transform.position.y, Is.LessThan(startY - 0.04f));
        }

        [Test]
        public void CourseCollidersMatchDefinitionAndUseLowFrictionGround()
        {
            CourseDefinition definition = CreateDefinition();
            CourseRuntime course = BuildCourse(definition);

            Assert.That(course.BlockColliders, Has.Count.EqualTo(definition.blocks.Length));
            for (int i = 0; i < definition.blocks.Length; i++)
            {
                CourseBlock block = definition.blocks[i];
                BoxCollider collider = course.BlockColliders[i];
                Vector3 worldCenter = collider.transform.TransformPoint(collider.center);
                Assert.That(Vector3.Distance(worldCenter, block.center), Is.LessThan(1e-3f), $"block {block.id} centre");
                Assert.That(Vector3.Distance(collider.size, block.size), Is.LessThan(1e-6f), $"block {block.id} size");
                Assert.That(collider.GetComponent<Rigidbody>(), Is.Null);
            }

            Assert.That(course.GroundCollider.GetComponent<Rigidbody>(), Is.Null);
            Assert.That(course.GroundCollider.sharedMaterial, Is.Not.Null);
            Assert.That(course.GroundCollider.sharedMaterial.dynamicFriction, Is.LessThanOrEqualTo(0.05f));
            Assert.That(course.GroundCollider.sharedMaterial.staticFriction, Is.LessThanOrEqualTo(0.05f));
            Assert.That(course.GroundCollider.sharedMaterial.bounciness, Is.Zero);

            Vector3 groundCenter = course.GroundCollider.transform.TransformPoint(course.GroundCollider.center);
            Vector3 groundSize = course.GroundCollider.size;
            Assert.That(groundCenter.y + groundSize.y * 0.5f, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(groundCenter.x - groundSize.x * 0.5f, Is.LessThanOrEqualTo(definition.boundsMin.x));
            Assert.That(groundCenter.x + groundSize.x * 0.5f, Is.GreaterThanOrEqualTo(definition.boundsMax.x));
            Assert.That(groundCenter.z - groundSize.z * 0.5f, Is.LessThanOrEqualTo(definition.boundsMin.y));
            Assert.That(groundCenter.z + groundSize.z * 0.5f, Is.GreaterThanOrEqualTo(definition.boundsMax.y));
        }

        [Test]
        public void StaticBlockDoesNotMoveWhenStruck()
        {
            CourseDefinition definition = CreateDefinition();
            CourseRuntime course = BuildCourse(definition);
            CourseBlock block = definition.blocks[0];
            Transform blockTransform = course.BlockColliders[0].transform;
            Vector3 blockPosition = blockTransform.position;
            Quaternion blockRotation = blockTransform.rotation;

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Track(sphere);
            sphere.name = "RCSprint_TestSphere";
            sphere.transform.position = new Vector3(block.center.x, block.center.y, block.center.z - 0.25f);
            sphere.transform.localScale = Vector3.one * 0.06f;
            var body = sphere.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = 1.5f;
            body.linearVelocity = new Vector3(0f, 0f, 1.2f);
            Physics.SyncTransforms();

            float radius = 0.03f;
            float minX = block.Min.x;
            float maxX = block.Max.x;
            float minZ = block.Min.z;
            float maxZ = block.Max.z;
            for (int i = 0; i < 50; i++)
            {
                Physics.Simulate(SimWorld.TickSeconds);
                Vector3 p = sphere.transform.position;
                bool insideBlock = p.x > minX && p.x < maxX && p.z > minZ && p.z < maxZ;
                Assert.That(insideBlock, Is.False, $"sphere entered static block on tick {i}: {p}");
            }

            Assert.That(Vector3.Distance(blockTransform.position, blockPosition), Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(blockTransform.rotation, blockRotation), Is.LessThan(1e-3f));
            Assert.That(sphere.transform.position.z, Is.LessThan(block.Min.z - radius + 0.005f));
            Assert.That(course.BlockColliders[0].GetComponent<Rigidbody>(), Is.Null);
        }

        [Test]
        public void TwentyBuildAndDisposeCyclesLeaveNoTestObjects()
        {
            const string prefix = "RCSprint_Cycle_";
            int initialRootCount = SceneManager.GetActiveScene().rootCount;

            for (int i = 0; i < 20; i++)
            {
                CourseDefinition definition = ScriptableObject.CreateInstance<CourseDefinition>();
                CourseRuntime runtime = CourseSimBuilder.Build(definition, null, null, null, prefix + i);
                var worldObject = new GameObject(prefix + i + "_World");
                var world = worldObject.AddComponent<SimWorld>();
                world.Step();
                Physics.Simulate(SimWorld.TickSeconds);
                runtime.DisposeImmediate();
                Object.DestroyImmediate(worldObject);
                Object.DestroyImmediate(definition);
            }

            Physics.SyncTransforms();
            GameObject[] leftovers = Resources.FindObjectsOfTypeAll<GameObject>()
                .Where(g => g != null && g.scene.IsValid() && g.name.StartsWith(prefix))
                .ToArray();
            Assert.That(leftovers, Is.Empty);
            Assert.That(SceneManager.GetActiveScene().rootCount, Is.EqualTo(initialRootCount));
        }
    }
}
