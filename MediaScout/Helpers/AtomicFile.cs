using System;
using System.IO;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Writes a file by way of a temp file in the same folder and then moves it over the target, so a crash or
    /// power loss mid-write leaves the previous file intact instead of a truncated one.
    /// </summary>
    public static class AtomicFile
    {
        public static void WriteAllText(string path, string content) => Write(path, writer => writer.Write(content));

        public static void Write(string path, Action<TextWriter> write)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
            string tempPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

            try
            {
                using (StreamWriter writer = new(tempPath))
                {
                    write(writer);
                }

                File.Move(tempPath, path, overwrite: true);
            }
            catch
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Best-effort cleanup; the original failure is what matters.
                }

                throw;
            }
        }
    }
}
