using UnityEngine;

/// <summary>
/// GameObject benchmark entry point. Assign a Cube Prefab on an empty GameObject.
/// Do not enable this and ECSMovementBenchmarkAuthoring in the same scene.
/// </summary>
public sealed class GameObjectMovementBenchmark : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField] private GameObject cubePrefab;
    [SerializeField, Min(1)] private int objectCount = 10_000;
    [SerializeField, Min(0.1f)] private float spacing = 1.2f;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 2f;
    [SerializeField, Min(0.1f)] private float travelDistance = 5f;

    private void Start()
    {
        if (cubePrefab == null)
        {
            Debug.LogError("GameObject benchmark requires a Cube Prefab.", this);
            enabled = false;
            return;
        }

        int columns = Mathf.CeilToInt(Mathf.Sqrt(objectCount));
        float halfWidth = (columns - 1) * spacing * 0.5f;

        for (int index = 0; index < objectCount; index++)
        {
            int row = index / columns;
            int column = index % columns;
            Vector3 position = new Vector3(column * spacing - halfWidth, 0f, row * spacing - halfWidth);

            GameObject cube = Instantiate(cubePrefab, position, Quaternion.identity, transform);
            var mover = cube.AddComponent<GameObjectBenchmarkMover>();
            mover.Initialize(moveSpeed, travelDistance, (index & 1) == 0 ? 1f : -1f);
        }
    }
}

/// <summary>
/// Each GameObject runs one Update, which is what this benchmark compares with ECS batching.
/// </summary>
public sealed class GameObjectBenchmarkMover : MonoBehaviour
{
    private float speed;
    private float distance;
    private float direction;
    private float startX;

    public void Initialize(float moveSpeed, float travelDistance, float initialDirection)
    {
        speed = moveSpeed;
        distance = travelDistance;
        direction = initialDirection;
        startX = transform.position.x;
    }

    private void Update()
    {
        Vector3 position = transform.position;
        position.x += direction * speed * Time.deltaTime;

        if (Mathf.Abs(position.x - startX) >= distance)
        {
            position.x = startX + Mathf.Sign(position.x - startX) * distance;
            direction = -direction;
        }

        transform.position = position;
    }
}
