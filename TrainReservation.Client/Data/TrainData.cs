using System.Data;
using Microsoft.Data.SqlClient;

namespace TrainReservation.Client.Data;

public static class TrainData
{
    public static DataTable Search(string text)
    {
        const string sql = @"SELECT TrainId AS Id, Number, Name,
                                    FirstCoaches AS [First], SecondCoaches AS [Second], EconomyCoaches AS Economy,
                                    SeatsPerCoach,
                                    (FirstCoaches + SecondCoaches + EconomyCoaches) * SeatsPerCoach AS Capacity
                             FROM dbo.Trains
                             WHERE @Text = N'' OR Number LIKE N'%' + @Text + N'%' OR Name LIKE N'%' + @Text + N'%'
                             ORDER BY Number";
        var table = new DataTable("Trains");
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Text", SqlDbType.NVarChar, 60).Value = text;
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(table);
        return table;
    }

    public static DataTable GetAll()
    {
        const string sql = "SELECT TrainId, Number + N' - ' + Name AS Display FROM dbo.Trains ORDER BY Number";
        var table = new DataTable("Trains");
        using var connection = Db.CreateConnection();
        using var adapter = new SqlDataAdapter(sql, connection);
        adapter.Fill(table);
        return table;
    }

    public static bool NumberExists(string number, int? exceptId)
    {
        const string sql = "SELECT COUNT(*) FROM dbo.Trains WHERE Number = @Number AND (@ExceptId IS NULL OR TrainId <> @ExceptId)";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Number", SqlDbType.NVarChar, 5).Value = number;
        command.Parameters.Add("@ExceptId", SqlDbType.Int).Value = exceptId.HasValue ? exceptId.Value : DBNull.Value;
        connection.Open();
        return (int)command.ExecuteScalar() > 0;
    }

    public static bool HasTrips(int id)
    {
        const string sql = "SELECT COUNT(*) FROM dbo.Trips WHERE TrainId = @Id";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        connection.Open();
        return (int)command.ExecuteScalar() > 0;
    }

    public static bool HasTickets(int id)
    {
        const string sql = "SELECT COUNT(*) FROM dbo.Tickets k JOIN dbo.Trips t ON t.TripId = k.TripId WHERE t.TrainId = @Id";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        connection.Open();
        return (int)command.ExecuteScalar() > 0;
    }

    public static (int First, int Second, int Economy, int Seats) GetLayout(int id)
    {
        const string sql = "SELECT FirstCoaches, SecondCoaches, EconomyCoaches, SeatsPerCoach FROM dbo.Trains WHERE TrainId = @Id";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        connection.Open();
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new BusinessException("This train no longer exists.");
        return (reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3));
    }

    public static int Insert(string number, string name, int first, int second, int economy, int seats)
    {
        const string sql = @"INSERT INTO dbo.Trains (Number, Name, FirstCoaches, SecondCoaches, EconomyCoaches, SeatsPerCoach)
                             VALUES (@Number, @Name, @First, @Second, @Economy, @Seats)";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        AddParameters(command, number, name, first, second, economy, seats);
        connection.Open();
        return command.ExecuteNonQuery();
    }

    public static int Update(int id, string number, string name, int first, int second, int economy, int seats)
    {
        const string sql = @"UPDATE dbo.Trains
                             SET Number = @Number, Name = @Name, FirstCoaches = @First, SecondCoaches = @Second,
                                 EconomyCoaches = @Economy, SeatsPerCoach = @Seats
                             WHERE TrainId = @Id";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        AddParameters(command, number, name, first, second, economy, seats);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        connection.Open();
        return command.ExecuteNonQuery();
    }

    public static int Delete(int id)
    {
        const string sql = "DELETE FROM dbo.Trains WHERE TrainId = @Id";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        connection.Open();
        return command.ExecuteNonQuery();
    }

    private static void AddParameters(SqlCommand command, string number, string name, int first, int second, int economy, int seats)
    {
        command.Parameters.Add("@Number", SqlDbType.NVarChar, 5).Value = number;
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 60).Value = name;
        command.Parameters.Add("@First", SqlDbType.Int).Value = first;
        command.Parameters.Add("@Second", SqlDbType.Int).Value = second;
        command.Parameters.Add("@Economy", SqlDbType.Int).Value = economy;
        command.Parameters.Add("@Seats", SqlDbType.Int).Value = seats;
    }
}
