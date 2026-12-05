using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Models;

namespace TrainReservation.Client.Data;

public static class TicketData
{
    private const string OverlapCondition =
        "kf.KmFromOrigin < @ToKm AND @FromKm < kt.KmFromOrigin";

    public static DataTable SearchTrips(int fromStationId, int toStationId, SeatClass seatClass, DateTime date, DateTime now)
    {
        const string sql = @"SELECT t.TripId AS Id,
                                    tr.Number + N' - ' + tr.Name AS Train,
                                    DATEADD(MINUTE, a.MinutesFromStart, t.Departure) AS Departs,
                                    DATEADD(MINUTE, b.MinutesFromStart, t.Departure) AS Arrives,
                                    b.MinutesFromStart - a.MinutesFromStart AS Minutes,
                                    b.KmFromOrigin - a.KmFromOrigin AS Km,
                                    CAST((b.KmFromOrigin - a.KmFromOrigin) * @Rate AS DECIMAL(10,2)) AS Fare,
                                    cap.Coaches * tr.SeatsPerCoach -
                                        (SELECT COUNT(*) FROM (
                                            SELECT DISTINCT k.Coach, k.Seat
                                            FROM dbo.Tickets k
                                            JOIN dbo.TripStops kf ON kf.TripStopId = k.FromStopId
                                            JOIN dbo.TripStops kt ON kt.TripStopId = k.ToStopId
                                            WHERE k.TripId = t.TripId AND k.SeatClass = @Class
                                              AND kf.KmFromOrigin < b.KmFromOrigin AND a.KmFromOrigin < kt.KmFromOrigin) x) AS FreeSeats,
                                    a.TripStopId AS FromStopId,
                                    b.TripStopId AS ToStopId,
                                    a.KmFromOrigin AS FromKm,
                                    b.KmFromOrigin AS ToKm,
                                    cap.Coaches AS CoachCount,
                                    tr.SeatsPerCoach
                             FROM dbo.Trips t
                             JOIN dbo.Trains tr ON tr.TrainId = t.TrainId
                             CROSS APPLY (SELECT CASE @Class WHEN 0 THEN tr.FirstCoaches
                                                             WHEN 1 THEN tr.SecondCoaches
                                                             ELSE tr.EconomyCoaches END AS Coaches) cap
                             JOIN dbo.TripStops a ON a.TripId = t.TripId AND a.StationId = @FromStation
                             JOIN dbo.TripStops b ON b.TripId = t.TripId AND b.StationId = @ToStation
                             WHERE a.KmFromOrigin < b.KmFromOrigin
                               AND CAST(t.Departure AS DATE) = @Date
                               AND DATEADD(MINUTE, a.MinutesFromStart, t.Departure) > @Now
                             ORDER BY Departs";
        var table = new DataTable("Search");
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@FromStation", SqlDbType.Int).Value = fromStationId;
        command.Parameters.Add("@ToStation", SqlDbType.Int).Value = toStationId;
        command.Parameters.Add("@Class", SqlDbType.TinyInt).Value = (byte)seatClass;
        command.Parameters.Add("@Date", SqlDbType.Date).Value = date.Date;
        command.Parameters.Add("@Now", SqlDbType.DateTime2).Value = now;
        var rate = command.Parameters.Add("@Rate", SqlDbType.Decimal);
        rate.Precision = 5;
        rate.Scale = 2;
        rate.Value = Fares.RatePerKm(seatClass);
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(table);
        return table;
    }

    public static List<int> GetTakenSeats(BookingRequest request, int coach)
    {
        string sql = @"SELECT k.Seat
                       FROM dbo.Tickets k
                       JOIN dbo.TripStops kf ON kf.TripStopId = k.FromStopId
                       JOIN dbo.TripStops kt ON kt.TripStopId = k.ToStopId
                       WHERE k.TripId = @TripId AND k.SeatClass = @Class AND k.Coach = @Coach AND " + OverlapCondition;
        var seats = new List<int>();
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        AddSeatParameters(command, request, coach);
        connection.Open();
        using var reader = command.ExecuteReader();
        while (reader.Read()) seats.Add(reader.GetInt32(0));
        return seats;
    }

