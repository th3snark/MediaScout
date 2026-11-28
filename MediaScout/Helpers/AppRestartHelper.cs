using System;
using System.Diagnostics;
using System.Windows;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Relaunches the currently-installed MediaScout executable and shuts down this instance.
    /// Used after credentials are saved via the Settings dialog's Service Authentication tab or the
    /// first-run wizard's API Keys step: those values are only read once, at DI host-build time in
    /// SingleInstanceManager.Main, so a full restart is the only way for a newly-entered key to take
    /// effect. Not the same as UpdateHelper's Velopack UpdateManager, which relaunches as part of
    /// applying a downloaded update (needs a real pending VelopackAsset) rather than just restarting
    /// the app as-is.
    /// </summary>
    public static class AppRestartHelper
    {
        /// <summary>True once a restart has been started, so start-up code that is still running can stop instead of showing windows on a closing app.</summary>
        public static bool IsRestarting { get; private set; }

        public static void RestartNow()
        {
            IsRestarting = true;
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath))
            {
                Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
            }
            Application.Current.Shutdown();
        }
    }
}
