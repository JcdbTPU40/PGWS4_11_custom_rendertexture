using UnityEngine;
using UnityEngine.EventSystems;

public class ColorMonoBehaviourScript : MonoBehaviour
{
    [SerializeField] CustomRenderTexture texField = default!;
    [SerializeField] CustomRenderTexture texColor = default!;
    [SerializeField] Material matField = default!; // シェーダーのマテリアル
    float intensity = 0.0f; // ドラッグ時以外に0を与えるためのメンバー

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        texField.Initialize();
        texColor.Initialize();
    }

    // Update is called once per frame
    void Update()
    {
        matField.SetFloat("_Intensity", intensity); // Updateで値(強さ)を送る
        intensity = 0.0f; // 送ったら0にして次のフレームでは0を送る
    }

    public void OnDrag(BaseEventData e)
    {
        RectTransform rt = transform as RectTransform;
        Vector2 lp;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, (e as PointerEventData).position, null, out lp))
        {
            Vector2 coord = lp / rt.rect.size + rt.pivot; // ローカル座標の取得
            matField.SetVector("_Position", new Vector4(coord.x, coord.y, 0, 0)); // カーソルのローカル座標を送る
            intensity = 0.001f; // 次の更新で確実に一回だけ値を設定する
        }
    }
}
