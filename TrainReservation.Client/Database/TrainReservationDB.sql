IF DB_ID(N'TrainReservationDB') IS NULL
    CREATE DATABASE TrainReservationDB;
GO

USE TrainReservationDB;
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    UserId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Username NVARCHAR(20) NOT NULL CONSTRAINT UQ_Users_Username UNIQUE,
    FullName NVARCHAR(100) NOT NULL,
    Email NVARCHAR(100) NOT NULL,
    Phone NVARCHAR(15) NOT NULL,
    PasswordHash NVARCHAR(200) NOT NULL,
    Role NVARCHAR(10) NOT NULL CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'Passenger'))
);
GO

IF OBJECT_ID(N'dbo.Stations', N'U') IS NULL
CREATE TABLE dbo.Stations (
    StationId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Stations PRIMARY KEY,
    Code CHAR(3) NOT NULL CONSTRAINT UQ_Stations_Code UNIQUE,
    Name NVARCHAR(60) NOT NULL,
    City NVARCHAR(40) NOT NULL
);
GO

IF OBJECT_ID(N'dbo.Trains', N'U') IS NULL
CREATE TABLE dbo.Trains (
    TrainId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Trains PRIMARY KEY,
    Number NVARCHAR(5) NOT NULL CONSTRAINT UQ_Trains_Number UNIQUE,
    Name NVARCHAR(60) NOT NULL,
    FirstCoaches INT NOT NULL CONSTRAINT CK_Trains_First CHECK (FirstCoaches >= 0),
    SecondCoaches INT NOT NULL CONSTRAINT CK_Trains_Second CHECK (SecondCoaches >= 0),
    EconomyCoaches INT NOT NULL CONSTRAINT CK_Trains_Economy CHECK (EconomyCoaches >= 0),
    SeatsPerCoach INT NOT NULL CONSTRAINT CK_Trains_Seats CHECK (SeatsPerCoach > 0 AND SeatsPerCoach % 4 = 0),
    CONSTRAINT CK_Trains_AnyCoach CHECK (FirstCoaches + SecondCoaches + EconomyCoaches > 0)
);
GO

IF OBJECT_ID(N'dbo.Trips', N'U') IS NULL
CREATE TABLE dbo.Trips (
    TripId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Trips PRIMARY KEY,
    TrainId INT NOT NULL CONSTRAINT FK_Trips_Trains REFERENCES dbo.Trains (TrainId),
    Departure DATETIME2(0) NOT NULL
);
GO

IF OBJECT_ID(N'dbo.TripStops', N'U') IS NULL
CREATE TABLE dbo.TripStops (
    TripStopId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_TripStops PRIMARY KEY,
    TripId INT NOT NULL CONSTRAINT FK_TripStops_Trips REFERENCES dbo.Trips (TripId) ON DELETE CASCADE,
    StopOrder INT NOT NULL CONSTRAINT CK_TripStops_Order CHECK (StopOrder >= 1),
    StationId INT NOT NULL CONSTRAINT FK_TripStops_Stations REFERENCES dbo.Stations (StationId),
    KmFromOrigin INT NOT NULL CONSTRAINT CK_TripStops_Km CHECK (KmFromOrigin >= 0),
    MinutesFromStart INT NOT NULL CONSTRAINT CK_TripStops_Minutes CHECK (MinutesFromStart >= 0),
    CONSTRAINT UQ_TripStops_Order UNIQUE (TripId, StopOrder),
    CONSTRAINT UQ_TripStops_Station UNIQUE (TripId, StationId)
);
GO

IF OBJECT_ID(N'dbo.Tickets', N'U') IS NULL
CREATE TABLE dbo.Tickets (
    TicketId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Tickets PRIMARY KEY,
    TripId INT NOT NULL CONSTRAINT FK_Tickets_Trips REFERENCES dbo.Trips (TripId),
    PassengerId INT NOT NULL CONSTRAINT FK_Tickets_Users REFERENCES dbo.Users (UserId),
    FromStopId INT NOT NULL CONSTRAINT FK_Tickets_FromStop REFERENCES dbo.TripStops (TripStopId),
    ToStopId INT NOT NULL CONSTRAINT FK_Tickets_ToStop REFERENCES dbo.TripStops (TripStopId),
    SeatClass TINYINT NOT NULL CONSTRAINT CK_Tickets_Class CHECK (SeatClass BETWEEN 0 AND 2),
    Coach INT NOT NULL CONSTRAINT CK_Tickets_Coach CHECK (Coach > 0),
    Seat INT NOT NULL CONSTRAINT CK_Tickets_Seat CHECK (Seat > 0),
    Price DECIMAL(10,2) NOT NULL CONSTRAINT CK_Tickets_Price CHECK (Price >= 0),
    BookedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Tickets_BookedAt DEFAULT SYSDATETIME()
);
GO

