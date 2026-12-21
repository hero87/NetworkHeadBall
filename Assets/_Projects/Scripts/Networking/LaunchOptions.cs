using System;
using System.Globalization;

namespace HeadBall.Networking
{
    /// <summary>Command line shared by the client and the dedicated server.</summary>
    public static class LaunchOptions
    {
        public const string DefaultAddress = "127.0.0.1";
        public const ushort DefaultPort = 7770;

        private static readonly string[] Arguments = Environment.GetCommandLineArgs();

        public static bool Has(string name) => IndexOf(name) >= 0;

        public static string GetString(string name, string fallback)
        {
            int index = IndexOf(name);
            return index >= 0 && index + 1 < Arguments.Length ? Arguments[index + 1] : fallback;
        }

        public static ushort GetPort(ushort fallback)
            => ushort.TryParse(GetString("-port", null), out ushort port) && port > 0 ? port : fallback;

        public static float GetFloat(string name, float fallback)
            => float.TryParse(GetString(name, null), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;

        private static int IndexOf(string name)
        {
            for (int i = 0; i < Arguments.Length; i++)
                if (string.Equals(Arguments[i], name, StringComparison.OrdinalIgnoreCase))
                    return i;
            return -1;
        }
    }
}
