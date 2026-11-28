using System;
using System.Security.Cryptography;
using System.Text;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Keeps a password out of <c>user.config</c> in plain text. The value is encrypted for the signed-in Windows user
    /// (DPAPI), so a copy of the settings file read on another account or machine shows only an unreadable blob.
    /// It protects against casual reading of the file, not against code already running as the same user.
    /// </summary>
    public static class SecretProtector
    {
        private const string Prefix = "dpapi:";

        // A fixed, public salt: it ties the blob to this application, not to a secret.
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("MediaScout.Settings.Secret.v1");

        /// <summary>The text to store for <paramref name="plain"/>; empty stays empty.</summary>
        public static string Protect(string? plain)
        {
            if (string.IsNullOrEmpty(plain))
            {
                return string.Empty;
            }

            byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser);
            return Prefix + Convert.ToBase64String(cipher);
        }

        /// <summary>
        /// The original text for a stored value. A value that was never protected is returned as it is; one that cannot be
        /// decrypted (copied from another account) gives an empty string, so the user is simply asked to sign in again.
        /// </summary>
        public static string Unprotect(string? stored)
        {
            if (string.IsNullOrEmpty(stored))
            {
                return string.Empty;
            }

            if (!stored.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return stored;
            }

            try
            {
                byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(stored[Prefix.Length..]), Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception exception) when (exception is CryptographicException or FormatException)
            {
                return string.Empty;
            }
        }
    }
}
