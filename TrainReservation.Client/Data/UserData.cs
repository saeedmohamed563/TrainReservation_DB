using System.Data;
using Microsoft.Data.SqlClient;
using TrainReservation.Client.Models;

namespace TrainReservation.Client.Data;

public static class UserData
{
    public static User GetByUsername(string username)
    {
        const string sql = "SELECT UserId, Username, FullName, Email, Phone, PasswordHash, Role FROM dbo.Users WHERE Username = @Username";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Username", SqlDbType.NVarChar, 20).Value = username;
        connection.Open();
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return new User
        {
            Id = reader.GetInt32(0),
            Username = reader.GetString(1),
            FullName = reader.GetString(2),
            Email = reader.IsDBNull(3) ? "" : reader.GetString(3),
            Phone = reader.IsDBNull(4) ? "" : reader.GetString(4),
            PasswordHash = reader.GetString(5),
            Role = Enum.Parse<UserRole>(reader.GetString(6))
        };
    }

    public static bool UsernameExists(string username)
    {
        const string sql = "SELECT COUNT(*) FROM dbo.Users WHERE Username = @Username";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Username", SqlDbType.NVarChar, 20).Value = username;
        connection.Open();
        return (int)command.ExecuteScalar() > 0;
    }

    public static int Insert(User user)
    {
        const string sql = @"INSERT INTO dbo.Users (Username, FullName, Email, Phone, PasswordHash, Role)
                             VALUES (@Username, @FullName, @Email, @Phone, @PasswordHash, @Role);
                             SELECT CAST(SCOPE_IDENTITY() AS INT);";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@Username", SqlDbType.NVarChar, 20).Value = user.Username;
        command.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = user.FullName;
        command.Parameters.Add("@Email", SqlDbType.NVarChar, 100).Value = user.Email;
        command.Parameters.Add("@Phone", SqlDbType.NVarChar, 15).Value = user.Phone;
        command.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 200).Value = user.PasswordHash;
        command.Parameters.Add("@Role", SqlDbType.NVarChar, 10).Value = user.Role.ToString();
        connection.Open();
        return (int)command.ExecuteScalar();
    }

    public static int UpdateProfile(User user)
    {
        const string sql = @"UPDATE dbo.Users
                             SET FullName = @FullName, Email = @Email, Phone = @Phone, PasswordHash = @PasswordHash
                             WHERE UserId = @UserId";
        using var connection = Db.CreateConnection();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@FullName", SqlDbType.NVarChar, 100).Value = user.FullName;
        command.Parameters.Add("@Email", SqlDbType.NVarChar, 100).Value = user.Email;
        command.Parameters.Add("@Phone", SqlDbType.NVarChar, 15).Value = user.Phone;
        command.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 200).Value = user.PasswordHash;
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = user.Id;
        connection.Open();
        return command.ExecuteNonQuery();
    }
}
