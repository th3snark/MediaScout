using System;
using System.IO;
using System.Threading.Tasks;
using MediaScout.MetadataService.OpenSubtitles.Hashing;
using Xunit;

namespace MediaScout.MetadataService.OpenSubtitles.Tests
{
    public class OpenSubtitlesHasherTests
    {
        // Zero-valued bytes sum to zero regardless of how many head/tail chunks are read, so the
        // expected hash is derivable by reasoning about the algorithm's definition (hash = fileSize +
        // 0) rather than by re-running the same summation logic under test - this exercises both the
        // "file smaller than one chunk" and "file spans two independent chunks" cases without needing
        // a real (and much larger) reference movie file.
        [Theory]
        [InlineData(100)]
        [InlineData(200000)]
        public async Task ComputeHashAsync_AllZeroBytes_HashEqualsFileSizeAsHex(long fileSize)
        {
            string filePath = Path.Combine(Path.GetTempPath(), $"MediaScoutHashTest_{Guid.NewGuid()}.bin");
            try
            {
                await using (FileStream stream = new(filePath, FileMode.CreateNew, FileAccess.Write))
                {
                    stream.SetLength(fileSize);
                }

                string hash = await OpenSubtitlesHasher.ComputeHashAsync(filePath);

                Assert.Equal(fileSize.ToString("x16"), hash);
            }
            finally
            {
                File.Delete(filePath);
            }
        }

        // A 16-byte file smaller than the 64KB chunk size, so the head and tail windows both read the
        // same two all-0xFF longs (each -1 as a little-endian signed Int64): hash = 16 + (-1 + -1) +
        // (-1 + -1) = 12.
        [Fact]
        public async Task ComputeHashAsync_SixteenBytesOfMaxValue_SumsOverlappingHeadAndTailChunks()
        {
            string filePath = Path.Combine(Path.GetTempPath(), $"MediaScoutHashTest_{Guid.NewGuid()}.bin");
            try
            {
                byte[] content = new byte[16];
                Array.Fill(content, (byte)0xFF);
                await File.WriteAllBytesAsync(filePath, content, TestContext.Current.CancellationToken);

                string hash = await OpenSubtitlesHasher.ComputeHashAsync(filePath);

                Assert.Equal(12L.ToString("x16"), hash);
            }
            finally
            {
                File.Delete(filePath);
            }
        }

        // Official conformance vector from https://opensubtitles.github.io/oshash/: a real 12,909,756-byte
        // sample video whose content (unlike the synthetic tests above) has realistic, non-zero, non-uniform
        // bytes in both 64KB windows. Only the file size and those two windows are ever read, so the whole
        // 12.9MB sample is not kept in source control (its redistribution rights are unclear): this rebuilds
        // a file of the exact same length with the exact same first and last 64KB, taken from the real file,
        // so the hash still has to match the officially published one byte-for-byte.
        [Fact]
        public async Task ComputeHashAsync_BreakdanceAviOfficialVector_MatchesPublishedHash()
        {
            string hash = await HashOfRebuiltFileAsync(12909756, "breakdance_head_64k.bin", "breakdance_tail_64k.bin");

            Assert.Equal("8e245d9679d31e12", hash);
        }

        // Official conformance vector from https://opensubtitles.github.io/oshash/: a 4,295,033,890-byte
        // file (>4GB, i.e. past Int32/UInt32 range) specifically meant to catch size/seek overflow bugs.
        // The full file is a 4GB RAR-compressed test asset we don't check into source control - instead
        // this reconstructs a file of the exact same length with the exact same head/tail 64KB windows
        // (the only bytes ComputeHashAsync ever reads), taken from the real file, so the hash still has
        // to match the officially published one byte-for-byte. Everything in between is left as the
        // sparse/unwritten zero-fill NTFS gives a file extended via SetLength, since the algorithm never
        // reads that region.
        [Fact]
        public async Task ComputeHashAsync_FourGigabyteOverflowOfficialVector_MatchesPublishedHash()
        {
            string hash = await HashOfRebuiltFileAsync(4295033890, "dummy_head_64k.bin", "dummy_tail_64k.bin");

            Assert.Equal("61f7751fc2a72bfb", hash);
        }

        private static async Task<string> HashOfRebuiltFileAsync(long fileSize, string headFile, string tailFile)
        {
            byte[] head = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "TestData", headFile), TestContext.Current.CancellationToken);
            byte[] tail = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "TestData", tailFile), TestContext.Current.CancellationToken);

            string filePath = Path.Combine(Path.GetTempPath(), $"MediaScoutHashTest_{Guid.NewGuid()}.bin");
            try
            {
                await using (FileStream stream = new(filePath, FileMode.CreateNew, FileAccess.ReadWrite))
                {
                    stream.SetLength(fileSize);

                    await stream.WriteAsync(head, TestContext.Current.CancellationToken);

                    stream.Position = fileSize - tail.Length;
                    await stream.WriteAsync(tail, TestContext.Current.CancellationToken);
                }

                return await OpenSubtitlesHasher.ComputeHashAsync(filePath);
            }
            finally
            {
                File.Delete(filePath);
            }
        }
    }
}
