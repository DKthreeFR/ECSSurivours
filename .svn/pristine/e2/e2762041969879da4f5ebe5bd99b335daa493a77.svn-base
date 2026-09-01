using UnityEngine;
using UnityEngine.AI;

public class NavMeshAgentTest : MonoBehaviour
{
    [SerializeField]
    private Transform target;

    private NavMeshAgent agent;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();

        if (target == null)
        {
            Debug.LogWarning("[NavTest] Target is not assigned.");
            return;
        }

        // 让测试角色前往目标点。
        agent.SetDestination(target.position);
    }

    private void Update()
    {
        if (target == null)
        {
            return;
        }

        // 目标移动时，让导航代理重新计算路径。
        agent.SetDestination(target.position);
    }
}