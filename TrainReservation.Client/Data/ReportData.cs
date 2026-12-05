using System.Data;
using Microsoft.Data.SqlClient;

namespace TrainReservation.Client.Data;

public record ReportSummary(int Tickets, decimal Revenue, double AvgOccupancy, int Cancelled, decimal Refunded);

public static class ReportData
{
    private const string OccupancyCte = @"
        WITH Sold AS (
            SELECT k.TripId, SUM(CAST(kt.KmFromOrigin - kf.KmFromOrigin AS FLOAT)) AS Km
            FROM dbo.Tickets k
            JOIN dbo.TripStops kf ON kf.TripStopId = k.FromStopId
            JOIN dbo.TripStops kt ON kt.TripStopId = k.ToStopId
            GROUP BY k.TripId),
        Occ AS (
            SELECT v.TripId, v.TrainNumber + N' - ' + v.TrainName AS Train,
                   ISNULL(s.Km, 0) / NULLIF(CAST((tr.FirstCoaches + tr.SecondCoaches + tr.EconomyCoaches) * tr.SeatsPerCoach AS FLOAT) * v.TotalKm, 0) AS Occupancy
            FROM dbo.vw_TripDetails v
            JOIN dbo.Trains tr ON tr.TrainId = v.TrainId
            LEFT JOIN Sold s ON s.TripId = v.TripId
            WHERE v.Departure >= @From AND v.Departure < @To)";

    public static ReportSummary GetSummary(DateTime from, DateTime to)
    {
        using var connection = Db.CreateConnection();
        connection.Open();

        int tickets = (int)ScalarQuery(connection,
            "SELECT COUNT(*) FROM dbo.Tickets k JOIN dbo.Trips t ON t.TripId = k.TripId WHERE t.Departure >= @From AND t.Departure < @To", from, to);

        decimal revenue = (decimal)ScalarQuery(connection,
            "SELECT ISNULL(SUM(k.Price), 0) FROM dbo.Tickets k JOIN dbo.Trips t ON t.TripId = k.TripId WHERE t.Departure >= @From AND t.Departure < @To", from, to);

        object occupancy = ScalarQuery(connection, OccupancyCte + " SELECT AVG(Occupancy) FROM Occ", from, to);
        double avgOccupancy = occupancy == DBNull.Value ? 0 : Convert.ToDouble(occupancy);

        int cancelled = (int)ScalarQuery(connection,
            "SELECT COUNT(*) FROM dbo.CancelledTickets WHERE CancelledAt >= @From AND CancelledAt < @To", from, to);

        decimal refunded = (decimal)ScalarQuery(connection,
            "SELECT ISNULL(SUM(Refund), 0) FROM dbo.CancelledTickets WHERE CancelledAt >= @From AND CancelledAt < @To", from, to);

        return new ReportSummary(tickets, revenue, avgOccupancy, cancelled, refunded);
    }

    public static DataSet GetCharts(DateTime from, DateTime to)
    {
        var dataSet = new DataSet("Report");
        using var connection = Db.CreateConnection();
        connection.Open();

        Fill(connection, dataSet, "ByRoute", @"SELECT v.Origin + N' → ' + v.Destination AS Label, CAST(SUM(k.Price) AS FLOAT) AS Value
                                               FROM dbo.Tickets k
                                               JOIN dbo.vw_TripDetails v ON v.TripId = k.TripId
                                               WHERE v.Departure >= @From AND v.Departure < @To
                                               GROUP BY v.Origin, v.Destination
                                               ORDER BY Value DESC", from, to);

        Fill(connection, dataSet, "ByClass", @"SELECT CASE k.SeatClass WHEN 0 THEN N'First' WHEN 1 THEN N'Second' ELSE N'Economy' END AS Label,
                                                      CAST(COUNT(*) AS FLOAT) AS Value
                                               FROM dbo.Tickets k
                                               JOIN dbo.Trips t ON t.TripId = k.TripId
                                               WHERE t.Departure >= @From AND t.Departure < @To
                                               GROUP BY k.SeatClass
                                               ORDER BY k.SeatClass", from, to);

        Fill(connection, dataSet, "ByDay", @"SELECT x.Day, x.Value FROM (
                                                 SELECT TOP 7 CAST(t.Departure AS DATE) AS Day, CAST(COUNT(*) AS FLOAT) AS Value
                                                 FROM dbo.Tickets k
                                                 JOIN dbo.Trips t ON t.TripId = k.TripId
                                                 WHERE t.Departure >= @From AND t.Departure < @To
                                                 GROUP BY CAST(t.Departure AS DATE)
                                                 ORDER BY CAST(t.Departure AS DATE) DESC) x
                                             ORDER BY x.Day", from, to);

        Fill(connection, dataSet, "ByTrain", OccupancyCte + @"
                                             SELECT Train AS Label, ROUND(AVG(Occupancy) * 100, 0) AS Value
                                             FROM Occ
                                             GROUP BY Train
                                             ORDER BY Train", from, to);
        return dataSet;
    }

    private static object ScalarQuery(SqlConnection connection, string sql, DateTime from, DateTime to)
    {
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@From", SqlDbType.DateTime2).Value = from;
        command.Parameters.Add("@To", SqlDbType.DateTime2).Value = to;
        return command.ExecuteScalar();
    }

    private static void Fill(SqlConnection connection, DataSet dataSet, string tableName, string sql, DateTime from, DateTime to)
    {
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@From", SqlDbType.DateTime2).Value = from;
        command.Parameters.Add("@To", SqlDbType.DateTime2).Value = to;
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(dataSet, tableName);
    }
}
