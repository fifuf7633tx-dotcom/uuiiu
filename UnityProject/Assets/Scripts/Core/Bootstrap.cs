using System;
using UnityEngine;
using WormArena.Network;
using WormArena.UI;

namespace WormArena.Core
{
    /// <summary>Entry point. Runs after the (empty) boot scene loads: starts the dedicated server (UNITY_SERVER build or -server arg) or the client UI.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            bool server =
#if UNITY_SERVER
                true;
#else
                Array.IndexOf(Environment.GetCommandLineArgs(), "-server") >= 0;
#endif
            if (server)
            {
                var go = new GameObject("ServerHost"); UnityEngine.Object.DontDestroyOnLoad(go); go.AddComponent<ServerHost>().Begin();
                return;
            }
            if (Camera.main == null)
            {
                var c = new GameObject("Main Camera") { tag = "MainCamera" }; UnityEngine.Object.DontDestroyOnLoad(c);
                var cam = c.AddComponent<Camera>(); cam.orthographic = true; cam.backgroundColor = new Color(.05f, .06f, .13f); cam.clearFlags = CameraClearFlags.SolidColor; c.AddComponent<AudioListener>();
            }
            GameApp.Boot();
        }
    }
}
