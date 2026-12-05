using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Models;

namespace TrainReservation.Client.Data;

public static class TripData
{
    public static DataTable Search(DateTime? date, int? trainId)
    {
        const string sql = @"SELECT v.TripId AS Id,
                                    v.TrainId,
                                    v.TrainNumber + N' - ' + v.TrainName AS Train,
                                    v.Origin + N' → ' + v.Destination AS Route,
                                    v.Departure AS Departs,
                                    v.Arrival AS Arrives,
                                    v.StopCount AS Stops,
                                    (SELECT COUNT(*) FROM dbo.Tickets k WHERE k.TripId = v.TripId) AS Booked
                             FROM dbo.vw_TripDetails v
                             WHERE (@Date IS NULL OR CAST(v.Departure AS DATE) = @Date)
                               AND (@TrainId IS NULL OR v.TrainId = @TrainId)
                             ORDER BY v.Departure";
        var table = new DataTable("Trips");
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Date", SqlDbType.Date).Value = date.HasValue ? date.Value.Date : DBNull.Value;
        command.Parameters.Add("@TrainId", SqlDbType.Int).Value = trainId.HasValue ? trainId.Value : DBNull.Value;
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(table);
        return table;
    }

    public static DataTable GetStops(int tripId)
    {
        const string sql = @"SELECT StationId, KmFromOrigin AS Km, MinutesFromStart AS Minutes
                             FROM dbo.TripStops WHERE TripId = @TripId ORDER BY StopOrder";
        var table = new DataTable("TripStops");
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@TripId", SqlDbType.Int).Value = tripId;
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(table);
        return table;
    }

    public static int TicketCount(int tripId)
    {
        const string sql = "SELECT COUNT(*) FROM dbo.Tickets WHERE TripId = @TripId";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@TripId", SqlDbType.Int).Value = tripId;
        connection.Open();
        return (int)command.ExecuteScalar();
    }

    public static int Insert(int trainId, DateTime departure, List<StopInput> stops)
    {
        departure = TrimToMinute(departure);
        using var connection = Db.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            CheckTrainIsFree(connection, transaction, trainId, departure, stops, null);

            const string sql = @"INSERT INTO dbo.Trips (TrainId, Departure) VALUES (@TrainId, @Departure);
                                 SELECT CAST(SCOPE_IDENTITY() AS INT);";
            int tripId;
            using (var command = new SqlCommand(sql, connection, transaction))
            {
                command.Parameters.Add("@TrainId", SqlDbType.Int).Value = trainId;
                command.Parameters.Add("@Departure", SqlDbType.DateTime2).Value = departure;
                tripId = (int)command.ExecuteScalar();
            }

            InsertStops(connection, transaction, tripId, stops);
            transaction.Commit();
            return tripId;
        }
        catch
        {
            if (transaction.Connection != null) transaction.Rollback();
            throw;
        }
    }

    public static int Update(int tripId, int trainId, DateTime departure, List<StopInput> stops)
    {
        departure = TrimToMinute(departure);
        using var connection = Db.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            const string countSql = "SELECT COUNT(*) FROM dbo.Tickets WHERE TripId = @TripId";
            using (var countCommand = new SqlCommand(countSql, connection, transaction))
            {
                countCommand.Parameters.Add("@TripId", SqlDbType.Int).Value = tripId;
                if ((int)countCommand.ExecuteScalar() > 0)
                    throw new BusinessException("This trip already has booked tickets, so its schedule can't be changed.");
            }

            CheckTrainIsFree(connection, transaction, trainId, departure, stops, tripId);

            const string updateSql = "UPDATE dbo.Trips SET TrainId = @TrainId, Departure = @Departure WHERE TripId = @TripId";
            int rows;
            using (var updateCommand = new SqlCommand(updateSql, connection, transaction))
            {
                updateCommand.Parameters.Add("@TrainId", SqlDbType.Int).Value = trainId;
                updateCommand.Parameters.Add("@Departure", SqlDbType.DateTime2).Value = departure;
                updateCommand.Parameters.Add("@TripId", SqlDbType.Int).Value = tripId;
                rows = updateCommand.ExecuteNonQuery();
            }
            if (rows == 0) throw new BusinessException("This trip no longer exists.");

            const string deleteSql = "DELETE FROM dbo.TripStops WHERE TripId = @TripId";
            using (var deleteCommand = new SqlCommand(deleteSql, connection, transaction))
            {
                deleteCommand.Parameters.Add("@TripId", SqlDbType.Int).Value = tripId;
                deleteCommand.ExecuteNonQuery();
            }

            InsertStops(connection, transaction, tripId, stops);
            transaction.Commit();
            return rows;
        }
        catch
        {
            if (transaction.Connection != null) transaction.Rollback();
            throw;
        }
    }

    public static int Delete(int tripId)
    {
        const string sql = "DELETE FROM dbo.Trips WHERE TripId = @TripId";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@TripId", SqlDbType.Int).Value = tripId;
        connection.Open();
        return command.ExecuteNonQuery();
    }

    private static void InsertStops(SqlConnection connection, SqlTransaction transaction, int tripId, List<StopInput> stops)
    {
        const string sql = @"INSERT INTO dbo.TripStops (TripId, StopOrder, StationId, KmFromOrigin, MinutesFromStart)
                             VALUES (@TripId, @StopOrder, @StationId, @Km, @Minutes)";
        for (int i = 0; i < stops.Count; i++)
        {
            using var command = new SqlCommand(sql, connection, transaction);
            command.Parameters.Add("@TripId", SqlDbType.Int).Value = tripId;
            command.Parameters.Add("@StopOrder", SqlDbType.Int).Value = i + 1;
            command.Parameters.Add("@StationId", SqlDbType.Int).Value = stops[i].StationId;
            command.Parameters.Add("@Km", SqlDbType.Int).Value = stops[i].Km;
            command.Parameters.Add("@Minutes", SqlDbType.Int).Value = stops[i].Minutes;
            command.ExecuteNonQuery();
        }
    }

    private static void CheckTrainIsFree(SqlConnection connection, SqlTransaction transaction, int trainId,
        DateTime departure, List<StopInput> stops, int? exceptTripId)
    {
        DateTime arrival = departure.AddMinutes(stops[stops.Count - 1].Minutes);
        const string sql = @"SELECT TOP 1 Origin, Destination, Departure, Arrival
                             FROM dbo.vw_TripDetails
                             WHERE TrainId = @TrainId
                               AND (@ExceptId IS NULL OR TripId <> @ExceptId)
                               AND Departure < @Arrival AND @Departure < Arrival";
        using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@TrainId", SqlDbType.Int).Value = trainId;
        command.Parameters.Add("@ExceptId", SqlDbType.Int).Value = exceptTripId.HasValue ? exceptTripId.Value : DBNull.Value;
        command.Parameters.Add("@Departure", SqlDbType.DateTime2).Value = departure;
        command.Parameters.Add("@Arrival", SqlDbType.DateTime2).Value = arrival;
        using var reader = command.ExecuteReader();
        if (reader.Read())
        {
            string message = $"This train is already running {reader.GetString(0)} → {reader.GetString(1)} " +
                             $"from {reader.GetDateTime(2):dd/MM HH:mm} to {reader.GetDateTime(3):dd/MM HH:mm}.";
            throw new BusinessException(message);
        }
    }

    private static DateTime TrimToMinute(DateTime value) =>
        new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0);
}
