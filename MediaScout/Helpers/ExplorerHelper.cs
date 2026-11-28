using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Centralizes "Open In Explorer" behaviour so every caller opens the actual
    /// referenced folder (rather than its parent) and fails safely, with a
    /// meaningful message, if the target no longer exists on disk.
    /// </summary>
    public static class ExplorerHelper
    {
        public static void OpenFolder(string folderPath)
        {
            if (String.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                AppMessageBox.Show(String.Format("Folder doesn't exist:\n\n{0}", folderPath), MessageCaptions.Error, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            StartExplorer(String.Format("\"{0}\"", folderPath), folderPath);
        }

        public static void OpenFolderAndSelectFile(string filePath)
        {
            if (String.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                AppMessageBox.Show(String.Format("File doesn't exist:\n\n{0}", filePath), MessageCaptions.Error, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            StartExplorer(String.Format("/select,\"{0}\"", filePath), filePath);
        }

        private static void StartExplorer(string arguments, string targetPath)
        {
            try
            {
                Process.Start("explorer.exe", arguments);
            }
            catch (Exception exception)
            {
                AppMessageBox.Show(String.Format("Could not open Explorer for:\n\n{0}\n\n{1}", targetPath, exception.Message), MessageCaptions.Error, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
