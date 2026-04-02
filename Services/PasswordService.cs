using System.Security.Cryptography;
using System.Text;

namespace HrDatabaseApp.Services;

public class PasswordService
{
    public string HashPassword(string rawPassword)
    {
        var bytes = Encoding.UTF8.GetBytes(rawPassword);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }

    public bool VerifyPassword(string rawPassword, string storedHash)
    {
        return string.Equals(HashPassword(rawPassword), storedHash, StringComparison.OrdinalIgnoreCase);
    }
}
