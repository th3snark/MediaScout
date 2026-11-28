using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Enums;
using MediaScout.MetadataService.OpenSubtitles;
using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.Messages;

namespace MediaScout.Helpers
{
    // Mirrors ImageDownloadHelper's fetch-bytes-and-write-sidecar shape, adapted for subtitle files.
    public class SubtitleDownloadHelper
    {
        private readonly IOpenSubtitlesMetadataService _openSubtitlesService;
        private readonly IMessenger _messenger;

        public SubtitleDownloadHelper(IOpenSubtitlesMetadataService openSubtitlesService, IMessenger messenger)
        {
            _openSubtitlesService = openSubtitlesService;
            _messenger = messenger;
        }

        // Returns false without downloading when targetFile already exists - re-downloading would
        // both waste OpenSubtitles' hard-quota-limited daily download allowance and silently overwrite
        // whatever is already there, which might be the user's own hand-placed subtitle. Returns true
        // once the file has been written.
        public async Task<bool> DownloadToFileAsync(string downloadLink, string targetFile, CancellationToken cancellationToken = default)
        {
            if (File.Exists(targetFile))
            {
                return false;
            }

            byte[] bytes = await _openSubtitlesService.DownloadSubtitleContentAsync(downloadLink, cancellationToken);

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
                await File.WriteAllBytesAsync(targetFile, bytes);
            }
            catch (Exception ex)
            {
                if (File.Exists(targetFile))
                {
                    File.Delete(targetFile);
                }
                throw new Exception(ex.Message, ex);
            }

            _messenger.Send(new SubtitleFileChangedMessage(targetFile));
            return true;
        }

        // Given a specific chosen search result (already picked, whether by SelectBestMatch's ranking
        // or by a user manually choosing one in SubtitleSelectionDialog), resolves its sidecar path and
        // downloads it. Shared by MovieScout/TVScout's automatic path and the manual "Change
        // Subtitle..." command so both stay in sync on filename/reservation/logging behavior.
        public async Task<bool> DownloadCandidateAsync(
           Subtitle candidate,
           string languageCode,
           SubtitleVariant variant,
           string baseName,
           string sidecarDirectory,
           string ownerVideoFullPath,
           string[] allowedSubtitleExtensions,
           SubtitleStorageLocation storageLocation,
           string? customSubtitleFolder,
           Action<string, MediaScoutMessage.MessageType> log,
           CancellationToken cancellationToken = default)
        {
            string extension = SubtitleSidecarHelper.ResolveDownloadExtension(candidate.Attributes!.Files![0].FileName, allowedSubtitleExtensions);
            string fileName = SubtitleSidecarHelper.BuildFileName(baseName, languageCode, variant, extension);
            string targetPath = Path.Combine(sidecarDirectory, fileName);

            log(String.Format("Downloading Subtitle as {0}", fileName), MediaScoutMessage.MessageType.Task);

            if (SubtitleSidecarHelper.IsUsingCustomFolder(storageLocation, customSubtitleFolder) &&
                !CustomSubtitleFolderIndex.TryReserve(sidecarDirectory, fileName, ownerVideoFullPath, out _))
            {
                log("Skipped - already belongs to a different title in the custom subtitle folder", MediaScoutMessage.MessageType.TaskWarning);
                return false;
            }

            try
            {
                SubtitleDownloadResponse download = await _openSubtitlesService.DownloadSubtitleAsync(candidate.Attributes.Files[0].FileId, cancellationToken);
                if (string.IsNullOrEmpty(download.Link))
                {
                    log(String.Format("No download link returned ({0})", download.Message), MediaScoutMessage.MessageType.TaskWarning);
                    return false;
                }

                bool downloaded = await DownloadToFileAsync(download.Link, targetPath, cancellationToken);
                log(downloaded ? "Done" : "Already exists, skipping", MediaScoutMessage.MessageType.TaskResult);
                return downloaded;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                log(ex.Message, MediaScoutMessage.MessageType.TaskWarning);
                return false;
            }
        }
    }
}
