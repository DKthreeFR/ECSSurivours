using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ChangeSceneToCheckUpdate : MonoBehaviour
{
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    async void Update()
    {
    if (Input.GetKeyDown(KeyCode.M))
    {
      await YooAssetManager.LoadSceneAsync("Scene","YooHybridSecondScene");
      // SceneManager.LoadScene("YooHybridSecondScene");
    }
    if (Input.GetKeyDown(KeyCode.N))
    {
      SceneManager.LoadScene("YooHyBridMainScene");
    }
        
    }
}
