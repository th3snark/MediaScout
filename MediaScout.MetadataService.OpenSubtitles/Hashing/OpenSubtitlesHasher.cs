using System;
using System.IO;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.OpenSubtitles.Hashing
{
    // The OpenSubtitles "moviehash" algorithm (https://trac.opensubtitles.org/projects/opensubtitles/wiki/HashSourceCodes):
    // file size plus a checksum of the first and last 64KB, read as little-endian 8-byte longs summed
    // with wraparound. Two files with identical bytes (i.e. the same rip) always produce the same
    // hash regardless of filename, which is what lets a search by this value guarantee a
    // frame-accurate subtitle match rather than just a same-title one.
    public static class OpenSubtitlesHasher
    {
        private const int ChunkSize = 65536;

        public static async Task<string> ComputeHashAsync(string filePath)
        {
            // bufferSize: 1 disables FileStream's own internal buffering, since AccumulateChunkAsync
            // already reads a whole chunk into its own buffer - buffering the same bytes twice would
            // just add copies. FileOptions.Asynchronous is required for ReadAtLeastAsync to actually
            // perform overlapped I/O instead of silently running the "async" read on a thread-pool thread.
            await using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 1, FileOptions.Asynchronous);

            long size = stream.Length;
            long hash = size;
            byte[] buffer = new byte[ChunkSize];

            hash = await AccumulateChunkAsync(stream, buffer, hash);

            stream.Position = Math.Max(0, size - ChunkSize);
            hash = await AccumulateChunkAsync(stream, buffer, hash);

            return hash.ToString("x16");
        }

        // Reads the whole chunk in one call (ReadAtLeastAsync loops internally on a short read instead
        // of returning early, unlike a single ReadAsync) and sums complete 8-byte longs from the
        // in-memory buffer. Mirrors the reference implementation's iteration-count semantics - a
        // trailing partial long (fewer than 8 bytes left) is dropped rather than zero-padded - without
        // paying for a separate awaited read per 8 bytes.
        private static async Task<long> AccumulateChunkAsync(FileStream stream, byte[] buffer, long hash)
        {
            int totalRead = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false);

            int longCount = totalRead / sizeof(long);
            for (int i = 0; i < longCount; i++)
            {
                unchecked
                {
                    hash += BitConverter.ToInt64(buffer, i * sizeof(long));
                }
            }

            return hash;
        }
    }
}
