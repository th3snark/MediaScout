using System;
using System.IO;
using System.Security.Cryptography;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class FFmpegChecksumTests
    {
        [Fact]
        public void PinnedChecksumIsA64CharacterHexString()
        {
            Assert.Equal(64, FFmpegProvisioningHelper.ExpectedSha256.Length);
            Assert.All(FFmpegProvisioningHelper.ExpectedSha256, c => Assert.True(Uri.IsHexDigit(c)));
        }

        [Fact]
        public void VerifySha256_AcceptsTheMatchingFileInEitherCase()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(path, [1, 2, 3]);
                string hash = Convert.ToHexString(SHA256.HashData([1, 2, 3]));

                FFmpegProvisioningHelper.VerifySha256(path, hash);
                FFmpegProvisioningHelper.VerifySha256(path, hash.ToLowerInvariant());
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void VerifySha256_RejectsAChangedFile()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(path, [1, 2, 3]);
                string hashOfOther = Convert.ToHexString(SHA256.HashData([9, 9, 9]));

                Assert.Throws<InvalidDataException>(() => FFmpegProvisioningHelper.VerifySha256(path, hashOfOther));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
