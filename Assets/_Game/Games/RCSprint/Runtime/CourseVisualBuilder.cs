using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARParty.Games.RCSprint
{
    /// <summary>
    /// Builds the visual layer of the sprint course (floor mesh, track surface, start/finish
    /// markings, obstacle visuals) from the same CourseDefinition that drives physics.
    /// Purely visual: no colliders, no physics materials, no layer changes.
    /// </summary>
    public static class CourseVisualBuilder
    {
        /// <summary>Instantiated visuals parented under one root. Dispose destroys it.</summary>
        public sealed class Visuals : IDisposable
        {
            public GameObject Root { get; }
            public Visuals(GameObject root) { Root = root; }
            public void Dispose()
            {
                if (Root != null) UnityEngine.Object.Destroy(Root);
            }
            public void DisposeImmediate()
            {
                if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
            }
        }

        public static Visuals Build(CourseDefinition definition, Material groundMaterial,
            Material lineMaterial, Material blockMaterial, Material wallMaterial,
            Transform parent = null, string rootName = "RCSprint_CourseVisuals",
            bool overlayOnly = false)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));

            var root = new GameObject(rootName);
            if (parent != null) root.transform.SetParent(parent, false);

            Vector2 min = definition.boundsMin;
            Vector2 max = definition.boundsMax;
            float width = max.x - min.x;
            float depth = max.y - min.y;
            float cx = (min.x + max.x) * 0.5f;
            float cz = (min.y + max.y) * 0.5f;

            if (!overlayOnly)
            {
                // ---- Outer floor (extends beyond track, so the camera never sees void) ----
                const float floorMargin = 3f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name = "Floor";
                floor.transform.SetParent(root.transform, false);
                floor.transform.localPosition = new Vector3(cx, 0f, cz);
                floor.transform.localScale = new Vector3(
                    (width + floorMargin * 2f) / 10f, 1f, (depth + floorMargin * 2f) / 10f);
                DestroyCollider(floor);
                floor.GetComponent<MeshRenderer>().sharedMaterial = groundMaterial;

                // ---- Raised track surface ----
                var track = GameObject.CreatePrimitive(PrimitiveType.Cube);
                track.name = "TrackSurface";
                track.transform.SetParent(root.transform, false);
                track.transform.localPosition = new Vector3(cx, 0.005f, cz);
                track.transform.localScale = new Vector3(width + 0.04f, 0.01f, depth + 0.04f);
                DestroyCollider(track);
                track.GetComponent<MeshRenderer>().sharedMaterial = wallMaterial;

                // ---- Perimeter walls (low, non-collide visual only) ----
                BuildWall(root.transform, new Vector3(min.x - 0.05f, 0.05f, cz), new Vector3(0.1f, 0.1f, depth), wallMaterial, "WallLeft");
                BuildWall(root.transform, new Vector3(max.x + 0.05f, 0.05f, cz), new Vector3(0.1f, 0.1f, depth), wallMaterial, "WallRight");
                BuildWall(root.transform, new Vector3(cx, 0.05f, max.y + 0.05f), new Vector3(width + 0.2f, 0.1f, 0.1f), wallMaterial, "WallFar");
                BuildWall(root.transform, new Vector3(cx, 0.05f, min.y - 0.05f), new Vector3(width + 0.2f, 0.1f, 0.1f), lineMaterial, "WallStart");
            }
            else
            {
                // AR overlay: no virtual floor or walls, only race markings painted onto the
                // real detected floor with thin edge lanes that mark the course bounds.
                const float laneWidth = 0.025f;
                BuildWall(root.transform, new Vector3(min.x, 0.004f, cz), new Vector3(laneWidth, 0.002f, depth), lineMaterial, "LaneLeft");
                BuildWall(root.transform, new Vector3(max.x, 0.004f, cz), new Vector3(laneWidth, 0.002f, depth), lineMaterial, "LaneRight");
                BuildWall(root.transform, new Vector3(cx, 0.004f, max.y), new Vector3(width, 0.002f, laneWidth), blockMaterial, "LaneFar");
                BuildWall(root.transform, new Vector3(cx, 0.004f, min.y), new Vector3(width, 0.002f, laneWidth), lineMaterial, "LaneStart");
            }

            // ---- Start line (white strip at start, across track width) ----
            var startLine = GameObject.CreatePrimitive(PrimitiveType.Cube);
            startLine.name = "StartLine";
            startLine.transform.SetParent(root.transform, false);
            startLine.transform.localPosition = new Vector3(cx, 0.012f, definition.startPosition.z + 0.08f);
            startLine.transform.localScale = new Vector3(width - 0.08f, 0.004f, 0.05f);
            DestroyCollider(startLine);
            startLine.GetComponent<MeshRenderer>().sharedMaterial = lineMaterial;

            // ---- Finish line: checkered strip + cyan accent borders ----
            var finishLine = GameObject.CreatePrimitive(PrimitiveType.Cube);
            finishLine.name = "FinishLine";
            finishLine.transform.localPosition = new Vector3(cx, 0.012f, definition.finishZMetres);
            finishLine.transform.SetParent(root.transform, false);
            finishLine.transform.localScale = new Vector3(width - 0.08f, 0.004f, 0.05f);
            DestroyCollider(finishLine);
            finishLine.GetComponent<MeshRenderer>().sharedMaterial = lineMaterial;

            var finishAccentL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            finishAccentL.name = "FinishAccentLeft";
            finishAccentL.transform.SetParent(root.transform, false);
            finishAccentL.transform.localPosition = new Vector3(min.x + 0.06f, 0.014f, definition.finishZMetres);
            finishAccentL.transform.localScale = new Vector3(0.05f, 0.008f, 0.14f);
            DestroyCollider(finishAccentL);
            finishAccentL.GetComponent<MeshRenderer>().sharedMaterial = blockMaterial;

            var finishAccentR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            finishAccentR.name = "FinishAccentRight";
            finishAccentR.transform.SetParent(root.transform, false);
            finishAccentR.transform.localPosition = new Vector3(max.x - 0.06f, 0.014f, definition.finishZMetres);
            finishAccentR.transform.localScale = new Vector3(0.05f, 0.008f, 0.14f);
            DestroyCollider(finishAccentR);
            finishAccentR.GetComponent<MeshRenderer>().sharedMaterial = blockMaterial;

            // ---- Obstacle visuals match physics boxes 1:1 ----
            for (int i = 0; i < definition.blocks.Length; i++)
            {
                CourseBlock block = definition.blocks[i];
                var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "BlockVisual_" + block.id;
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = block.center;
                visual.transform.localScale = block.size;
                DestroyCollider(visual);
                visual.GetComponent<MeshRenderer>().sharedMaterial = blockMaterial;
            }

            return new Visuals(root);
        }

        private static void BuildWall(Transform parent, Vector3 localPosition, Vector3 size,
            Material material, string name)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(parent, false);
            wall.transform.localPosition = localPosition;
            wall.transform.localScale = size;
            DestroyCollider(wall);
            wall.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void DestroyCollider(GameObject primitive)
        {
            var collider = primitive.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
        }
    }
}
