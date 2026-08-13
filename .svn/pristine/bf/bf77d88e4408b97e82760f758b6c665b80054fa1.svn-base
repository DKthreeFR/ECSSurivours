using UnityEngine;

public class TestCreateCubeFrame : MonoBehaviour
{
    public GameObject CubePrefab;
    
    // [新增] 指定移动的终点
    [Tooltip("所有生成的方块都会飞向这里")]
    public Transform TargetPoint;

    // 配置参数
    public float spawnDepth = 10f;      // 生成时距离摄像机的深度
    public float moveSpeed = 5.0f;      // 方块飞行的速度

    private Camera mainCam;
    public int currentCubeCount = 0;

    void Start()
    {
        mainCam = Camera.main;
        
        if (CubePrefab == null || TargetPoint == null)
        {
            Debug.LogError("请确保在 Inspector 中拖入了 CubePrefab 和 TargetPoint！");
            enabled = false;
        }
    }

    void Update()
    {
        // --- 1. 生成逻辑 ---
        
        // 计算屏幕四个角在世界坐标的位置
        Vector3 bottomLeft = mainCam.ViewportToWorldPoint(new Vector3(0, 0, spawnDepth));
        Vector3 topRight = mainCam.ViewportToWorldPoint(new Vector3(1, 1, spawnDepth));

        // 在范围内随机生成位置
        float randomX = Random.Range(bottomLeft.x, topRight.x);
        float randomY = Random.Range(bottomLeft.y, topRight.y);
        Vector3 spawnPos = new Vector3(randomX, randomY, bottomLeft.z);

        // 实例化物体
        GameObject newCube = Instantiate(CubePrefab, spawnPos, Quaternion.identity);

        // --- 2. 移动逻辑 ---
        
        // 使用 Unity 的协程或简单的 Lambda 逻辑让物体动起来
        // 注意：这里为了演示方便，直接在生成时给它一个简单的移动指令
        // 实际开发中通常会给 Cube 挂一个单独的脚本，或者用协程
        
        StartCoroutine(MoveToTarget(newCube.transform));
        currentCubeCount++;
        Debug.Log($"currentCubeCount: {currentCubeCount}");
    }

    // 简单的移动协程
    System.Collections.IEnumerator MoveToTarget(Transform objTransform)
    {
        while (objTransform != null && TargetPoint != null)
        {
            // 计算朝向目标的方向
            Vector3 direction = (TargetPoint.position - objTransform.position).normalized;
            
            // 移动
            objTransform.Translate(direction * moveSpeed * Time.deltaTime, Space.World);

            // // 如果非常接近目标，就销毁它（防止内存爆炸）
            // if (Vector3.Distance(objTransform.position, TargetPoint.position) < 0.5f)
            // {
            //     Destroy(objTransform.gameObject);
            //     yield break; 
            // }

            // 等待下一帧
            yield return null;
        }
    }
}