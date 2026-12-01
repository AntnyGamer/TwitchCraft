using System;
using System.IO;
using Microsoft.Data.Sqlite;

namespace TwitchCraft_V1;

internal enum FileReplaceMode
{
    Atomic,
    Fallback
}

internal static class FileSystemHelper
{
    public static string GetUniqueTempPath(string path)
    {
        string directory = Path.GetDirectoryName(path) ?? Environment.CurrentDirectory;
        string fileName = Path.GetFileName(path);
        return Path.Combine(directory, $"{fileName}.{Guid.NewGuid():N}.tmp");
    }

    public static void EnsureParentDir(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    public static SqliteConnection OpenSqliteDatabase(string path, Action<SqliteConnection> initializeSchema)
    {
        SqliteConnectionStringBuilder builder = new()
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        };

        SqliteConnection connection = new(builder.ToString());
        try
        {
            connection.Open();
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;";
                command.ExecuteNonQuery();
            }

            initializeSchema(connection);
            return connection;
        }
        catch
        {
            try
            {
                connection.Dispose();
            }
            catch
            {
            }
            throw;
        }
    }

    public static void BackupSqliteDatabase(SqliteConnection source, string destinationPath)
    {
        EnsureParentDir(destinationPath);
        SqliteConnectionStringBuilder builder = new() { DataSource = destinationPath, Pooling = false };
        using SqliteConnection destination = new(builder.ToString());
        source.BackupDatabase(destination);
    }

    public static FileReplaceMode ReplaceFile(string tempPath, string targetPath, string? backupPath, string logMessage)
    {
        try
        {
            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, backupPath, true);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }

            return FileReplaceMode.Atomic;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            ErrorHandling.LogNonFatal(logMessage, ex);
            if (!string.IsNullOrWhiteSpace(backupPath) && File.Exists(targetPath))
            {
                try
                {
                    File.Copy(targetPath, backupPath, true);
                }
                catch (Exception backupEx)
                {
                    ErrorHandling.LogNonFatal("Failed to copy file", backupEx);
                }
            }

            try
            {
                File.Move(tempPath, targetPath, true);
            }
            catch (Exception moveEx)
            {
                ErrorHandling.LogNonFatal("Failed to move file", moveEx);
                throw;
            }

            return FileReplaceMode.Fallback;
        }
    }

    public static void DeleteFileSafe(string path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            ErrorHandling.LogNonFatal("Failed to delete file", ex);
        }
    }

    public static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        DirectoryInfo source = new(sourceDirectory);
        if ((source.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            return;
        }

        Directory.CreateDirectory(destinationDirectory);

        foreach (FileInfo file in source.EnumerateFiles())
        {
            if ((file.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                file.CopyTo(Path.Combine(destinationDirectory, file.Name), true);
            }
        }

        foreach (DirectoryInfo directory in source.EnumerateDirectories())
        {
            if ((directory.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                CopyDirectory(directory.FullName, Path.Combine(destinationDirectory, directory.Name));
            }
        }
    }

    public static void DeleteDirectorySafe(string path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch (Exception ex)
        {
            ErrorHandling.LogNonFatal("Failed to delete directory", ex);
        }
    }
}
