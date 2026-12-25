using UnityEngine;
using UnityEngine.Rendering;

namespace YARG.Gameplay.Visuals
{
    /// <summary>
    /// A soft spot on the track below a raised cymbal, that shows where the cymbal is.
    /// </summary>
    public static class KitShadow
    {
        // Just above the track, to prevent flickering
        private const float HEIGHT = 0.004f;

        private static readonly int _color = Shader.PropertyToID("_Color");

        private static Mesh _mesh;
        private static Material _material;
        private static MaterialPropertyBlock _properties;

        public static MeshRenderer Create(Transform parent)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh
                {
                    name = "Kit Shadow",
                    vertices = new Vector3[] { new(-0.5f, 0f, -0.5f), new(-0.5f, 0f, 0.5f), new(0.5f, 0f, 0.5f), new(0.5f, 0f, -0.5f) },
                    uv = new Vector2[] { new(0f, 0f), new(0f, 1f), new(1f, 1f), new(1f, 0f) },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 }
                };
                _mesh.RecalculateBounds();
            }

            if (_material == null)
            {
                _material = new Material(Shader.Find("KitShadow"));
            }

            var shadow = new GameObject("Kit Shadow") { layer = LayerMask.NameToLayer("Notes") };
            shadow.transform.SetParent(parent, false);
            shadow.AddComponent<MeshFilter>().sharedMesh = _mesh;

            var renderer = shadow.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>
        /// Places the shadow on the track, whatever the scale of its parent is.
        /// </summary>
        /// <param name="height">How far the parent is above the track.</param>
        public static void Place(MeshRenderer shadow, float height, float width)
        {
            var parentScale = shadow.transform.parent.localScale;
            shadow.transform.localPosition = new Vector3(0f, (HEIGHT - height) / parentScale.y, 0f);
            shadow.transform.localScale = new Vector3(width / parentScale.x, 1f, width * 0.6f / parentScale.z);
        }

        public static void SetColor(MeshRenderer shadow, Color color)
        {
            _properties ??= new MaterialPropertyBlock();
            _properties.SetColor(_color, new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.5f, 0.6f));
            shadow.SetPropertyBlock(_properties);
        }
    }
}
