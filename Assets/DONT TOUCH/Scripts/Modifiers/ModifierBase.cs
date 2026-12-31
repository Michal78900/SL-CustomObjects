namespace DONT_TOUCH.Scripts.Modifiers
{
    using UnityEngine;

    [ExecuteInEditMode]
    public abstract class ModifierBase : MonoBehaviour
    {
        public bool Apply;

        private void OnDrawGizmos()
        {
            if (!enabled)
                return;
            
            PreviewModifier();
        }

        private void Update()
        {
            if (!Apply)
                return;
            
            Apply = false;
            GameObject copy = Instantiate(transform.root.gameObject);
            copy.SetActive(false);

            ApplyModifier();
        }

        /// <summary>
        /// Converts a change in the space of the parent, in which modifiers work, to world space.
        /// </summary>
        protected Matrix4x4 ToWorld(Matrix4x4 change)
        {
            Transform parent = transform.parent;
            return parent == null ? change : parent.localToWorldMatrix * change * parent.worldToLocalMatrix;
        }

        protected void DrawPreview(PrimitiveComponent primitive, Matrix4x4 matrix)
        {
            Gizmos.color = primitive.Color;
            Gizmos.matrix = matrix;
            Gizmos.DrawMesh(primitive._filter.sharedMesh);

            // These shapes can't be seen from behind, so the outline shows where they are.
            if (primitive.tag is nameof(PrimitiveToyType.Quad) or nameof(PrimitiveToyType.Plane) or nameof(PrimitiveToyType.Triangle) or nameof(PrimitiveToyType.Triangle90))
                Gizmos.DrawWireMesh(primitive._filter.sharedMesh);
        }

        protected abstract void PreviewModifier();

        internal virtual void ApplyModifier() => DestroyImmediate(this);
    }
}