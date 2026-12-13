using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem; 
using UnityEngine.SceneManagement; 

public class GameManager : MonoBehaviour
{
    // 設定・参照
    [Header("シーン設定")]
    public string titleSceneName = "TitleScene"; 

    [Header("ゲームバランス設定")]
    public List<GameObject> targetObjects;  // 家具リスト
    public float memorizeTime = 15f;        // 記憶タイム
    public float restoreTime = 30f;         // 復元タイム
    public float allowDistance = 0.5f;      // 正解とみなす距離誤差
    
    [Header("オブジェクト参照")]
    public Player playerGrabber;            // プレイヤー
    public GameObject blackOutPanel;        // 暗転用パネル
    public TextMeshProUGUI timerText; 
    public TextMeshProUGUI infoText;  
    public TextMeshProUGUI resultText; 

    // 内部変数
    // 家具の「元の場所」を覚えておく辞書
    private Dictionary<GameObject, Vector3> originalPositions = new Dictionary<GameObject, Vector3>();
    // 今回「移動対象」に選ばれた家具のリスト
    private List<GameObject> movedObjects = new List<GameObject>();

    private float currentTimer;
    private bool isGameActive = false;
    private bool isRestorePhase = false; // false=記憶中, true=復元中
    private bool isResultPhase = false; 

    void Start()
    {
        // プレイヤーやUIの初期状態を設定
        if (playerGrabber) playerGrabber.enabled = false; 
        if (blackOutPanel) blackOutPanel.SetActive(false);
        if (resultText) resultText.text = ""; 
        isResultPhase = false; 
        movedObjects.Clear(); 

        // 家具の初期位置を記録する
        foreach (var obj in targetObjects)
        {
            if (obj != null)
            {
                originalPositions[obj] = obj.transform.position;
            }
        }

        // ゲーム開始
        currentTimer = memorizeTime;
        isGameActive = true;
        UpdateInfo("Remember!");
    }

    // 2. メインループ (Update)
    void Update()
    {
        // Rキーでリスタート
        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            return;
        }

        // リザルト画面
        if (!isGameActive)
        {
            if (isResultPhase)
            {
                // Enterキーでタイトルへ戻る
                if (Keyboard.current.enterKey.wasPressedThisFrame)
                {
                    SceneManager.LoadScene(titleSceneName);
                }
            }
            return;
        }

        //タイマー更新
        currentTimer -= Time.deltaTime;
        if (timerText) timerText.text = $"{currentTimer:F0}";

