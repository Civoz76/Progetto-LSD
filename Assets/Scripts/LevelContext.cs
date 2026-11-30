using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectLSD
{
    // Owns only this floor. World objects are authored in the scene, never constructed here.
    [DefaultExecutionOrder(-10000)]
    public sealed class LevelContext : MonoBehaviour
    {
        public PlayerController player;
        public Transform exit;
        public CameraShake cameraShake;
        [TextArea(3, 12)] public string introMessage;
        public Sprite introImage;
        [Min(1)] public float charactersPerSecond = 30;
        readonly List<GameObject> suspendedRoots = new List<GameObject>();

        void Awake()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root != gameObject && root.activeSelf)
                {
                    suspendedRoots.Add(root);
                    root.SetActive(false);
                }
        }

        IEnumerator Start()
        {
            if (SessionController.Instance && SessionController.Instance.Transitioning) yield break;
            if (!SessionController.Instance)
            {
                if (!Application.CanStreamedLevelBeLoaded(SessionController.CommonPath))
                {
                    Debug.LogError("Common scene is missing from Build Settings.", this);
                    yield break;
                }
                yield return SceneManager.LoadSceneAsync(SessionController.CommonPath, LoadSceneMode.Additive);
            }
            if (SessionController.Instance && !SessionController.Instance.Transitioning)
                SessionController.Instance.EnterAuthoredLevel(this);
        }

        public void Connect(SessionController session)
        {
            player.session = session;
            player.senseWheel = session.senseWheel;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var field in root.GetComponentsInChildren<SensoryField>(true)) field.session = session;
                foreach (var bolt in root.GetComponentsInChildren<Bolt>(true)) bolt.session = session;
                foreach (var creature in root.GetComponentsInChildren<CreatureController>(true)) creature.session = session;
            }
            if (cameraShake)
            {
                cameraShake.session = session;
                cameraShake.introPanel = session.levelIntro.GetComponent<RectTransform>();
            }
        }

        public void ActivateWorld()
        {
            foreach (var root in suspendedRoots) if (root) root.SetActive(true);
            suspendedRoots.Clear();
        }
    }
}
