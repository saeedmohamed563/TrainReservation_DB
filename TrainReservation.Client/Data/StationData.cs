using System.Data;
using Microsoft.Data.SqlClient;

namespace TrainReservation.Client.Data;

public static class StationData
{
    public static DataTable Search(string text)
    {
        const string sql = @"SELECT s.StationId AS Id, s.Code, s.Name, s.City,
                                    (SELECT COUNT(DISTINCT x.TripId) FROM dbo.TripStops x WHERE x.StationId = s.StationId) AS Trips
                             FROM dbo.Stations s
                             WHERE @Text = N'' OR s.Code LIKE N'%' + @Text + N'%'
                                OR s.Name LIKE N'%' + @Text + N'%' OR s.City LIKE N'%' + @Text + N'%'
                             ORDER BY s.Name";
        var table = new DataTable("Stations");
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Text", SqlDbType.NVarChar, 60).Value = text;
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(table);
        return table;
    }

    public static DataTable GetAll()
    {
        const string sql = "SELECT StationId, Name FROM dbo.Stations ORDER BY Name";
        var table = new DataTable("Stations");
        using var connection = Db.CreateConnection();
        using var adapter = new SqlDataAdapter(sql, connection);
        adapter.Fill(table);
        return table;
    }

    public static bool CodeExists(string code, int? exceptId)
    {
        const string sql = "SELECT COUNT(*) FROM dbo.Stations WHERE Code = @Code AND (@ExceptId IS NULL OR StationId <> @ExceptId)";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Code", SqlDbType.Char, 3).Value = code;
        command.Parameters.Add("@ExceptId", SqlDbType.Int).Value = exceptId.HasValue ? exceptId.Value : DBNull.Value;
        connection.Open();
        return (int)command.ExecuteScalar() > 0;
    }

    public static bool IsUsedByTrips(int id)
    {
        const string sql = "SELECT COUNT(*) FROM dbo.TripStops WHERE StationId = @Id";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        connection.Open();
        return (int)command.ExecuteScalar() > 0;
    }

    public static int Insert(string code, string name, string city)
    {
        const string sql = "INSERT INTO dbo.Stations (Code, Name, City) VALUES (@Code, @Name, @City)";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Code", SqlDbType.Char, 3).Value = code;
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 60).Value = name;
        command.Parameters.Add("@City", SqlDbType.NVarChar, 40).Value = city;
        connection.Open();
        return command.ExecuteNonQuery();
    }

    public static int Update(int id, string code, string name, string city)
    {
        const string sql = "UPDATE dbo.Stations SET Code = @Code, Name = @Name, City = @City WHERE StationId = @Id";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Code", SqlDbType.Char, 3).Value = code;
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 60).Value = name;
        command.Parameters.Add("@City", SqlDbType.NVarChar, 40).Value = city;
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        connection.Open();
        return command.ExecuteNonQuery();
    }

    public static int Delete(int id)
    {
        const string sql = "DELETE FROM dbo.Stations WHERE StationId = @Id";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        connection.Open();
        return command.ExecuteNonQuery();
    }
}
