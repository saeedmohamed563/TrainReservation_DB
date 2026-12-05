using Microsoft.Data.SqlClient;

namespace TrainReservation.Client.Data;

public static class Db
{
    public const string DatabaseName = "TrainReservationDB";

    public static string ServerName { get; } =
        Environment.GetEnvironmentVariable("TRAIN_DB_SERVER") ?? @"(localdb)\MSSQLLocalDB";

    public static string ConnectionString => BuildConnectionString(DatabaseName);

    public static string MasterConnectionString => BuildConnectionString("master");

    private static string BuildConnectionString(string database)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = ServerName,
            InitialCatalog = database,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 15
        };
        return builder.ConnectionString;
    }

    public static SqlConnection CreateConnection() => new SqlConnection(ConnectionString);

    public static string GetMessage(SqlException ex)
    {
        switch (ex.Number)
        {
            case 2601:
            case 2627:
                return "This value already exists. A record with the same unique value (such as a code or number) is already saved.";
            case 547:
                return "This operation conflicts with related records (a foreign key or check constraint was violated).";
            case 515:
                return "A required value is missing.";
            case 8152:
            case 2628:
                return "One of the values is too long for its database column.";
            case 245:
            case 8114:
            case 242:
                return "One of the values has an invalid format.";
            case 208:
                return "A database table or view is missing. Delete the database and restart the app to recreate it.";
            case 4060:
                return "The database " + DatabaseName + " could not be opened.";
            case 18456:
                return "Login to the database server failed.";
            case 1205:
                return "The database was busy and cancelled the operation (deadlock). Please try again.";
            case -2:
                return "The database did not answer in time. Please try again.";
            case 2:
            case 53:
            case -1:
            case 40:
            case 233:
            case 10060:
                return "Cannot connect to the database server '" + ServerName + "'. Check that SQL Server (or LocalDB) is installed and running.";
            default:
                return "Database error (" + ex.Number + "): " + ex.Message;
        }
    }
}
