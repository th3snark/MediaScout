using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class SecretProtectorTests
    {
        [Fact]
        public void AProtectedValue_IsNotTheOriginalText_AndComesBackUnchanged()
        {
            string stored = SecretProtector.Protect("p@ss word ünï");

            Assert.DoesNotContain("p@ss", stored);
            Assert.Equal("p@ss word ünï", SecretProtector.Unprotect(stored));
        }

        [Fact]
        public void EmptyAndNull_StayEmpty()
        {
            Assert.Equal(string.Empty, SecretProtector.Protect(""));
            Assert.Equal(string.Empty, SecretProtector.Protect(null));
            Assert.Equal(string.Empty, SecretProtector.Unprotect(""));
            Assert.Equal(string.Empty, SecretProtector.Unprotect(null));
        }

        [Fact]
        public void AValueThatWasNeverProtected_IsReturnedAsItIs()
        {
            Assert.Equal("typed-by-hand", SecretProtector.Unprotect("typed-by-hand"));
        }

        [Theory]
        [InlineData("dpapi:not-base64!!")]
        [InlineData("dpapi:AAAA")]
        public void ABlobThatCannotBeDecrypted_GivesEmpty_InsteadOfThrowing(string stored)
        {
            Assert.Equal(string.Empty, SecretProtector.Unprotect(stored));
        }
    }
}
