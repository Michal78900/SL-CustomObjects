namespace DONT_TOUCH.Scripts.Modifiers
{
    using System.Collections.Generic;
    using UnityEngine;

    public class ArrayModifier : ModifierBase
    {
        [Min(1)]
        public uint Count = 2;

        public Vector3 RelativeOffset = new(1f, 0f, 0f);

        protected override IEnumerable<Matrix4x4> GetChanges()
        {
            for (int i = 1; i < Count; i++)
                yield return Matrix4x4.Translate(RelativeOffset * i);
        }
    }
}