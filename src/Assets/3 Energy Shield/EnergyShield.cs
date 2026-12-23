using UnityEngine;
using UnityEngine.InputSystem;

// エネルギーシールド: 弾を飛ばし、当たった場所を波紋用のシェーダーに送る
public class EnergyShield : MonoBehaviour
{
    [Header("波紋")]
    [SerializeField] CustomRenderTexture texRipple = default!; // 波の高さを計算するテクスチャ
    [SerializeField] Material matRipple = default!;            // 上のテクスチャを更新するマテリアル
    [SerializeField] float stepsPerSecond = 120f;              // 1秒あたりの計算回数(フレームレートに依存させない)
    [SerializeField] float hitStrength = 1f;

    [Header("弾")]
    [SerializeField] Transform[] bolts = default!;
    [SerializeField] float boltTime = 0.25f;                   // 発射から着弾までの秒数
    [SerializeField] float fireInterval = 0.2f;                // ドラッグ中の連射間隔

    [Header("自動で攻撃(キャプチャ用)")]
    [SerializeField] bool autoFire = true;
    [SerializeField] float autoInterval = 0.8f;
    [SerializeField] float autoResumeDelay = 3f;               // 操作をやめてから自動攻撃に戻るまで

    [Header("守られているもの")]
    [SerializeField] Transform core = default!;
    [SerializeField] float coreSpeed = 40f;

    static readonly int PositionId = Shader.PropertyToID("_Position");
    static readonly int StrengthId = Shader.PropertyToID("_Strength");

    const int MaxStepsPerFrame = 8;

    Vector3[] from, to;
    float[] age;
    int nextBolt;
    float stepTimer, fireTimer, autoTimer;
    bool hitPending;
    Vector2 hitUV;

    void Start()
    {
        from = new Vector3[bolts.Length];
        to = new Vector3[bolts.Length];
        age = new float[bolts.Length];
        foreach (var b in bolts) b.gameObject.SetActive(false);
        matRipple.SetFloat(StrengthId, 0f);
        texRipple.Initialize();
    }

    void OnDisable()
    {
        matRipple.SetFloat(StrengthId, 0f);
    }

    void Update()
    {
        if (core) core.Rotate(0f, coreSpeed * Time.deltaTime, 0f, Space.World);
        FireByPointer();
        FireAutomatically();
        MoveBolts();
        UpdateRipple();
    }

    // クリック(ドラッグ)した場所へ撃つ
    void FireByPointer()
    {
        fireTimer -= Time.deltaTime;
        var pointer = Pointer.current;
        var cam = Camera.main;
        if (pointer == null || cam == null || !pointer.press.isPressed) return;

        autoTimer = -autoResumeDelay;
        if (fireTimer > 0f) return;
        var ray = cam.ScreenPointToRay(pointer.position.ReadValue());
        if (Physics.Raycast(ray, out var hit) && hit.transform == transform)
        {
            fireTimer = fireInterval;
            Fire(hit.point);
        }
    }

    void FireAutomatically()
    {
        if (!autoFire) return;
        autoTimer += Time.deltaTime;
        if (autoTimer < autoInterval) return;
        autoTimer = 0f;
        // カメラ側(-z)の、見えやすい範囲をランダムに狙う
        var p = Random.insideUnitCircle * 0.75f;
        p.y = Mathf.Abs(p.y) * 1.1f - 0.2f;
        var dir = new Vector3(p.x, p.y, -Mathf.Sqrt(Mathf.Max(0f, 1f - p.sqrMagnitude)));
        Fire(transform.TransformPoint(dir.normalized * 0.5f));
    }

    void Fire(Vector3 target)
    {
        int i = nextBolt;
        nextBolt = (nextBolt + 1) % bolts.Length;
        if (bolts[i].gameObject.activeSelf) Hit(to[i]); // 使い回す前に着弾させる

        to[i] = target;
        var normal = (target - transform.position).normalized;
        from[i] = target + (normal + Random.insideUnitSphere * 0.4f + Vector3.up * 0.2f).normalized * 7f;
        age[i] = 0f;
        bolts[i].SetPositionAndRotation(from[i], Quaternion.FromToRotation(Vector3.up, to[i] - from[i]));
        bolts[i].gameObject.SetActive(true);
    }

    void MoveBolts()
    {
        for (int i = 0; i < bolts.Length; i++)
        {
            if (!bolts[i].gameObject.activeSelf) continue;
            age[i] += Time.deltaTime / boltTime;
            bolts[i].position = Vector3.Lerp(from[i], to[i], age[i]);
            if (age[i] < 1f) continue;
            bolts[i].gameObject.SetActive(false);
            Hit(to[i]);
        }
    }

    void Hit(Vector3 worldPoint)
    {
        hitUV = DirectionToUV(transform.InverseTransformPoint(worldPoint));
        hitPending = true;
    }

    // 球面の向き -> 波紋テクスチャの座標。Shield Shader Graph の「球面を平面に広げる」と同じ計算
    static Vector2 DirectionToUV(Vector3 p)
    {
        p.Normalize();
        float angle = Mathf.Acos(Mathf.Clamp(-p.z, -1f, 1f)); // 正面(-z)からの角度
        return new Vector2(p.x, p.y).normalized * (angle / (2f * Mathf.PI)) + new Vector2(0.5f, 0.5f);
    }

    // 波の計算を一定の速さで進める
    void UpdateRipple()
    {
        stepTimer += Time.deltaTime * stepsPerSecond;
        int steps = Mathf.Min((int)stepTimer, MaxStepsPerFrame);
        if (steps == 0) return;
        stepTimer = Mathf.Min(stepTimer - steps, 1f); // 処理落ちしたぶんは捨てる

        // 同じフレームの計算には同じ値が使われるので、回数で割って強さをそろえる
        matRipple.SetFloat(StrengthId, hitPending ? hitStrength / steps : 0f);
        if (hitPending) matRipple.SetVector(PositionId, hitUV);
        hitPending = false;
        texRipple.Update(steps);
    }
}
