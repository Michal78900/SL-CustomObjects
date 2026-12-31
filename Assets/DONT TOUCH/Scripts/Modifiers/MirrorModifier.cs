namespace DONT_TOUCH.Scripts.Modifiers
{
    using System.Collections.Generic;
    using UnityEngine;

    public class MirrorModifier : ModifierBase
    {
        public bool AxisX = true, AxisY, AxisZ;

        protected override IEnumerable<Matrix4x4> GetChanges()
        {
            if (AxisX || AxisY || AxisZ)
                yield return Matrix4x4.Scale(new Vector3(AxisX ? -1f : 1f, AxisY ? -1f : 1f, AxisZ ? -1f : 1f));
        }

        /// <summary>
        /// Moves the block to a place made by modifiers. Mirrored blocks are turned to the mirrored side, without a negative scale.
        /// </summary>
        internal static void Move(Transform block, Matrix4x4 place)
        {
            Matrix4x4 mirror = Matrix4x4.Scale(new Vector3(place.m00, place.m11, place.m22));
            if (mirror.isIdentity)
                block.localPosition += (Vector3)place.GetColumn(3);
            else
                MirrorBlock(block, place, mirror);
        }

        private static void MirrorBlock(Transform block, Matrix4x4 parentMirror, Matrix4x4 mirror)
        {
            Matrix4x4 ownMirror = GetOwnMirror(block, mirror);
            Matrix4x4 position = parentMirror * Matrix4x4.TRS(block.localPosition, block.localRotation, block.localScale) * ownMirror;
            Matrix4x4 rotation = parentMirror * Matrix4x4.Rotate(block.localRotation) * ownMirror;
            Matrix4x4 scale = ownMirror * Matrix4x4.Scale(block.localScale) * ownMirror;

            block.localPosition = position.GetColumn(3);
            block.localRotation = Quaternion.LookRotation(rotation.GetColumn(2), rotation.GetColumn(1));
            block.localScale = new Vector3(scale.m00, scale.m11, scale.m22);

            foreach (Transform child in block)
            {
                // Models of lockers, doors and other blocks move with their block.
                if (child.GetComponentInChildren<SchematicBlock>(true) != null)
                    MirrorBlock(child, ownMirror, mirror);
            }
        }

        /// <summary>
        /// Gets the mirror that doesn't change the shape of the block. Together with the mirror of the parent it only turns the block.
        /// </summary>
        private static Matrix4x4 GetOwnMirror(Transform block, Matrix4x4 mirror)
        {
            if (IsSymmetric(block, mirror))
                return mirror;

            // Mirroring on two axes is the same as turning by 180 degrees.
            return mirror.determinant > 0f ? Matrix4x4.identity : GetShapeMirror(block);
        }

        internal static Matrix4x4 GetShapeMirror(Transform block)
        {
            if (block.TryGetComponent(out PrimitiveComponent _) && block.tag is nameof(PrimitiveToyType.Triangle90) or nameof(PrimitiveToyType.Triangle90Solid))
                return Triangle90Mirror;

            return Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
        }

        private static bool IsSymmetric(Transform block, Matrix4x4 mirror)
        {
            if (!block.TryGetComponent(out SchematicBlock schematicBlock))
                return true;

            if (schematicBlock is not PrimitiveComponent)
                return schematicBlock is Schematic or EmptyComponent or InteractableComponent or WaypointComponent;

            bool mirrorsY = mirror.m11 < 0f, mirrorsZ = mirror.m22 < 0f;
            return block.tag switch
            {
                nameof(PrimitiveToyType.Plane) => !mirrorsY,
                nameof(PrimitiveToyType.Quad) or nameof(PrimitiveToyType.Cone) => !mirrorsZ,
                nameof(PrimitiveToyType.Triangle) or nameof(PrimitiveToyType.TriangleSolid) => !mirrorsY && !mirrorsZ,
                nameof(PrimitiveToyType.Triangle90) or nameof(PrimitiveToyType.Triangle90Solid) => false,
                _ => true,
            };
        }

        // The right angle of the mesh is at (0, -1), and the other corners at (0, 0) and (-1, -1). This swaps the other two.
        private static readonly Matrix4x4 Triangle90Mirror = new(
            new Vector4(0f, -1f, 0f, 0f),
            new Vector4(-1f, 0f, 0f, 0f),
            new Vector4(0f, 0f, 1f, 0f),
            new Vector4(-1f, -1f, 0f, 1f));
    }
}