using UnityEngine;
using UnityEngine.SceneManagement;

// Позволяет открыть сцену арены в редакторе и сразу нажать Play.
public class ArenaBoot : MonoBehaviour
{
    public string arena;

    void Awake()
    {
        if (Main.I != null) return;
        Main.StartArena = arena;
        SceneManager.LoadScene("Main");
    }
}
