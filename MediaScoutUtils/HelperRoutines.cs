using System;
using System.IO;

namespace MediaScoutUtils
{
    public static class HelperRoutines
    {
        // Returns the copied byte count so callers building a StreamDetailsXML (see
        // MediaScoutUtils/StubGenerators/) can populate SourceFileSizeBytes without a second,
        // redundant file-size lookup.
        internal static long CreateDummyMediaFile(string path)
        {
            using (BinaryReader binaryReader = new(ResourceHelper.GetResourceStream(typeof(ResourceHelper), "DummyMediaFile.avi")))
            {
                using (BinaryWriter binaryWriter = new(new FileStream(path, FileMode.Create)))
                {
                    long totalBytes = binaryReader.BaseStream.Length;
                    long bytesLeft = totalBytes;
                    while (bytesLeft > 0)
                    {
                        // 65535L is < Int32.MaxValue, so no need to test for overflow
                        byte[] chunk = binaryReader.ReadBytes((int)Math.Min(bytesLeft, 65536L));
                        binaryWriter.Write(chunk);
                        bytesLeft -= chunk.Length;
                    }
                    return totalBytes;
                }
            }
        }
    }
}
