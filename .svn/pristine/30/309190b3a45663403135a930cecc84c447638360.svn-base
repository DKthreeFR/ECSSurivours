using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HotUpdateHelloWorld : MonoBehaviour
{
    // Start is called before the first frame update
    async void Start()
    {
         // 创建一个基础的 Cube 并返回它的 GameObject
        GameObject obj = await YooAssetManager.LoadAssetAsync<GameObject>("Prefab","Cube1");
        GameObject myCube = Instantiate(obj);
        
        // 设置它在场景中的位置
        myCube.transform.position = new Vector3(0, 1, 0);

        Debug.Log($"创建一个基础的 Sphere 并返回它的 GameObject:{myCube.name}");


    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
