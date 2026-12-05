using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Models;

namespace TrainReservation.Client.Data;

public record AdminStats(int UpcomingTrips, int TicketsSold, int Trains, decimal Revenue);
public record PassengerStats(int MyTickets, int Upcoming, decimal TotalSpent);

public static class DashboardData
{
    public static AdminStats GetAdminStats(DateTime now)
    {
        using var connection = Db.CreateConnection();
        connection.Open();

        using var upcomingCommand = new SqlCommand("SELECT COUNT(*) FROM dbo.Trips WHERE Departure >= @Now", connection);
        upcomingCommand.Parameters.Add("@Now", SqlDbType.DateTime2).Value = now;
        int upcoming = (int)upcomingCommand.ExecuteScalar();

        using var ticketsCommand = new SqlCommand("SELECT COUNT(*) FROM dbo.Tickets", connection);
        int tickets = (int)ticketsCommand.ExecuteScalar();

        using var trainsCommand = new SqlCommand("SELECT COUNT(*) FROM dbo.Trains", connection);
        int trains = (int)trainsCommand.ExecuteScalar();

        using var revenueCommand = new SqlCommand("SELECT ISNULL(SUM(Price), 0) FROM dbo.Tickets", connection);
        decimal revenue = (decimal)revenueCommand.ExecuteScalar();

        return new AdminStats(upcoming, tickets, trains, revenue);
    }

    public static DataTable GetUpcomingDepartures(DateTime now)
    {
        const string sql = @"SELECT TOP 15 v.TrainNumber + N' - ' + v.TrainName AS Train,
                                    v.Origin + N' → ' + v.Destination AS Route,
                                    v.Departure AS Departs,
                                    v.Arrival AS Arrives,
                                    (SELECT COUNT(*) FROM dbo.Tickets k WHERE k.TripId = v.TripId) AS Booked,
                                    (tr.FirstCoaches + tr.SecondCoaches + tr.EconomyCoaches) * tr.SeatsPerCoach AS Capacity
                             FROM dbo.vw_TripDetails v
                             JOIN dbo.Trains tr ON tr.TrainId = v.TrainId
                             WHERE v.Departure >= @Now
                             ORDER BY v.Departure";
        var table = new DataTable("Upcoming");
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Now", SqlDbType.DateTime2).Value = now;
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(table);
        return table;
    }

    public static PassengerStats GetPassengerStats(int userId, DateTime now)
    {
        using var connection = Db.CreateConnection();
        connection.Open();

        using var mineCommand = new SqlCommand("SELECT COUNT(*) FROM dbo.Tickets WHERE PassengerId = @UserId", connection);
        mineCommand.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        int mine = (int)mineCommand.ExecuteScalar();

        using var upcomingCommand = new SqlCommand("SELECT COUNT(*) FROM dbo.vw_TicketDetails WHERE PassengerId = @UserId AND Departs >= @Now", connection);
        upcomingCommand.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        upcomingCommand.Parameters.Add("@Now", SqlDbType.DateTime2).Value = now;
        int upcoming = (int)upcomingCommand.ExecuteScalar();

        using var spentCommand = new SqlCommand("SELECT ISNULL(SUM(Price), 0) FROM dbo.Tickets WHERE PassengerId = @UserId", connection);
        spentCommand.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        decimal spent = (decimal)spentCommand.ExecuteScalar();

        return new PassengerStats(mine, upcoming, spent);
    }

    public static TicketInfo GetNextTicket(int userId, DateTime now)
    {
        const string sql = @"SELECT TOP 1 TicketId, Code, PassengerName, TrainNumber, TrainName, FromCode, FromName, ToCode, ToName,
                                    Departs, Arrives, SeatClass, Coach, Seat, Price
                             FROM dbo.vw_TicketDetails
                             WHERE PassengerId = @UserId AND Departs >= @Now
                             ORDER BY Departs";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        command.Parameters.Add("@Now", SqlDbType.DateTime2).Value = now;
        connection.Open();
        using var reader = command.ExecuteReader();
        return reader.Read() ? TicketData.ReadTicket(reader) : null;
    }

    public static DataTable GetUpcomingTickets(int userId, DateTime now)
    {
        const string sql = @"SELECT Code AS Ticket, TrainNumber + N' - ' + TrainName AS Train, FromName AS [From], ToName AS [To],
                                    Departs, ClassName + N' · Coach ' + CAST(Coach AS NVARCHAR(5)) + N' · Seat ' + CAST(Seat AS NVARCHAR(5)) AS Seat
                             FROM dbo.vw_TicketDetails
                             WHERE PassengerId = @UserId AND Departs >= @Now
                             ORDER BY Departs";
        var table = new DataTable("UpcomingTickets");
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        command.Parameters.Add("@Now", SqlDbType.DateTime2).Value = now;
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(table);
        return table;
    }
}