    public static List<int> BookSeats(BookingRequest request, int coach, List<int> seats, int passengerId)
    {
        if (request.Departs <= DateTime.Now)
            throw new BusinessException("This train has already departed.");

        string checkSql = @"SELECT COUNT(*)
                            FROM dbo.Tickets k WITH (UPDLOCK, HOLDLOCK)
                            JOIN dbo.TripStops kf ON kf.TripStopId = k.FromStopId
                            JOIN dbo.TripStops kt ON kt.TripStopId = k.ToStopId
                            WHERE k.TripId = @TripId AND k.SeatClass = @Class AND k.Coach = @Coach
                              AND k.Seat = @Seat AND " + OverlapCondition;
        const string insertSql = @"INSERT INTO dbo.Tickets (TripId, PassengerId, FromStopId, ToStopId, SeatClass, Coach, Seat, Price, BookedAt)
                                   VALUES (@TripId, @PassengerId, @FromStopId, @ToStopId, @Class, @Coach, @Seat, @Price, @BookedAt);
                                   SELECT CAST(SCOPE_IDENTITY() AS INT);";

        decimal price = Fares.Calc(request.ToKm - request.FromKm, request.Class);
        var ids = new List<int>();

        using var connection = Db.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            foreach (int seat in seats)
            {
                using (var checkCommand = new SqlCommand(checkSql, connection, transaction))
                {
                    AddSeatParameters(checkCommand, request, coach);
                    checkCommand.Parameters.Add("@Seat", SqlDbType.Int).Value = seat;
                    if ((int)checkCommand.ExecuteScalar() > 0)
                        throw new BusinessException($"Seat {seat} was just taken by someone else. No tickets were booked.");
                }

                using var insertCommand = new SqlCommand(insertSql, connection, transaction);
                insertCommand.Parameters.Add("@TripId", SqlDbType.Int).Value = request.TripId;
                insertCommand.Parameters.Add("@PassengerId", SqlDbType.Int).Value = passengerId;
                insertCommand.Parameters.Add("@FromStopId", SqlDbType.Int).Value = request.FromStopId;
                insertCommand.Parameters.Add("@ToStopId", SqlDbType.Int).Value = request.ToStopId;
                insertCommand.Parameters.Add("@Class", SqlDbType.TinyInt).Value = (byte)request.Class;
                insertCommand.Parameters.Add("@Coach", SqlDbType.Int).Value = coach;
                insertCommand.Parameters.Add("@Seat", SqlDbType.Int).Value = seat;
                var priceParameter = insertCommand.Parameters.Add("@Price", SqlDbType.Decimal);
                priceParameter.Precision = 10;
                priceParameter.Scale = 2;
                priceParameter.Value = price;
                insertCommand.Parameters.Add("@BookedAt", SqlDbType.DateTime2).Value = new DateTime(DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day, DateTime.Now.Hour, DateTime.Now.Minute, DateTime.Now.Second);
                ids.Add((int)insertCommand.ExecuteScalar());
            }
            transaction.Commit();
            return ids;
        }
        catch
        {
            if (transaction.Connection != null) transaction.Rollback();
            throw;
        }
    }

    public static List<TicketInfo> GetByIds(List<int> ids)
    {
        var list = new List<TicketInfo>();
        if (ids.Count == 0) return list;

        var names = new List<string>();
        for (int i = 0; i < ids.Count; i++) names.Add("@Id" + i);

        string sql = @"SELECT TicketId, Code, PassengerName, TrainNumber, TrainName, FromCode, FromName, ToCode, ToName,
                              Departs, Arrives, SeatClass, Coach, Seat, Price
                       FROM dbo.vw_TicketDetails
                       WHERE TicketId IN (" + string.Join(", ", names) + ") ORDER BY TicketId";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        for (int i = 0; i < ids.Count; i++)
            command.Parameters.Add(names[i], SqlDbType.Int).Value = ids[i];
        connection.Open();
        using var reader = command.ExecuteReader();
        while (reader.Read()) list.Add(ReadTicket(reader));
        return list;
    }

    public static DataTable GetForPassenger(int userId, int when, string text, DateTime now)
    {
        const string sql = @"SELECT TicketId AS Id, Code AS Ticket, TrainNumber AS Train, FromName AS [From], ToName AS [To],
                                    Departs, ClassName AS Class,
                                    N'C' + CAST(Coach AS NVARCHAR(5)) + N' · ' + CAST(Seat AS NVARCHAR(5)) AS Seat,
                                    Price
                             FROM dbo.vw_TicketDetails
                             WHERE PassengerId = @UserId
                               AND (@When = 0 OR (@When = 1 AND Departs >= @Now) OR (@When = 2 AND Departs < @Now))
                               AND (@Text = N'' OR Code LIKE N'%' + @Text + N'%' OR FromName LIKE N'%' + @Text + N'%'
                                    OR ToName LIKE N'%' + @Text + N'%' OR TrainNumber LIKE N'%' + @Text + N'%'
                                    OR TrainName LIKE N'%' + @Text + N'%')
                             ORDER BY Departs DESC";
        var table = new DataTable("MyTickets");
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        command.Parameters.Add("@When", SqlDbType.Int).Value = when;
        command.Parameters.Add("@Text", SqlDbType.NVarChar, 60).Value = text;
        command.Parameters.Add("@Now", SqlDbType.DateTime2).Value = now;
        using var adapter = new SqlDataAdapter(command);
        adapter.Fill(table);
        return table;
    }

    public static decimal Cancel(int ticketId, int passengerId)
    {
        const string readSql = @"SELECT Code, TripId, FromName, ToName, Departs, Price
                                 FROM dbo.vw_TicketDetails
                                 WHERE TicketId = @TicketId AND PassengerId = @PassengerId";
        const string logSql = @"INSERT INTO dbo.CancelledTickets (TicketCode, PassengerId, TripId, Details, Refund)
                                VALUES (@Code, @PassengerId, @TripId, @Details, @Refund)";
        const string deleteSql = "DELETE FROM dbo.Tickets WHERE TicketId = @TicketId AND PassengerId = @PassengerId";

        using var connection = Db.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        try
        {
            string code;
            int tripId;
            string details;
            decimal price;

            using (var readCommand = new SqlCommand(readSql, connection, transaction))
            {
                readCommand.Parameters.Add("@TicketId", SqlDbType.Int).Value = ticketId;
                readCommand.Parameters.Add("@PassengerId", SqlDbType.Int).Value = passengerId;
                using var reader = readCommand.ExecuteReader();
                if (!reader.Read()) throw new BusinessException("This ticket no longer exists.");
                code = reader.GetString(0);
                tripId = reader.GetInt32(1);
                DateTime departs = reader.GetDateTime(4);
                if (departs <= DateTime.Now)
                    throw new BusinessException("This train has already departed, so the ticket can't be cancelled.");
                details = reader.GetString(2) + " → " + reader.GetString(3) + ", " + departs.ToString("dd MMM HH:mm");
                price = reader.GetDecimal(5);
            }

            using (var logCommand = new SqlCommand(logSql, connection, transaction))
            {
                logCommand.Parameters.Add("@Code", SqlDbType.NVarChar, 12).Value = code;
                logCommand.Parameters.Add("@PassengerId", SqlDbType.Int).Value = passengerId;
                logCommand.Parameters.Add("@TripId", SqlDbType.Int).Value = tripId;
                logCommand.Parameters.Add("@Details", SqlDbType.NVarChar, 200).Value = details;
                var refund = logCommand.Parameters.Add("@Refund", SqlDbType.Decimal);
                refund.Precision = 10;
                refund.Scale = 2;
                refund.Value = price;
                logCommand.ExecuteNonQuery();
            }

            using (var deleteCommand = new SqlCommand(deleteSql, connection, transaction))
            {
                deleteCommand.Parameters.Add("@TicketId", SqlDbType.Int).Value = ticketId;
                deleteCommand.Parameters.Add("@PassengerId", SqlDbType.Int).Value = passengerId;
                if (deleteCommand.ExecuteNonQuery() != 1)
                    throw new BusinessException("The ticket could not be cancelled.");
            }

            transaction.Commit();
            return price;
        }
        catch
        {
            if (transaction.Connection != null) transaction.Rollback();
            throw;
        }
    }

    public static TicketInfo ReadTicket(SqlDataReader reader)
    {
        return new TicketInfo
        {
            Id = reader.GetInt32(reader.GetOrdinal("TicketId")),
            Code = reader.GetString(reader.GetOrdinal("Code")),
            PassengerName = reader.GetString(reader.GetOrdinal("PassengerName")),
            TrainNumber = reader.GetString(reader.GetOrdinal("TrainNumber")),
            TrainName = reader.GetString(reader.GetOrdinal("TrainName")),
            FromCode = reader.GetString(reader.GetOrdinal("FromCode")).Trim(),
            FromName = reader.GetString(reader.GetOrdinal("FromName")),
            ToCode = reader.GetString(reader.GetOrdinal("ToCode")).Trim(),
            ToName = reader.GetString(reader.GetOrdinal("ToName")),
            Departs = reader.GetDateTime(reader.GetOrdinal("Departs")),
            Arrives = reader.GetDateTime(reader.GetOrdinal("Arrives")),
            Class = (SeatClass)(int)reader.GetByte(reader.GetOrdinal("SeatClass")),
            Coach = reader.GetInt32(reader.GetOrdinal("Coach")),
            Seat = reader.GetInt32(reader.GetOrdinal("Seat")),
            Price = reader.GetDecimal(reader.GetOrdinal("Price"))
        };
    }

    private static void AddSeatParameters(SqlCommand command, BookingRequest request, int coach)
    {
        command.Parameters.Add("@TripId", SqlDbType.Int).Value = request.TripId;
        command.Parameters.Add("@Class", SqlDbType.TinyInt).Value = (byte)request.Class;
        command.Parameters.Add("@Coach", SqlDbType.Int).Value = coach;
        command.Parameters.Add("@FromKm", SqlDbType.Int).Value = request.FromKm;
        command.Parameters.Add("@ToKm", SqlDbType.Int).Value = request.ToKm;
    }
}
