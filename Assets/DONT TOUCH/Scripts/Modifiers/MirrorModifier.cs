namespace DONT_TOUCH.Scripts.Modifiers
{
    using UnityEngine;

    public class MirrorModifier : ModifierBase
    {
        public bool AxisX = true, AxisY, AxisZ;

        private Matrix4x4 Mirror => Matrix4x4.Scale(new Vector3(AxisX ? -1f : 1f, AxisY ? -1f : 1f, AxisZ ? -1f : 1f));

        protected override void PreviewModifier()
        {
            Matrix4x4 mirror = ToWorld(Mirror);
            foreach (PrimitiveComponent primitive in GetComponentsInChildren<PrimitiveComponent>())
                DrawPreview(primitive, mirror * primitive.transform.localToWorldMatrix * GetOwnMirror(primitive.transform));
        }

        override internal void ApplyModifier()
        {
            GameObject copy = Instantiate(gameObject, transform.parent);
            DestroyImmediate(copy.GetComponent<MirrorModifier>());
            MirrorBlock(copy.transform, Mirror);

            base.ApplyModifier();
        }

        private void MirrorBlock(Transform block, Matrix4x4 parentMirror)
        {
            Matrix4x4 ownMirror = GetOwnMirror(block);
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
                    MirrorBlock(child, ownMirror);
            }
        }

        /// <summary>
        /// Gets the mirror that doesn't change the shape of the block. Together with the mirror of the parent it turns the block to the mirrored side, without a negative scale.
        /// </summary>
        private Matrix4x4 GetOwnMirror(Transform block)
        {
            if (IsSymmetric(block))
                return Mirror;

            // Mirroring on two axes is the same as turning by 180 degrees.
            if (!(AxisX ^ AxisY ^ AxisZ))
                return Matrix4x4.identity;

            if (block.TryGetComponent(out PrimitiveComponent _) && block.tag is nameof(PrimitiveToyType.Triangle90) or nameof(PrimitiveToyType.Triangle90Solid))
                return Triangle90Mirror;

            return Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
        }

        private bool IsSymmetric(Transform block)
        {
            if (!block.TryGetComponent(out SchematicBlock schematicBlock))
                return true;

            if (schematicBlock is not PrimitiveComponent)
                return schematicBlock is Schematic or EmptyComponent or InteractableComponent or WaypointComponent;

            return block.tag switch
            {
                nameof(PrimitiveToyType.Plane) => !AxisY,
                nameof(PrimitiveToyType.Quad) or nameof(PrimitiveToyType.Cone) => !AxisZ,
                nameof(PrimitiveToyType.Triangle) or nameof(PrimitiveToyType.TriangleSolid) => !AxisY && !AxisZ,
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