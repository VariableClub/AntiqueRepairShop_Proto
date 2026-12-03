using UnityEngine;

namespace Dokkaebi
{
    // 조명을 받지 않는 재질(Unlit)의 밝기를 방 조명(LightingDirector.SceneLevel)에 맞춰 바꾼다 (12/3).
    //  - 할머니 메모: 글씨가 조명에 묻히지 않게 Unlit으로 두되, 기억 연출·힌트 스포트라이트·암전 때는 함께 어두워지게 한다
    //  - 재질을 바꾸지 않고 MaterialPropertyBlock으로 _BaseColor만 바꾼다
    [RequireComponent(typeof(Renderer))]
    public class LightFollowTint : MonoBehaviour
    {
        [Tooltip("방이 평소 밝기일 때의 색 (흰색 = 텍스처 색 그대로)")]
        public Color baseTint = Color.white;
        [Tooltip("방이 가장 어두울 때도 남기는 밝기 비율")]
        [Range(0f, 1f)] public float minLevel = 0.06f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        Renderer rend;
        MaterialPropertyBlock block;
        LightingDirector lighting;
        float last = -1f;

        void Awake()
        {
            rend = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (lighting == null) lighting = FindFirstObjectByType<LightingDirector>();
            float level = lighting != null ? Mathf.Max(minLevel, Mathf.Min(1f, lighting.SceneLevel)) : 1f;
            if (Mathf.Abs(level - last) < 0.002f) return;
            last = level;
            var c = baseTint * level;
            c.a = 1f;
            rend.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            rend.SetPropertyBlock(block);
        }
    }
}