IF OBJECT_ID(N'dbo.CancelledTickets', N'U') IS NULL
CREATE TABLE dbo.CancelledTickets (
    CancelId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CancelledTickets PRIMARY KEY,
    TicketCode NVARCHAR(12) NOT NULL,
    PassengerId INT NOT NULL CONSTRAINT FK_Cancelled_Users REFERENCES dbo.Users (UserId),
    TripId INT NOT NULL,
    Details NVARCHAR(200) NOT NULL,
    Refund DECIMAL(10,2) NOT NULL CONSTRAINT CK_Cancelled_Refund CHECK (Refund >= 0),
    CancelledAt DATETIME2(0) NOT NULL CONSTRAINT DF_Cancelled_At DEFAULT SYSDATETIME()
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Tickets_TripId' AND object_id = OBJECT_ID(N'dbo.Tickets'))
    CREATE INDEX IX_Tickets_TripId ON dbo.Tickets (TripId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Tickets_PassengerId' AND object_id = OBJECT_ID(N'dbo.Tickets'))
    CREATE INDEX IX_Tickets_PassengerId ON dbo.Tickets (PassengerId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Trips_Departure' AND object_id = OBJECT_ID(N'dbo.Trips'))
    CREATE INDEX IX_Trips_Departure ON dbo.Trips (Departure);
GO

CREATE OR ALTER VIEW dbo.vw_TripDetails AS
SELECT t.TripId,
       t.TrainId,
       tr.Number AS TrainNumber,
       tr.Name AS TrainName,
       t.Departure,
       o.Name AS Origin,
       d.Name AS Destination,
       DATEADD(MINUTE, ls.MinutesFromStart, t.Departure) AS Arrival,
       ls.KmFromOrigin AS TotalKm,
       (SELECT COUNT(*) FROM dbo.TripStops x WHERE x.TripId = t.TripId) AS StopCount
FROM dbo.Trips t
JOIN dbo.Trains tr ON tr.TrainId = t.TrainId
JOIN dbo.TripStops fs ON fs.TripId = t.TripId AND fs.StopOrder = 1
JOIN dbo.TripStops ls ON ls.TripId = t.TripId
     AND ls.StopOrder = (SELECT MAX(m.StopOrder) FROM dbo.TripStops m WHERE m.TripId = t.TripId)
JOIN dbo.Stations o ON o.StationId = fs.StationId
JOIN dbo.Stations d ON d.StationId = ls.StationId;
GO

CREATE OR ALTER VIEW dbo.vw_TicketDetails AS
SELECT k.TicketId,
       N'TK' + FORMAT(k.TicketId, N'00000') AS Code,
       k.TripId,
       k.PassengerId,
       u.FullName AS PassengerName,
       tr.Number AS TrainNumber,
       tr.Name AS TrainName,
       fst.Code AS FromCode,
       fst.Name AS FromName,
       tst.Code AS ToCode,
       tst.Name AS ToName,
       fs.KmFromOrigin AS FromKm,
       ts.KmFromOrigin AS ToKm,
       DATEADD(MINUTE, fs.MinutesFromStart, t.Departure) AS Departs,
       DATEADD(MINUTE, ts.MinutesFromStart, t.Departure) AS Arrives,
       k.SeatClass,
       CASE k.SeatClass WHEN 0 THEN N'First' WHEN 1 THEN N'Second' ELSE N'Economy' END AS ClassName,
       k.Coach,
       k.Seat,
       k.Price,
       k.BookedAt
FROM dbo.Tickets k
JOIN dbo.Users u ON u.UserId = k.PassengerId
JOIN dbo.Trips t ON t.TripId = k.TripId
JOIN dbo.Trains tr ON tr.TrainId = t.TrainId
JOIN dbo.TripStops fs ON fs.TripStopId = k.FromStopId
JOIN dbo.TripStops ts ON ts.TripStopId = k.ToStopId
JOIN dbo.Stations fst ON fst.StationId = fs.StationId
JOIN dbo.Stations tst ON tst.StationId = ts.StationId;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    INSERT INTO dbo.Users (Username, FullName, Email, Phone, PasswordHash, Role) VALUES
    (N'admin', N'System Admin', N'admin@rail.eg', N'01000000000', N'100000.iSfm7jALQ/e7OYEyZSUItQ==.8941jNlX/dmdSPAo9SSPrxcAKAcKWjX6CVbcIT1o4gE=', N'Admin'),
    (N'abdelrahman', N'Abdelrahman Fathy', N'abdelrahman@mail.com', N'01012345678', N'100000.VwLz3t2142JrWdQFLQqpWw==.UNIhXMvshYhlumtnWE3qrDCl7BGb4hbcpKaUi5o7r2Y=', N'Passenger'),
    (N'mona', N'Mona Ali', N'mona@mail.com', N'01122334455', N'100000.T9ZaUccviIxbHJtumEt59A==.E8aJsfXuUTCDJdRb9VC3fKKlYE6kU0Okpu/cIFAyYvE=', N'Passenger'),
    (N'omar', N'Omar Khaled', N'omar@mail.com', N'01233445566', N'100000.lMla2K6vHSNjf9NXREkvWA==.5hxmKPumJ8WpLsIWnwFXW82nkKNPnq256oHw2gPOxs8=', N'Passenger'),
    (N'crowd', N'Other passengers', N'', N'', N'', N'Passenger');

    INSERT INTO dbo.Stations (Code, Name, City) VALUES
    ('CAI', N'Cairo (Ramses)', N'Cairo'),
    ('GIZ', N'Giza', N'Giza'),
    ('BNH', N'Banha', N'Qalyubia'),
    ('TNT', N'Tanta', N'Gharbia'),
    ('DMN', N'Damanhour', N'Beheira'),
    ('ALX', N'Alexandria (Misr)', N'Alexandria'),
    ('MNY', N'Minya', N'Minya'),
    ('AST', N'Assiut', N'Assiut'),
    ('SHG', N'Sohag', N'Sohag'),
    ('LXR', N'Luxor', N'Luxor'),
    ('ASW', N'Aswan', N'Aswan');

    INSERT INTO dbo.Trains (Number, Name, FirstCoaches, SecondCoaches, EconomyCoaches, SeatsPerCoach) VALUES
    (N'905', N'Alexandria Express', 1, 2, 3, 40),
    (N'2008', N'Upper Egypt Sleeper', 2, 2, 4, 40),
    (N'934', N'Delta Spanish', 0, 2, 4, 48);

    DECLARE @NorthRoute TABLE (StopOrder INT, Code CHAR(3), Km INT, Mins INT);
    INSERT INTO @NorthRoute VALUES (1, 'CAI', 0, 0), (2, 'BNH', 48, 40), (3, 'TNT', 93, 75), (4, 'DMN', 160, 125), (5, 'ALX', 208, 165);

    DECLARE @SouthRoute TABLE (StopOrder INT, Code CHAR(3), Km INT, Mins INT);
    INSERT INTO @SouthRoute VALUES (1, 'CAI', 0, 0), (2, 'GIZ', 5, 15), (3, 'MNY', 245, 210), (4, 'AST', 375, 330), (5, 'SHG', 470, 420), (6, 'LXR', 670, 600), (7, 'ASW', 880, 780);

    DECLARE @Today DATETIME2(0) = CAST(CAST(SYSDATETIME() AS DATE) AS DATETIME2(0));
    DECLARE @Day INT = -14;
    DECLARE @DayStart DATETIME2(0);
    DECLARE @NewTripId INT;

    WHILE @Day <= 6
    BEGIN
        SET @DayStart = DATEADD(DAY, @Day, @Today);

        INSERT INTO dbo.Trips (TrainId, Departure) VALUES (1, DATEADD(HOUR, 8, @DayStart));
        SET @NewTripId = SCOPE_IDENTITY();
        INSERT INTO dbo.TripStops (TripId, StopOrder, StationId, KmFromOrigin, MinutesFromStart)
        SELECT @NewTripId, r.StopOrder, s.StationId, r.Km, r.Mins FROM @NorthRoute r JOIN dbo.Stations s ON s.Code = r.Code;

        INSERT INTO dbo.Trips (TrainId, Departure) VALUES (3, DATEADD(MINUTE, 870, @DayStart));
        SET @NewTripId = SCOPE_IDENTITY();
        INSERT INTO dbo.TripStops (TripId, StopOrder, StationId, KmFromOrigin, MinutesFromStart)
        SELECT @NewTripId, r.StopOrder, s.StationId, r.Km, r.Mins FROM @NorthRoute r JOIN dbo.Stations s ON s.Code = r.Code;

        INSERT INTO dbo.Trips (TrainId, Departure) VALUES (2, DATEADD(HOUR, 20, @DayStart));
        SET @NewTripId = SCOPE_IDENTITY();
        INSERT INTO dbo.TripStops (TripId, StopOrder, StationId, KmFromOrigin, MinutesFromStart)
        SELECT @NewTripId, r.StopOrder, s.StationId, r.Km, r.Mins FROM @SouthRoute r JOIN dbo.Stations s ON s.Code = r.Code;

        SET @Day += 1;
    END;

    DECLARE @CrowdId INT = (SELECT UserId FROM dbo.Users WHERE Username = N'crowd');
    DECLARE @TripId INT, @TrainId INT, @Departure DATETIME2(0);
    DECLARE @Stops INT, @SeatsPerCoach INT, @Target INT, @Attempt INT, @Booked INT;
    DECLARE @Class TINYINT, @Coaches INT, @Coach INT, @Seat INT, @A INT, @B INT;
    DECLARE @FromId INT, @ToId INT, @FromKm INT, @ToKm INT, @Passenger INT, @Rate DECIMAL(5,2);

    DECLARE trip_cursor CURSOR FAST_FORWARD FOR SELECT TripId, TrainId, Departure FROM dbo.Trips;
    OPEN trip_cursor;
    FETCH NEXT FROM trip_cursor INTO @TripId, @TrainId, @Departure;

    WHILE @@FETCH_STATUS = 0
    BEGIN
        SELECT @Stops = COUNT(*) FROM dbo.TripStops WHERE TripId = @TripId;
        SELECT @SeatsPerCoach = SeatsPerCoach FROM dbo.Trains WHERE TrainId = @TrainId;
        SET @Target = 30 + ABS(CHECKSUM(NEWID())) % 90;
        SET @Attempt = 0;
        SET @Booked = 0;

        WHILE @Attempt < @Target * 2 AND @Booked < @Target
        BEGIN
            SET @Attempt += 1;
            SET @Class = ABS(CHECKSUM(NEWID())) % 3;

            SELECT @Coaches = CASE @Class WHEN 0 THEN FirstCoaches WHEN 1 THEN SecondCoaches ELSE EconomyCoaches END
            FROM dbo.Trains WHERE TrainId = @TrainId;

            IF @Coaches = 0
                CONTINUE;

            SET @Coach = 1 + ABS(CHECKSUM(NEWID())) % @Coaches;
            SET @Seat = 1 + ABS(CHECKSUM(NEWID())) % @SeatsPerCoach;
            SET @A = 1 + ABS(CHECKSUM(NEWID())) % (@Stops - 1);
            SET @B = @A + 1 + ABS(CHECKSUM(NEWID())) % (@Stops - @A);

            SELECT @FromId = TripStopId, @FromKm = KmFromOrigin FROM dbo.TripStops WHERE TripId = @TripId AND StopOrder = @A;
            SELECT @ToId = TripStopId, @ToKm = KmFromOrigin FROM dbo.TripStops WHERE TripId = @TripId AND StopOrder = @B;

            IF EXISTS (SELECT 1
                       FROM dbo.Tickets k
                       JOIN dbo.TripStops kf ON kf.TripStopId = k.FromStopId
                       JOIN dbo.TripStops kt ON kt.TripStopId = k.ToStopId
                       WHERE k.TripId = @TripId AND k.SeatClass = @Class AND k.Coach = @Coach AND k.Seat = @Seat
                         AND kf.KmFromOrigin < @ToKm AND @FromKm < kt.KmFromOrigin)
                CONTINUE;

            IF ABS(CHECKSUM(NEWID())) % 100 < 3
                SELECT TOP 1 @Passenger = UserId FROM dbo.Users WHERE Role = N'Passenger' AND UserId <> @CrowdId ORDER BY NEWID();
            ELSE
                SET @Passenger = @CrowdId;

            SET @Rate = CASE @Class WHEN 0 THEN 1.50 WHEN 1 THEN 1.00 ELSE 0.60 END;

            INSERT INTO dbo.Tickets (TripId, PassengerId, FromStopId, ToStopId, SeatClass, Coach, Seat, Price, BookedAt)
            VALUES (@TripId, @Passenger, @FromId, @ToId, @Class, @Coach, @Seat,
                    CAST((@ToKm - @FromKm) * @Rate AS DECIMAL(10,2)),
                    DATEADD(DAY, -(1 + ABS(CHECKSUM(NEWID())) % 9), @Departure));

            SET @Booked += 1;
        END;

        FETCH NEXT FROM trip_cursor INTO @TripId, @TrainId, @Departure;
    END;

    CLOSE trip_cursor;
    DEALLOCATE trip_cursor;

    COMMIT TRANSACTION;
END;
GO
