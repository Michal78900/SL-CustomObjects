namespace DONT_TOUCH.Scripts.Modifiers
{
    using System.Collections.Generic;
    using System.Linq;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;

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
        internal void ApplyAll(bool canUndo)
        {
            foreach (ModifierBase modifier in GetComponentsInChildren<ModifierBase>(true))
            {
                // Null means that it was already applied together with another one.
                if (modifier != null && modifier.transform != transform)
                    modifier.ApplyAll(canUndo);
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

                if (canUndo)
                    Undo.RegisterCreatedObjectUndo(copy, "Apply modifiers");
            }

            foreach (ModifierBase modifier in GetComponents<ModifierBase>())
            {
                if (canUndo)
                    Undo.DestroyObjectImmediate(modifier);
                else
                    DestroyImmediate(modifier);
            }
        }

        /// <summary>
        /// Draws only the copies made by this modifier. The other ones are drawn by the modifiers that make them.
        /// </summary>
        private void PreviewModifier()
        {
            List<(MeshFilter Filter, Matrix4x4 Matrix)> copies = new();
            foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>())
            {
                // Models of doors, lockers and other blocks are children of their block.
                SchematicBlock block = filter.GetComponentInParent<SchematicBlock>();
                if (block == null || filter.sharedMesh == null || !IsVisible(filter, block))
                    continue;

                Transform source = MirrorModifier.HasModel(block.transform) ? block.transform : filter.transform;
                List<Matrix4x4> places = GetPreviousPlaces(source);
                int previousCount = places.Count;
                AddCopies(places, GetWorldChanges());

                Matrix4x4 model = filter.transform == source ? Matrix4x4.identity : source.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (Matrix4x4 place in places.Skip(previousCount))
                {
                    Matrix4x4 mirror = place.determinant < 0f ? MirrorModifier.GetShapeMirror(source) : Matrix4x4.identity;
                    copies.Add((filter, place * source.localToWorldMatrix * mirror * model));
                }
            }

            // Gizmos cover everything drawn before them, even if it's closer. Unity draws them later, so this hides the parts that are behind other copies.
            if (DepthMaterial.SetPass(0))
            {
                foreach ((MeshFilter filter, Matrix4x4 matrix) in copies.Where(x => GetColor(x.Filter).a >= 1f))
                    Graphics.DrawMeshNow(filter.sharedMesh, matrix);
            }

            // Transparent copies don't hide anything, so the farthest go first.
            Vector3 cameraPosition = Camera.current != null ? Camera.current.transform.position : Vector3.zero;
            foreach ((MeshFilter filter, Matrix4x4 matrix) in copies.OrderByDescending(x => (x.Matrix.MultiplyPoint3x4(x.Filter.sharedMesh.bounds.center) - cameraPosition).sqrMagnitude))
                DrawPreview(filter, matrix);
        }

        // Primitives that are invisible in game are still shown in the preview.
        private static bool IsVisible(MeshFilter filter, SchematicBlock block) =>
            block is PrimitiveComponent || (filter.TryGetComponent(out MeshRenderer renderer) && renderer.enabled);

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

        private static void DrawPreview(MeshFilter filter, Matrix4x4 matrix)
        {
            Gizmos.color = GetColor(filter);
            Gizmos.matrix = matrix;
            Gizmos.DrawMesh(filter.sharedMesh);

            // These shapes can't be seen from behind, so the outline shows where they are.
            if (filter.tag is nameof(PrimitiveToyType.Quad) or nameof(PrimitiveToyType.Plane) or nameof(PrimitiveToyType.Triangle) or nameof(PrimitiveToyType.Triangle90))
                Gizmos.DrawWireMesh(filter.sharedMesh);
        }

        // Writes only depth, without any color. The depth is slightly farther, so the copies don't hide themselves.
        private static Material DepthMaterial
        {
            get
            {
                if (_depthMaterial != null)
                    return _depthMaterial;

                _depthMaterial = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                _depthMaterial.SetInt("_SrcBlend", (int)BlendMode.Zero);
                _depthMaterial.SetInt("_DstBlend", (int)BlendMode.One);
                _depthMaterial.SetInt("_Cull", (int)CullMode.Back);
                _depthMaterial.SetInt("_ZWrite", 1);
                _depthMaterial.SetFloat("_ZBias", 1f);

                return _depthMaterial;
            }
        }

        private static Color GetColor(MeshFilter filter)
        {
            if (filter.TryGetComponent(out PrimitiveComponent primitive))
                return primitive.Color;

            Material material = filter.GetComponent<MeshRenderer>().sharedMaterial;
            return material != null && material.HasProperty("_Color") ? material.color : Color.white;
        }

        private static Material _depthMaterial;
    }
}