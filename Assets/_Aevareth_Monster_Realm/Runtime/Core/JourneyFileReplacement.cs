using System.IO;
using System.Threading;

namespace Aevareth.Core
{
    /// <summary>Retries only the atomic replacement; the prepared document and backup stay owned by the caller.</summary>
    internal static class JourneyFileReplacement
    {
        internal static void ReplaceExisting(string temporaryPath, string destinationPath)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Replace(temporaryPath, destinationPath, null);
                    return;
                }
                catch (IOException exception) when (attempt < 4 && IsTemporaryWindowsLock(exception))
                {
                    // These failures retain both filenames. Bound the four waits to 300 ms total.
                    Thread.Sleep(20 << attempt);
                }
            }
        }

        private static bool IsTemporaryWindowsLock(IOException exception) =>
            exception.HResult == unchecked((int)0x80070020) || // Sharing violation.
            exception.HResult == unchecked((int)0x80070021) || // Lock violation.
            exception.HResult == unchecked((int)0x80070497);   // Unable to remove the replaced file.
    }
}
