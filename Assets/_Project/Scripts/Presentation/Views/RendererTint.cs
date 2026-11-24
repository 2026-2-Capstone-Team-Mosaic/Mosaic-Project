using UnityEngine;

namespace Mosaic.Presentation
{
    /// <summary>
    /// 렌더러 색 바꾸기 도우미. renderer.material.color 를 쓰면 물건마다 머티리얼 복사본이 생겨서
    /// (메모리·배칭 손해) MaterialPropertyBlock으로 색만 덮어쓴다.
    /// URP Lit/Unlit은 "_BaseColor", 옛 셰이더는 "_Color"라서 둘 다 넣는다.
    /// </summary>
    /// <remarks>
    /// MaterialPropertyBlock = "이 렌더러에만 적용할 셰이더 값 덮어쓰기". 머티리얼 원본은 그대로 공유된다.
    /// static 블록 하나를 돌려 쓰는 이유: 매번 new 하면 가비지가 생긴다. Get → Set → 다시 넣기 순서라 공유해도 안전.
    /// </remarks>
    public static class RendererTint
    {
        // 셰이더 속성 이름을 매번 문자열로 찾지 않게 숫자 Id로 미리 바꿔 둔다.
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock _block;

        public static void SetColor(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, color);
            _block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(_block);
        }
    }
}
