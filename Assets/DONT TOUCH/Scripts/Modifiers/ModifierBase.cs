namespace DONT_TOUCH.Scripts.Modifiers
{
    using System.Collections.Generic;
    using System.Linq;
    using UnityEngine;

    /// <summary>
    /// Modifiers on one object work from top to bottom, and each one gets the result of the previous one. Modifiers of the children work before the ones of the parent.
    /// </summary>
    [ExecuteInEditMode]
    public abstract class ModifierBase : MonoBehaviour
    {
        [Tooltip("Applies this modifier, the ones above it and the ones on children.")]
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
        /// Gets the place of every copy made by this modifier, as a change in the space of the parent. The original isn't included.
        /// </summary>
        protected abstract IEnumerable<Matrix4x4> GetChanges();

        /// <summary>
        /// Applies all modifiers of this object and its children.
        /// </summary>
        internal void ApplyAll() => GetComponents<ModifierBase>().Last().ApplyModifier();

        private void ApplyModifier()
        {
            foreach (ModifierBase modifier in GetComponentsInChildren<ModifierBase>(true))
            {
                // Null means that it was already applied together with another one.
                if (modifier != null && modifier.transform != transform)
                    modifier.ApplyAll();
            }

            List<ModifierBase> applied = GetComponents<ModifierBase>().TakeWhile(x => x != this).Append(this).ToList();
            List<Matrix4x4> places = new() { Matrix4x4.identity };
            foreach (ModifierBase modifier in applied)
                AddCopies(places, modifier.GetChanges());

            foreach (Matrix4x4 place in places.Skip(1))
            {
                GameObject copy = Instantiate(gameObject, transform.parent);
                foreach (ModifierBase modifier in copy.GetComponents<ModifierBase>().Take(applied.Count))
                    DestroyImmediate(modifier);

                MirrorModifier.Move(copy.transform, place);
            }

            foreach (ModifierBase modifier in applied)
                DestroyImmediate(modifier);
        }

        /// <summary>
        /// Draws only the copies made by this modifier. The other ones are drawn by the modifiers that make them.
        /// </summary>
        private void PreviewModifier()
        {
            foreach (PrimitiveComponent primitive in GetComponentsInChildren<PrimitiveComponent>())
            {
                List<Matrix4x4> places = GetPreviousPlaces(primitive.transform);
                int previousCount = places.Count;
                AddCopies(places, GetWorldChanges());

                foreach (Matrix4x4 place in places.Skip(previousCount))
                    DrawPreview(primitive, place);
            }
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

        private static void DrawPreview(PrimitiveComponent primitive, Matrix4x4 place)
        {
            Matrix4x4 matrix = place * primitive.transform.localToWorldMatrix;
            if (place.determinant < 0f)
                matrix *= MirrorModifier.GetShapeMirror(primitive.transform);

            Gizmos.color = primitive.Color;
            Gizmos.matrix = matrix;
            Gizmos.DrawMesh(primitive._filter.sharedMesh);

            // These shapes can't be seen from behind, so the outline shows where they are.
            if (primitive.tag is nameof(PrimitiveToyType.Quad) or nameof(PrimitiveToyType.Plane) or nameof(PrimitiveToyType.Triangle) or nameof(PrimitiveToyType.Triangle90))
                Gizmos.DrawWireMesh(primitive._filter.sharedMesh);
        }
    }
}