        if (!isRestorePhase)
        {
            // Enterでスキップ or 時間切れでシャッフル
            if (Keyboard.current.enterKey.wasPressedThisFrame) currentTimer = 0; 

            if (currentTimer <= 0)
            {
                StartCoroutine(TransitionToShuffle());
            }
        }
        else
        {
            // Enterで終了 or 時間切れで採点
            if (Keyboard.current.enterKey.wasPressedThisFrame) currentTimer = 0; 

            if (currentTimer <= 0)
            {
                FinishGame();
            }
        }
    }

    // 3. 暗転とフェーズ切り替え
    IEnumerator TransitionToShuffle()
    {
        isGameActive = false; 

        // 暗転開始
        if (blackOutPanel) blackOutPanel.SetActive(true);
        UpdateInfo("Swapping positions...");
        
        yield return new WaitForSeconds(2.0f);

        // 位置をシャッフル
        ShufflePositions();

        yield return new WaitForSeconds(1.0f);

        // 暗転解除
        if (blackOutPanel) blackOutPanel.SetActive(false);
        if (playerGrabber) playerGrabber.enabled = true; 
        
        currentTimer = restoreTime;
        isRestorePhase = true;
        isGameActive = true;
        
        UpdateInfo("Bring it back!");
    }

    // 4. シャッフル
    void ShufflePositions()
    {
        movedObjects.Clear(); 

        // ランダムに3つ選ぶ
        List<GameObject> candidates = new List<GameObject>(targetObjects);
        
        // リストをシャッフル
        for (int i = 0; i < candidates.Count; i++)
        {
            GameObject temp = candidates[i];
            int randomIndex = Random.Range(i, candidates.Count);
            candidates[i] = candidates[randomIndex];
            candidates[randomIndex] = temp;
        }

        // 先頭3つを取り出す
        int moveCount = Mathf.Min(3, candidates.Count);
        if (moveCount < 2) return; // 2つ以上ないと入れ替え不可

        List<GameObject> selectedObjects = new List<GameObject>();
        List<Vector3> startPositions = new List<Vector3>();

        for (int i = 0; i < moveCount; i++)
        {
            selectedObjects.Add(candidates[i]);
            startPositions.Add(candidates[i].transform.position);
        }

        // 選ばれた家具を「動かしたリスト」に登録
        movedObjects.AddRange(selectedObjects);

        // 場所を入れ替える (同じ場所になるのを防ぐ)
        List<Vector3> newPositions = new List<Vector3>(startPositions);

        bool isAllMoved = false;
        int safetyCount = 0;

        // 元の場所とは違う場所になるまで繰り返す
        while (!isAllMoved && safetyCount < 100)
        {
            safetyCount++;

            // 場所リストをシャッフル
            for (int i = 0; i < newPositions.Count; i++)
            {
                Vector3 temp = newPositions[i];
                int randomIndex = Random.Range(i, newPositions.Count);
                newPositions[i] = newPositions[randomIndex];
                newPositions[randomIndex] = temp;
            }

            // 元の場所と同じ家具がないか確認
            isAllMoved = true;
            for (int i = 0; i < moveCount; i++)
            {
                if (Vector3.Distance(startPositions[i], newPositions[i]) < 0.01f)
                {
                    isAllMoved = false; 
                    break;
                }
            }
        }

        // 決定した位置へ移動
        for (int i = 0; i < moveCount; i++)
        {
            GameObject obj = selectedObjects[i];
            Vector3 targetPos = newPositions[i];

            if (obj != null)
            {
                // 移動 & 向きをランダムに変更
                obj.transform.position = new Vector3(targetPos.x, obj.transform.position.y, targetPos.z);
                obj.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);

                // 物理演算を切って固定
                Rigidbody rb = obj.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true; 
                }
            }
        }

        // 選ばれなかった家具も固定する
        for (int i = moveCount; i < candidates.Count; i++)
        {
            GameObject objToLock = candidates[i];
            if (objToLock != null)
            {
                Rigidbody rb = objToLock.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true; 
                }
            }
        }
    }

    void FinishGame()
    {
        isGameActive = false;
        isResultPhase = true;

        if (playerGrabber) playerGrabber.enabled = false; 

        int score = 0;
        int total = movedObjects.Count; // 動いた家具の数だけチェック
        
        foreach (var obj in movedObjects)
        {
            if (obj == null) continue;

            // 距離を測る (XZ平面)
            Vector3 targetPos = obj.transform.position;
            Vector3 originalPos = originalPositions[obj];
            float distance = Vector2.Distance(new Vector2(targetPos.x, targetPos.z), new Vector2(originalPos.x, originalPos.z));

            // 色を変えるために全Rendererを取得
            Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
            
            // 判定
            bool isCorrect = (distance <= allowDistance);

            if (isCorrect)
            {
                score++;
                // 正解なら緑
                foreach (Renderer r in renderers) r.material.color = Color.green;
            }
            else
            {
                // 不正解なら赤
                foreach (Renderer r in renderers) r.material.color = Color.red;
            }
        }

        // UI表示更新
        if (timerText) timerText.text = "";
        if (infoText) infoText.text = "Press [Enter] to Title"; 

        if (resultText)
        {
            string grade = "";
            if (score == total) grade = "PERFECT!!";
            else if (score >= total / 2) grade = "GOOD";
            else grade = "BAD...";

            resultText.text = $"result\n{score} / {total}\n\nscore:\n{grade}";
        }
    }

    void UpdateInfo(string msg)
    {
        if (infoText) infoText.text = msg;
    }
}