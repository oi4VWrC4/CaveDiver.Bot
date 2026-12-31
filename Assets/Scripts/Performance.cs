using UnityEngine;
using UnityEngine.Rendering.Universal;

//Settings that keep the game playable on slow computers.
public static class Performance
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Prepare()
    {
        //After a slow frame Unity catches up on physics, which takes time as well and makes the next frame slow too.
        //With this the game gets a bit slower for a moment instead of getting stuck like that.
        Time.maximumDeltaTime = 0.1f;

        //HDR needs an extra copy of the whole screen every frame. Nothing in the game uses it, there is no bloom.
        if (Application.platform == RuntimePlatform.WebGLPlayer && UniversalRenderPipeline.asset != null)
        {
            UniversalRenderPipeline.asset.supportsHDR = false;
        }
    }
}
