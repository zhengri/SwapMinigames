using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
public class SceneManager : MonoBehaviour
{
    public static SceneManager Instance { get; private set; }
    private static SceneManager instance;

    [SerializeField] public List<Scene> sceneList = new List<Scene>(2);
    private Scene playerJoin;
    private Scene boxCollection;
    private Scene miniGame2;
    private Scene miniGame3;
    private void Awake()
    {
        Instance = this;
        DontDestroyOnLoad(this);
    }


    void Start()
    {


    }

    void Update()
    {
        
    }

}
