using UnityEngine;
using UnityEngine.UI;

namespace CityAdvisor.src.UI
{
    /// <summary>A vertical gradient on any image, nine-slice too: it colours the corners of the mesh by their height. No mask, no texture.</summary>
    internal sealed class Gradient : BaseMeshEffect
    {
        public Color Top = Color.white, Bottom = Color.white;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
            {
                return;
            }

            Rect rect = graphic.rectTransform.rect;
            UIVertex v = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.color = Color.Lerp(Bottom, Top, Mathf.InverseLerp(rect.yMin, rect.yMax, v.position.y));
                vh.SetUIVertex(v, i);
            }
        }
    }
}
