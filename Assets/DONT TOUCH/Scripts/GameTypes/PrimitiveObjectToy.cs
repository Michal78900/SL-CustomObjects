using UnityEngine;

namespace AdminToys
{
    /// <summary>
    /// Animations in schematics change the color of this component, because the game doesn't have PrimitiveComponent.
    /// The names of the assembly, namespace, class and field must be the same as in the game. Don't add this component to objects.
    /// </summary>
    [AddComponentMenu("")]
    public class PrimitiveObjectToy : MonoBehaviour
    {
        public Color MaterialColor;
    }
}
