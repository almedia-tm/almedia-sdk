#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace AlmediaSDK.Bridge
{
    // Hosts the editor mock's coroutines. Recreated on the next Run after the host destroys
    // or deactivates it.
    [AddComponentMenu("")]
    internal sealed class CoroutineRunner : MonoBehaviour
    {
        private static CoroutineRunner _instance;

        internal static Coroutine Run(IEnumerator routine)
        {
            if (_instance == null || !_instance.isActiveAndEnabled)
            {
                var go = new GameObject("AlmediaSDK CoroutineRunner") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<CoroutineRunner>();
            }
            return _instance.StartCoroutine(routine);
        }

        internal static void Stop(Coroutine coroutine)
        {
            if (_instance != null && coroutine != null)
                _instance.StopCoroutine(coroutine);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetOnDomainReload()
        {
            if (_instance != null)
            {
                _instance.StopAllCoroutines();
                Destroy(_instance.gameObject);
            }
            _instance = null;
        }
    }
}
#endif
