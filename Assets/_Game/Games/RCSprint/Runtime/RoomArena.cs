using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using ARParty.Core.AR;
using ARParty.RCCar.Sim;

namespace ARParty.Games.RCSprint
{
    // Metres in the confirmed anchor frame. Freeze one coherent scan for the drive.
    public sealed class RoomArena
    {
        public readonly List<Vector2> Floor = new();
        public readonly List<(Vector2 a, Vector2 b, bool edge)> Lines = new();
        public readonly List<List<Vector2>> Obstacles = new();

        public static RoomArena Capture(RoomPlaneScanner scanner, ARPlane floor, Transform origin)
        {
            var arena = new RoomArena();
            if (floor == null || floor.subsumedBy != null || floor.trackingState != TrackingState.Tracking ||
                floor.alignment != PlaneAlignment.HorizontalUp) return arena;
            foreach (var plane in scanner.CurrentPlanes())
            {
                var shape = new List<Vector2>();
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                foreach (var point in plane.boundary)
                {
                    Vector3 p = origin.InverseTransformPoint(plane.transform.TransformPoint(new Vector3(point.x,0,point.y)));
                    min = Mathf.Min(min,p.y);
                    max = Mathf.Max(max,p.y);
                    shape.Add(new Vector2(p.x,p.z));
                }
                if (shape.Count < 3) continue;
                if (plane == floor) arena.SetFloor(shape);
                else if (plane.alignment == PlaneAlignment.Vertical)
                    arena.AddWall(shape,min,max);
                else if (plane.alignment == PlaneAlignment.HorizontalUp && min > .035f && max < .16f)
                {
                    // A low, raised patch e.g. a step. Never extrude a tabletop to the floor.
                    arena.Obstacles.Add(shape);
                    arena.Perimeter(shape,false);
                }
            }
            return arena;
        }

        public void SetFloor(List<Vector2> polygon)
        {
            Floor.AddRange(polygon);
            Perimeter(polygon,true);
        }

        void Perimeter(List<Vector2> polygon,bool edge)
        {
            for (int i=0;i<polygon.Count;i++)
            {
                Vector2 a=polygon[i], b=polygon[(i+1)%polygon.Count];
                if ((a-b).sqrMagnitude > .000001f) Lines.Add((a,b,edge));
            }
        }

        public void AddWall(List<Vector2> polygon,float bottom,float top)
        {
            // Only project surfaces reaching towards floor level. Ignore high shelves.
            if (bottom > .18f || top < .035f || polygon.Count < 2) return;
            Vector2 a=polygon[0], b=a;
            foreach (var point in polygon) if ((point-a).sqrMagnitude > (b-a).sqrMagnitude) b=point;
            foreach (var point in polygon) if ((point-b).sqrMagnitude > (a-b).sqrMagnitude) a=point;
            if ((a-b).sqrMagnitude >= .0025f) Lines.Add((a,b,false));
        }

        static bool Inside(List<Vector2> poly,Vector2 p)
        {
            bool inside=false;
            for(int i=0,j=poly.Count-1;i<poly.Count;j=i++)
            {
                var a=poly[i]; var b=poly[j];
                if ((a.y>p.y)!=(b.y>p.y) && p.x < (b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x) inside=!inside;
            }
            return inside;
        }

        public bool Fits(Vector2 p)
        {
            if (!Inside(Floor,p) || Mathf.Abs(p.x)>2.55f || Mathf.Abs(p.y-.5f)>2.55f) return false;
            foreach (var poly in Obstacles) if (Inside(poly,p)) return false;
            foreach (var l in Lines)
            {
                Vector2 d=l.b-l.a;
                float t=Mathf.Clamp01(Vector2.Dot(p-l.a,d)/d.sqrMagnitude);
                if ((p-l.a-t*d).sqrMagnitude < .19f*.19f) return false;
            }
            return true;
        }

        public void Build(Transform root)
        {
            foreach (var line in Lines)
            {
                var d=line.b-line.a;
                var c=(line.a+line.b)*.5f;
                var go=new GameObject(line.edge ? "ScanEdge" : "DetectedSurface");
                go.transform.SetParent(root,false);
                go.transform.localPosition=new Vector3(c.x,.09f,c.y);
                go.transform.localRotation=Quaternion.LookRotation(new Vector3(d.x,0,d.y));
                if (line.edge) go.AddComponent<VirtualBoundaryMarker>();
                var box=go.AddComponent<BoxCollider>();
                box.size=new Vector3(.048f,.22f,d.magnitude+.048f);
                box.contactOffset=.001f;
            }
        }
    }
}
