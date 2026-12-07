using System.IO;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Tests;

/// \brief Removes the temp folders of the SQLite tests.
internal static class TempFolder
{
    /// \brief Deletes a temp folder holding a test database.
    /// \details Tests run in parallel and ClearAllPools only closes idle connections, so the database file can still be
    ///          held for a moment (another test's pool, the antivirus): retry briefly, then leave the folder behind
    ///          rather than fail a test that already passed.
    /// \param root The folder.
    public static void Delete(string root)
    {
        for (var attempt = 0; attempt < 10 && Directory.Exists(root); attempt++)
        {
            SqliteConnection.ClearAllPools();
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
                Thread.Sleep(50);
            }
        }
    }
}
