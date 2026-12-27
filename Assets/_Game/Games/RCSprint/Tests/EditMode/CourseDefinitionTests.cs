using ARParty.Games.RCSprint;
using NUnit.Framework;
using UnityEngine;

namespace ARParty.Games.RCSprint.Tests
{
    public sealed class CourseDefinitionTests
    {
        private CourseDefinition definition;

        [SetUp]
        public void SetUp()
        {
            definition = ScriptableObject.CreateInstance<CourseDefinition>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void DefaultsAreValidWithThreeStaggeredBlocks()
        {
            Assert.That(definition.TryValidate(out string error), Is.True, error);
            Assert.That(definition.blocks, Has.Length.EqualTo(3));
            Assert.That(definition.blocks[0].center.x, Is.LessThan(0f));
            Assert.That(definition.blocks[1].center.x, Is.GreaterThan(0f));
            Assert.That(definition.blocks[2].center.x, Is.LessThan(0f));
        }

        [Test]
        public void RejectsNonPositiveBounds()
        {
            definition.boundsMax.x = definition.boundsMin.x;
            Assert.That(definition.TryValidate(out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void RejectsBlockLackingBoundaryClearance()
        {
            CourseBlock block = definition.blocks[0];
            block.center.x = definition.boundsMin.x + block.size.x * 0.5f;
            definition.blocks[0] = block;
            Assert.That(definition.TryValidate(out _), Is.False);
        }

        [Test]
        public void RejectsBlockLackingStartClearance()
        {
            CourseBlock block = definition.blocks[0];
            block.center = new Vector3(0f, block.size.y * 0.5f, 0.1f);
            definition.blocks[0] = block;
            Assert.That(definition.TryValidate(out _), Is.False);
        }

        [Test]
        public void RejectsBlockLackingFinishClearance()
        {
            CourseBlock block = definition.blocks[0];
            block.center.z = definition.finishZMetres - 0.05f;
            definition.blocks[0] = block;
            Assert.That(definition.TryValidate(out _), Is.False);
        }

        [Test]
        public void RejectsBlocksWithoutMutualClearance()
        {
            CourseBlock block = definition.blocks[1];
            block.center = definition.blocks[0].center + new Vector3(0.05f, 0f, 0f);
            definition.blocks[1] = block;
            Assert.That(definition.TryValidate(out _), Is.False);
        }

        [Test]
        public void RejectsNonPositiveBlockSize()
        {
            CourseBlock block = definition.blocks[0];
            block.size.y = 0f;
            definition.blocks[0] = block;
            Assert.That(definition.TryValidate(out _), Is.False);
        }

        [Test]
        public void RejectsDuplicateOrEmptyBlockIds()
        {
            CourseBlock block = definition.blocks[1];
            block.id = definition.blocks[0].id;
            definition.blocks[1] = block;
            Assert.That(definition.TryValidate(out _), Is.False);

            CourseBlock empty = definition.blocks[0];
            empty.id = " ";
            definition.blocks[0] = empty;
            Assert.That(definition.TryValidate(out _), Is.False);
        }

        [Test]
        public void RejectsFinishBehindStartOrInvalidWidth()
        {
            definition.finishZMetres = -0.2f;
            Assert.That(definition.TryValidate(out _), Is.False);

            definition = ScriptableObject.CreateInstance<CourseDefinition>();
            definition.finishWidthMetres = 0f;
            Assert.That(definition.TryValidate(out _), Is.False);
        }
    }
}
