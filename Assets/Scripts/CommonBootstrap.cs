using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectLSD
{
    // Compatibility entry point for opening the former LevelSelect scene in the Editor.
    public sealed class CommonBootstrap : MonoBehaviour
    {
        IEnumerator Start()
        {
            if (!SessionController.Instance)
                yield return SceneManager.LoadSceneAsync(SessionController.CommonPath, LoadSceneMode.Additive);
            yield return SceneManager.UnloadSceneAsync(gameObject.scene);
        }
    }
}
