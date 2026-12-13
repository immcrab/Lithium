using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lithium.Game
{
    internal enum Support
    {
        Tested,
        Untested,
        Unsupported
    }

    internal static class Compatibility
    {
        private static readonly string[] TestedGameVersions = { "1.1.153" };
        private const string TestedUnity = "6000.2.";

        public static Support Level { get; private set; }
        public static string Message { get; private set; }

        public static void Check()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Set(Support.Unsupported, $"Lithium only supports the Windows version, not {Application.platform}.");
            }
            else if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                Set(Support.Unsupported, "The game is no longer using the render pipeline Lithium was built for.");
            }
            else if (!Application.unityVersion.StartsWith(TestedUnity))
            {
                Set(Support.Unsupported, $"The game moved to Unity {Application.unityVersion}. Lithium needs an update first.");
            }
            else if (System.Array.IndexOf(TestedGameVersions, Application.version) < 0)
            {
                Set(Support.Untested, $"Gorilla Tag {Application.version} has not been tested with Lithium.");
            }
            else
            {
                Set(Support.Tested, $"Tested with Gorilla Tag {Application.version}.");
            }
        }

        private static void Set(Support level, string message)
        {
            Level = level;
            Message = message;
        }
    }
}
