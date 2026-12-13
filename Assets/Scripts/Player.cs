using UnityEngine.InputSystem;
using UnityEngine;
using System.Collections;
using TMPro;

public class Player : MonoBehaviour
{
    // 設定・参照
    public Transform holdPoint;         // 家具を浮遊させる目標位置
    public float grabRange = 4.0f;      // 届く距離
    public LayerMask grabLayer;         // 掴めるオブジェクトのレイヤー

    // 視野角の設定
    public float viewAngle = 30f;       // 正面から何度まで許容するか

    public GameObject pickupUI;

    // 内部変数
    private GameObject heldObject;      // 今掴んでいる家具
    private Rigidbody heldRb;           // その家具の物理ボディ
    private GameObject currentTarget;   // 掴める候補の家具

    // プレイヤーと家具の向きのズレを保存する変数
    private float rotationOffset = 0f;
    void Update()
    {
        if (heldObject == null)
        {
            FindTarget();
        }

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (heldObject == null)
            {
                // 何も持ってなくて、目の前に候補があれば掴む
                if (currentTarget != null) Grab(currentTarget);
            }
            else
            {
                // 何か持っていれば離す
                Drop();
            }
        }

        if (heldObject != null)
        {
            MoveObjectToHoldPoint();
            if (pickupUI) pickupUI.SetActive(false);
        }
    }

    void FindTarget()
    {
        Transform camTrans = Camera.main.transform;
        
        // 周囲にある家具をリストアップ
        Collider[] colliders = Physics.OverlapSphere(transform.position, grabRange, grabLayer);

        GameObject bestCandidate = null;
        float minAngle = viewAngle; // 設定した視野角より外側は無視

        foreach (Collider col in colliders)
        {
            // 物理挙動がないものは無視
            if (col.GetComponent<Rigidbody>() == null) continue;

            // プレイヤーから見た家具の方向
            Vector3 directionToTarget = col.transform.position - camTrans.position;
            // 正面方向との角度差を計算
            float angle = Vector3.Angle(camTrans.forward, directionToTarget);
            
            if (angle < minAngle)
            {
                RaycastHit hit;
                float distCamToObj = Vector3.Distance(camTrans.position, col.transform.position);

                // 間に壁がないかチェック
                if (Physics.Raycast(camTrans.position, directionToTarget, out hit, distCamToObj + 1.0f))
                {
                    // 障害物がなく、直接見えているなら候補にする
                    if (hit.collider.gameObject == col.gameObject)
                    {
                        minAngle = angle; // より中心に近いものを優先
                        bestCandidate = col.gameObject;
                    }
                }
            }
        }

        // 結果を保存＆UI表示
        currentTarget = bestCandidate;
        if (pickupUI) pickupUI.SetActive(currentTarget != null);
    }

    // 掴む処理 (Grab)
    void Grab(GameObject target)
    {
        heldObject = target;
        heldRb = heldObject.GetComponent<Rigidbody>();

        if (heldRb)
        {
            // 物理挙動をONにする
            heldRb.isKinematic = false; 
            heldRb.useGravity = false; // 重力は切る
            
            // 回転をロック
            heldRb.constraints = RigidbodyConstraints.FreezeRotation;
            heldRb.linearDamping = 20f; // 空気抵抗を増やしてフラつきを抑える

            // 掴んだ瞬間の「家具の向き」と「プレイヤーの向き」の差を記録
            rotationOffset = heldObject.transform.eulerAngles.y - holdPoint.eulerAngles.y;
        }
    }

    // 離す処理
    void Drop()
    {
        if (heldRb)
        {
            // 重力を復活させて落下させる
            heldRb.isKinematic = false;
            heldRb.useGravity = true;
            
            // X軸とZ軸の回転だけを禁止
            // Y軸は自由にする
            heldRb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            heldRb.linearDamping = 0f;
            heldRb.linearVelocity = Vector3.zero;

            // 着地して静止するのを待つ
            StartCoroutine(FreezeAfterLanding(heldRb));
        }
        
        // 変数リセット
        heldObject = null;
        heldRb = null;
        currentTarget = null;
    }

    // 5. 着地後の固定処理
    IEnumerator FreezeAfterLanding(Rigidbody rb)
    {
        // 離した直後の0.5秒間は判定を待つ
        yield return new WaitForSeconds(0.5f);

        float timeElapsed = 0f;
        // 最大3秒間、静止するのを待つ
        while (timeElapsed < 3.0f)
        {
            // 待機中にプレイヤーが再キャッチしたら、この固定処理は中止
            if (rb == null || rb.useGravity == false) yield break;

            // 速度がほぼゼロになったら着地したとみなす
            if (rb.linearVelocity.magnitude < 0.01f && rb.angularVelocity.magnitude < 0.01f)
            {
                break;
            }

            timeElapsed += Time.deltaTime;
            yield return null;
        }

        if (rb != null && rb.useGravity == true)
        {
            rb.isKinematic = true;
            rb.useGravity = false;      
            rb.linearVelocity = Vector3.zero; 
        }
    }

    // 運搬中の移動処理
    void MoveObjectToHoldPoint()
    {
        if (heldRb)
        {
            // 位置の移動
            Vector3 direction = holdPoint.position - heldObject.transform.position;
            heldRb.linearVelocity = direction * 50f;

            // 向きの同期
            // プレイヤーの向き ＋ 掴んだ時のズレ ＝ 家具の目標角度
            float currentYAngle = holdPoint.eulerAngles.y + rotationOffset;
            Quaternion targetRotation = Quaternion.Euler(0, currentYAngle, 0);
            
            // 物理演算を壊さないようにMoveRotationで回転させる
            heldRb.MoveRotation(targetRotation);
        }
    }

    void OnDisable()
    {
        if (pickupUI) pickupUI.SetActive(false);
    }
}