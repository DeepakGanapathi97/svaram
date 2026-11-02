// Windows/src/Svaram.Core/Storage/AtomicFile.cs
// Atomic file operations via temporary files and rename/replace.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.IO;

namespace Svaram.Core.Storage;

public static class AtomicFile
{
    public static void WriteAllBytes(string destinationPath, byte[] bytes)
    {
        string dir = Path.GetDirectoryName(destinationPath) ?? string.Empty;
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(tempPath, bytes);
            File.Move(tempPath, destinationPath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { }
            }
            throw;
        }
    }

    public static void WriteAllText(string destinationPath, string text)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        WriteAllBytes(destinationPath, bytes);
    }
}
