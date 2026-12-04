using System.Collections;
using UnityEngine;
using Teal;
using Newtonsoft.Json;

/*
 * workaround to resolve bugged votes at round end: force next map after a timeout.
 * author: @noerw
 * script version: 0.1
 * target game version: 0.8.66
 */

[DisallowMultipleComponent]
public class VoteFix : MonoBehaviour {
    [JsonProperty("ForceNextAfterRoundEnd")] public float timeout = 20.0f;
    IEnumerator coroutine;

    private void Awake () {
        Eventor.AddListener(Events.Match_Ended, OnEnd);
    }

    private void OnDestroy () {
        if (coroutine != null) StopCoroutine(coroutine);
        Eventor.RemoveListener(Events.Match_Ended, OnEnd);
    }

    void OnEnd (IGameEvent ev) {
        coroutine = NextRoundAfterTimeout(timeout);
        StartCoroutine(coroutine);
    }

    IEnumerator NextRoundAfterTimeout(float secs) {
        yield return new WaitForSeconds(secs);
        GamesCycle.instance.Master_LoadNext();
    }
}
