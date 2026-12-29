using Nindoryu.Presentation.Bootstrap;
using Nindoryu.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nindoryu.Presentation.Greybox
{
    /// <summary>
    /// 零配置自动启动引导：在团结引擎 / Unity 中打开任意普通场景直接点击 Play 即可自动拉起和风暗墨朱金 UGUI 主界面。
    /// 若场景中已手动挂载 GameBootstrap，或正在运行 PlayMode 自动化测试场景（InitTestScene*），则跳过。
    /// </summary>
    public static class GreyboxAutoBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureAppShellExists()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(activeScene.name) && activeScene.name.StartsWith("InitTestScene"))
            {
                return;
            }

            if (Object.FindObjectOfType<GameBootstrap>() != null)
            {
                return;
            }

            GameObject host = new GameObject("[NindoryuAppRoot]");
            host.AddComponent<NindoryuWafuShell>();
        }
    }
}
