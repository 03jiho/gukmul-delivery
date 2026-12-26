using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Gukmul
{
    /// <summary>느린 컴퓨터에서 3D 장면만 작게 그린다. 글자와 단추는 항상 원래 해상도다. 웹 페이지(index.html)가 부른다.</summary>
    public class RenderQuality : MonoBehaviour
    {
        public void SetScale(float scale) => UniversalRenderPipeline.asset.renderScale = Mathf.Clamp(scale, 0.3f, 1f);
    }
}
