using System;
using UnityEngine;

namespace ARParty.Games.RCSprint
{
    /// <summary>One static obstacle in course metres. The box rests on the course floor.</summary>
    [Serializable]
    public struct CourseBlock
    {
        public string id;
        public Vector3 center;
        public Vector3 size;

        public CourseBlock(string id, Vector3 center, Vector3 size)
        {
            this.id = id;
            this.center = center;
            this.size = size;
        }

        public Vector3 Min => center - size * 0.5f;
        public Vector3 Max => center + size * 0.5f;
    }
}
