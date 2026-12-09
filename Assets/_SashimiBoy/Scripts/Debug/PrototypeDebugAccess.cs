using UnityEngine;

namespace SashimiBoy
{
    /// <summary>
    /// Shared access policy for prototype diagnostics; serialized component types remain valid in every build.
    /// </summary>
    public static class PrototypeDebugAccess
    {
        public static bool IsAllowed => Allows(Application.isEditor, Debug.isDebugBuild);

        internal static bool Allows(bool isEditor, bool isDevelopmentBuild)
        {
            return isEditor || isDevelopmentBuild;
        }
    }
}
