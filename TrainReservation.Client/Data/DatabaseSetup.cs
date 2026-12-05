using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace TrainReservation.Client.Data;

public static class DatabaseSetup
{
    private static string ScriptPath =>
        Path.Combine(AppContext.BaseDirectory, "Database", "TrainReservationDB.sql");

    public static void EnsureReady()
    {
        if (IsReady()) return;

        if (!File.Exists(ScriptPath))
            throw new FileNotFoundException("The database script was not found: " + ScriptPath);

        string script = File.ReadAllText(ScriptPath);
        string[] batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

        using var connection = new SqlConnection(Db.MasterConnectionString);
        connection.Open();

        foreach (string batch in batches)
        {
            if (string.IsNullOrWhiteSpace(batch)) continue;
            using var command = new SqlCommand(batch, connection);
            command.CommandTimeout = 300;
            command.ExecuteNonQuery();
        }
    }

    private static bool IsReady()
    {
        try
        {
            using var connection = Db.CreateConnection();
            connection.Open();
            using var command = new SqlCommand("SELECT OBJECT_ID(N'dbo.vw_TicketDetails')", connection);
            object result = command.ExecuteScalar();
            return result != null && result != DBNull.Value;
        }
        catch (SqlException ex) when (ex.Number == 4060)
        {
            return false;
        }
    }
}
