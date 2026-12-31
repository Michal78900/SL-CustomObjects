namespace DONT_TOUCH.Scripts.Modifiers
{
    using System.Collections.Generic;
    using System.Linq;
    using UnityEditor;
    using UnityEngine;

    /// <summary>
    /// Modifiers on one object work from top to bottom, and each one gets the result of the previous one. Modifiers of the children work before the ones of the parent.
    /// </summary>
    public abstract class ModifierBase : MonoBehaviour
    {
        // Without this method Unity doesn't show the checkbox that hides the preview.
        private void OnEnable() { }

        private void OnDrawGizmos()
        {
            if (!enabled)
                return;

            PreviewModifier();
        }

        /// <summary>
        /// Gets the place of every copy made by this modifier, as a change in the space of the parent. The original isn't included.
        /// </summary>
        protected abstract IEnumerable<Matrix4x4> GetChanges();

        /// <summary>
        /// Applies all modifiers of this object and its children.
        /// </summary>
        internal void ApplyAll()
        {
            foreach (ModifierBase modifier in GetComponentsInChildren<ModifierBase>(true))
            {
                // Null means that it was already applied together with another one.
                if (modifier != null && modifier.transform != transform)
                    modifier.ApplyAll();
            }

            List<Matrix4x4> places = new() { Matrix4x4.identity };
            foreach (ModifierBase modifier in GetComponents<ModifierBase>())
                AddCopies(places, modifier.GetChanges());

            foreach (Matrix4x4 place in places.Skip(1))
            {
                GameObject copy = Instantiate(gameObject, transform.parent);
                foreach (ModifierBase modifier in copy.GetComponents<ModifierBase>())
                    DestroyImmediate(modifier);

                MirrorModifier.Move(copy.transform, place);

                // The export applies modifiers in play mode, where there is nothing to undo.
                if (!Application.isPlaying)
                    Undo.RegisterCreatedObjectUndo(copy, "Apply modifiers");
            }

            foreach (ModifierBase modifier in GetComponents<ModifierBase>())
            {
                if (Application.isPlaying)
                    DestroyImmediate(modifier);
                else
                    Undo.DestroyObjectImmediate(modifier);
            }
        }

        /// <summary>
        /// Draws only the copies made by this modifier. The other ones are drawn by the modifiers that make them.
        /// </summary>
        private void PreviewModifier()
        {
            List<(PrimitiveComponent Primitive, Matrix4x4 Matrix)> copies = new();
            foreach (PrimitiveComponent primitive in GetComponentsInChildren<PrimitiveComponent>())
            {
                List<Matrix4x4> places = GetPreviousPlaces(primitive.transform);
                int previousCount = places.Count;
                AddCopies(places, GetWorldChanges());

                foreach (Matrix4x4 place in places.Skip(previousCount))
                {
                    Matrix4x4 matrix = place * primitive.transform.localToWorldMatrix;
                    copies.Add((primitive, place.determinant < 0f ? matrix * MirrorModifier.GetShapeMirror(primitive.transform) : matrix));
                }
            }

            // Gizmos cover the ones drawn before them, even the closer ones, so the farthest go first.
            Vector3 cameraPosition = Camera.current != null ? Camera.current.transform.position : Vector3.zero;
            foreach ((PrimitiveComponent primitive, Matrix4x4 matrix) in copies.OrderByDescending(x => ((Vector3)x.Matrix.GetColumn(3) - cameraPosition).sqrMagnitude))
                DrawPreview(primitive, matrix);
        }

        /// <summary>
        /// Gets the places in which the block already is before this modifier, as changes in world space.
        /// </summary>
        private List<Matrix4x4> GetPreviousPlaces(Transform block)
        {
            List<Matrix4x4> places = new() { Matrix4x4.identity };
            for (Transform current = block; current != null; current = current.parent)
            {
                foreach (ModifierBase modifier in current.GetComponents<ModifierBase>())
                {
                    if (modifier == this)
                        return places;

                    if (modifier.enabled)
                        AddCopies(places, modifier.GetWorldChanges());
                }
            }

            return places;
        }

        private IEnumerable<Matrix4x4> GetWorldChanges()
        {
            Transform parent = transform.parent;
            return parent == null ? GetChanges() : GetChanges().Select(x => parent.localToWorldMatrix * x * parent.worldToLocalMatrix);
        }

        private static void AddCopies(List<Matrix4x4> places, IEnumerable<Matrix4x4> changes)
        {
            int previousCount = places.Count;
            foreach (Matrix4x4 change in changes)
            {
                for (int i = 0; i < previousCount; i++)
                    places.Add(change * places[i]);
            }
        }

        private static void DrawPreview(PrimitiveComponent primitive, Matrix4x4 matrix)
        {
            Gizmos.color = primitive.Color;
            Gizmos.matrix = matrix;
            Gizmos.DrawMesh(primitive._filter.sharedMesh);

            // These shapes can't be seen from behind, so the outline shows where they are.
            if (primitive.tag is nameof(PrimitiveToyType.Quad) or nameof(PrimitiveToyType.Plane) or nameof(PrimitiveToyType.Triangle) or nameof(PrimitiveToyType.Triangle90))
                Gizmos.DrawWireMesh(primitive._filter.sharedMesh);
        }
    }
}