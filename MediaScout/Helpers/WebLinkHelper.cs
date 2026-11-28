using System;
using System.Diagnostics;
using System.Windows;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Centralizes opening a URL in the default browser. Process.Start(string)/
    /// ProcessStartInfo default UseShellExecute to false on .NET (unlike .NET Framework),
    /// so launching a bare URL throws Win32Exception unless UseShellExecute is set explicitly.
    /// Because UseShellExecute hands the string to the Windows shell, anything that is not a plain
    /// web address (a file path, a protocol handler) could launch a program, and some links come
    /// from metadata services; only http and https are ever opened.
    /// </summary>
    public static class WebLinkHelper
    {
        /// <summary>True for an absolute http or https address and nothing else.</summary>
        public static bool IsWebUrl(string? url) =>
            Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

        /// <summary>Tests set this to capture the address instead of launching a browser.</summary>
        public static Action<string>? Opener { get; set; }

        public static void OpenUrl(string url)
        {
            if (!IsWebUrl(url))
            {
                AppMessageBox.Show(String.Format("Only web addresses (http or https) can be opened:\n\n{0}", url), MessageCaptions.Error, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (Opener is not null)
            {
                Opener(url);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                AppMessageBox.Show(String.Format("Could not open:\n\n{0}\n\n{1}", url, exception.Message), MessageCaptions.Error, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
