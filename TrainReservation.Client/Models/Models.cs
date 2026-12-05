namespace TrainReservation.Client.Models;

public enum SeatClass { First, Second, Economy }
public enum UserRole { Admin, Passenger }

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
}

public class StopInput
{
    public int StationId { get; set; }
    public int Km { get; set; }
    public int Minutes { get; set; }
}

public class BookingRequest
{
    public int TripId { get; set; }
    public int FromStopId { get; set; }
    public int ToStopId { get; set; }
    public int FromKm { get; set; }
    public int ToKm { get; set; }
    public SeatClass Class { get; set; }
    public int CoachCount { get; set; }
    public int SeatsPerCoach { get; set; }
    public string TrainText { get; set; } = "";
    public string FromName { get; set; } = "";
    public string ToName { get; set; } = "";
    public DateTime Departs { get; set; }
    public DateTime Arrives { get; set; }
}

public class TicketInfo
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string PassengerName { get; set; } = "";
    public string TrainNumber { get; set; } = "";
    public string TrainName { get; set; } = "";
    public string FromCode { get; set; } = "";
    public string FromName { get; set; } = "";
    public string ToCode { get; set; } = "";
    public string ToName { get; set; } = "";
    public DateTime Departs { get; set; }
    public DateTime Arrives { get; set; }
    public SeatClass Class { get; set; }
    public int Coach { get; set; }
    public int Seat { get; set; }
    public decimal Price { get; set; }
    public string TrainText => $"{TrainNumber} - {TrainName}";
}

public static class Fares
{
    public static decimal RatePerKm(SeatClass c) => c switch
    {
        SeatClass.First => 1.50m,
        SeatClass.Second => 1.00m,
        _ => 0.60m
    };

    public static decimal Calc(int km, SeatClass c) => Math.Round(km * RatePerKm(c), 2);
}
